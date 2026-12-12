
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

[ProtoContract]
public sealed class PackPlayerChoice
{
    [ProtoMember(1)] public string Uid = string.Empty;
    [ProtoMember(2)] public string Name = string.Empty;
}

[ProtoContract]
public sealed class PackMultiplayerRequest
{
    [ProtoMember(1)] public string Action = string.Empty;
    [ProtoMember(2)] public string Kind = string.Empty;
    [ProtoMember(3)] public string PeerUid = string.Empty;
    [ProtoMember(4)] public long EntityId;
    [ProtoMember(5)] public string Token = string.Empty;
}

[ProtoContract]
public sealed class PackMultiplayerReply
{
    [ProtoMember(1)] public string Stage = string.Empty;
    [ProtoMember(2)] public string Message = string.Empty;
    [ProtoMember(3)] public string Token = string.Empty;
    [ProtoMember(4)] public string Kind = string.Empty;
    [ProtoMember(5)] public long EntityId;
    [ProtoMember(6)] public List<PackPlayerChoice> Players = new();
}

internal sealed record PackOffer(string Token, string From, string To, string Kind, long EntityId,
    string CompanionId, long ExpiresAt, bool Accepted = false, string[]? Members = null, string[]? Approvals = null);

internal sealed class PackOfferBook
{
    internal const long LifetimeMs = 90_000;
    private readonly Dictionary<string, PackOffer> offers = new(StringComparer.Ordinal);
    internal static string[] Participants(PackOffer offer) => offer.Members ?? new[] {offer.From,offer.To};
    internal PackOffer? Create(string from,string to,string kind,long entityId,string companionId,long now,IEnumerable<string>? members=null)
    {
        foreach(var stale in offers.Values.Where(o=>o.ExpiresAt<=now).ToArray()) offers.Remove(stale.Token);
        string[] owners=(members ?? new[]{from,to}).Distinct(StringComparer.Ordinal).ToArray();
        if(string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to) || (from==to && kind!="leave")
            || owners.Any(string.IsNullOrWhiteSpace) || !owners.Contains(from) || !owners.Contains(to)
            || offers.Values.Any(o=>Participants(o).Intersect(owners,StringComparer.Ordinal).Any())) return null;
        var offer=new PackOffer(Guid.NewGuid().ToString("N"),from,to,kind,entityId,companionId,now+LifetimeMs,
            kind=="leave",owners,Array.Empty<string>());
        offers.Add(offer.Token,offer);return offer;
    }
    internal PackOffer? Respond(string token,string player,string action,long now)
    {
        if(token.Length!=32 || !offers.TryGetValue(token,out var offer)) return null;
        if(offer.ExpiresAt<=now) { offers.Remove(token);return null; }
        var participants=Participants(offer);var approvals=offer.Approvals ?? Array.Empty<string>();
        if(action=="accept" && !offer.Accepted && player!=offer.From && participants.Contains(player) && !approvals.Contains(player))
        {
            approvals=approvals.Append(player).ToArray();bool complete=approvals.Length==participants.Length-1;
            var updated=offer with {Approvals=approvals,Accepted=complete,ExpiresAt=complete?now+LifetimeMs:offer.ExpiresAt};
            offers[token]=updated;return updated;
        }
        if((action=="confirm" && offer.Accepted && player==offer.From) || (action=="decline" && participants.Contains(player)))
        { offers.Remove(token);return offer; }
        return null;
    }
    internal void Disconnect(string uid)
    {
        foreach(var offer in offers.Values.Where(o=>Participants(o).Contains(uid)).ToArray()) offers.Remove(offer.Token);
    }
}

public sealed partial class FoxPackRecordV2
{
    [ProtoMember(206)] public long OwnershipTransferNativeId;
    [ProtoMember(207)] public string OwnershipTransferEntityCode = string.Empty;
    [ProtoMember(208)] public List<string> PreviousTransferOwners = new();
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string PackMultiplayerChannel = "feralkinship-pack-social";
    private const string OwnershipTransferKey = "feralkinship:ownershipTransfer";
    private readonly PackOfferBook packOffers = new();
    private readonly Dictionary<string, long> packPickerOpenedAt = new(StringComparer.Ordinal);
    private IServerNetworkChannel? packMultiplayerServer;
    private IClientNetworkChannel? packMultiplayerClient;
    private GuiDialog? packMultiplayerDialog;

    private static void RegisterPackMultiplayer(ICoreAPI api) =>
        api.Network.RegisterChannel(PackMultiplayerChannel)
            .RegisterMessageType<PackMultiplayerRequest>()
            .RegisterMessageType<PackMultiplayerReply>();

    private void StartPackMultiplayer(ICoreServerAPI api) =>
        packMultiplayerServer = api.Network.GetChannel(PackMultiplayerChannel)
            .SetMessageHandler<PackMultiplayerRequest>(HandlePackMultiplayer);

    private void StartPackMultiplayer(ICoreClientAPI api) =>
        packMultiplayerClient = api.Network.GetChannel(PackMultiplayerChannel)
            .SetMessageHandler<PackMultiplayerReply>(HandlePackMultiplayerReply);

    internal void ShowCompanionGiftPicker(long entityId) =>
        packMultiplayerClient?.SendPacket(new PackMultiplayerRequest { Action = "players", Kind = "gift", EntityId = entityId });

    internal void ShowMergePackPicker() =>
        packMultiplayerClient?.SendPacket(new PackMultiplayerRequest { Action = "players", Kind = "merge" });

    private bool CanChoosePackPeer(IServerPlayer sender, PackMultiplayerRequest request) =>
        request.Kind == "gift" ? CanShowGiftPicker(sender, request.EntityId)
            : request.Kind == "merge" && request.EntityId == 0 && packViewers.Contains(sender.PlayerUID);

    private IServerPlayer? GetPlayingPackPeer(string uid) =>
        serverApi?.World.PlayerByUid(uid) is IServerPlayer { ConnectionState: EnumClientState.Playing } player
            && player.Entity?.Alive == true ? player : null;

    private IEnumerable<IServerPlayer> ConnectedPackPeers() =>
        serverApi?.World.AllOnlinePlayers.OfType<IServerPlayer>().Where(player => player.ConnectionState.ConnectedOrPlaying())
        ?? Enumerable.Empty<IServerPlayer>();

    private IServerPlayer? GetConnectedPackPeer(string uid) => ConnectedPackPeers()
        .FirstOrDefault(player => string.Equals(player.PlayerUID, uid, StringComparison.Ordinal));

    private IServerPlayer? GetReadyMergePeer(string uid) =>
        GetConnectedPackPeer(uid) is IServerPlayer { ConnectionState: EnumClientState.Playing, Entity: not null } player
            && player.HasPrivilege(Privilege.chat) ? player : null;

    private void SendPackMultiplayer(IServerPlayer player, string stage, string message = "", PackOffer? offer = null) =>
        packMultiplayerServer?.SendPacket(new PackMultiplayerReply
        {
            Stage = stage, Message = message, Token = offer?.Token ?? string.Empty,
            Kind = offer?.Kind ?? string.Empty, EntityId = offer?.EntityId ?? 0
        }, player);

    private void HandlePackMultiplayer(IServerPlayer sender, PackMultiplayerRequest request)
    {
        if (serverApi == null || packRepository?.Loaded != true || sender.ConnectionState != EnumClientState.Playing
            || !sender.HasPrivilege(Privilege.chat))
            return;
        if (request.Action is "players" or "offer" or "leave" && sender.Entity?.Alive != true)
            return;

        long now = UtcNowMs();
        if (request.Action == "players")
        {
            if (!CanChoosePackPeer(sender, request)) return;
            if (packPickerOpenedAt.TryGetValue(sender.PlayerUID, out long last) && now - last < 400) return;
            packPickerOpenedAt[sender.PlayerUID] = now;
            bool merge = request.Kind == "merge";
            var onlineOthers = ConnectedPackPeers().Where(player => player.PlayerUID != sender.PlayerUID).ToArray();
            var players = onlineOthers
                .Where(player => merge ? !packRepository.SamePack(sender.PlayerUID, player.PlayerUID)
                    : GetPlayingPackPeer(player.PlayerUID) != null)
                .OrderBy(p => p.PlayerName, StringComparer.OrdinalIgnoreCase)
                .Select(player => new PackPlayerChoice { Uid = player.PlayerUID,
                    Name = merge && player.ConnectionState != EnumClientState.Playing ? player.PlayerName + " (loading)" : player.PlayerName })
                .ToList();
            packMultiplayerServer?.SendPacket(new PackMultiplayerReply
            {
                Stage = "players", Kind = request.Kind, EntityId = request.EntityId, Players = players,
                Message = merge && onlineOthers.Length > 0 && players.Count == 0
                    ? "The other online players are already in your shared pack and can use its Pack Cart."
                    : string.Empty
            }, sender);
            return;
        }

        if (request.Action == "leave")
        {
            if (packViewers.Contains(sender.PlayerUID)) RequestPackLeave(sender);
            return;
        }

        if (request.Action == "offer")
        {
            if (!CanChoosePackPeer(sender, request)) return;
            var selectedPeer = request.Kind == "merge" ? GetConnectedPackPeer(request.PeerUid) : GetPlayingPackPeer(request.PeerUid);
            if (string.IsNullOrEmpty(request.PeerUid) || request.PeerUid.Length > 128
                || selectedPeer is not IServerPlayer peer || peer.PlayerUID == sender.PlayerUID)
            {
                SendPackMultiplayer(sender, "notice", "Choose another player who is connected.");
                return;
            }
            if (request.Kind == "merge")
            {
                var blockers=GetPackMergeBlockers(sender,peer);
                if(blockers.Count>0) { SendPackMultiplayer(sender,"blocked",string.Join("\n",blockers));return; }
                string[] participants=packRepository.PackOwners(sender.PlayerUID).Concat(packRepository.PackOwners(peer.PlayerUID)).ToArray();
                PackOffer? mergeOffer=packOffers.Create(sender.PlayerUID,peer.PlayerUID,"merge",0,string.Empty,now,participants);
                if(mergeOffer==null) { SendPackMultiplayer(sender,"notice","An affected owner already has a pending request.");return; }
                foreach(string uid in participants.Where(uid=>uid!=sender.PlayerUID))
                    if (GetReadyMergePeer(uid) is {} participant)
                        SendPackMultiplayer(participant,"accept",$"{sender.PlayerName} wants to merge these packs into a {participants.Length}-owner shared pack. Their pack's main cart stays. Pack perks are refunded. Every affected owner must agree. Accept?",mergeOffer);
                SendPackMultiplayer(sender,"notice","Merge request sent. Waiting for every affected owner to accept.");
                return;
            }

            if (!TryGetGift(sender, request.EntityId, null, out Entity? animal, out FoxPackRecordV2? record, out string refusal))
            {
                SendPackMultiplayer(sender, "notice", refusal);
                return;
            }
            PackOffer? offer = packOffers.Create(sender.PlayerUID, peer.PlayerUID, "gift", request.EntityId, record!.FoxId, now);
            if (offer == null)
            {
                SendPackMultiplayer(sender, "notice", "One of these players already has a pending request.");
                return;
            }
            SendPackMultiplayer(peer, "accept", $"{sender.PlayerName} wants to give you {GetFoxRecordLabel(record)}. Accept this companion?", offer);
            SendPackMultiplayer(sender, "notice", $"Gift request sent to {peer.PlayerName}.");
            return;
        }

        if (request.Action is not ("accept" or "confirm" or "decline")
            || packOffers.Respond(request.Token ?? string.Empty, sender.PlayerUID, request.Action, now) is not PackOffer response)
            return;
        if (request.Action == "decline")
        {
            foreach(string uid in PackOfferBook.Participants(response))
                if(GetConnectedPackPeer(uid) is {} online) SendPackMultiplayer(online,"notice","The companion request was cancelled.");
            return;
        }
        if(response.Kind=="leave")
        {
            if (request.Action == "confirm" && sender.Entity?.Alive == true) CommitPackLeave(sender,response);
            return;
        }
        var from = response.Kind == "merge" ? GetConnectedPackPeer(response.From) : GetPlayingPackPeer(response.From);
        var to = response.Kind == "merge" ? GetConnectedPackPeer(response.To) : GetPlayingPackPeer(response.To);
        if (from == null || to == null)
        {
            SendPackMultiplayer(sender, "notice", "A player disconnected before the request could finish. Open a new request when they return.");
            return;
        }
        if(response.Kind=="merge")
        {
            string[] current=packRepository.PackOwners(from.PlayerUID).Concat(packRepository.PackOwners(to.PlayerUID)).ToArray();
            var blockers=GetPackMergeBlockers(from,to).ToList();
            if(current.Length!=PackOfferBook.Participants(response).Length || !current.ToHashSet(StringComparer.Ordinal).SetEquals(PackOfferBook.Participants(response)))
                blockers.Add("Pack membership changed during confirmation. Start a new request.");
            if(blockers.Count>0)
            {
                packOffers.Respond(response.Token,response.From,"decline",now);
                foreach(string uid in PackOfferBook.Participants(response))
                    if(GetConnectedPackPeer(uid) is {} online) SendPackMultiplayer(online,"blocked",string.Join("\n",blockers));
                return;
            }
            if(request.Action=="confirm") { CommitSharedPack(from,to,response);return; }
            if(response.Accepted) SendPackMultiplayer(from,"confirm",$"Every owner accepted. Are you sure you want to merge into a {current.Length}-owner pack? Your pack's main cart stays; pack perks are refunded.",response);
            else SendPackMultiplayer(sender,"notice","Accepted. Waiting for the other pack owners.");
            return;
        }
        if (!TryGetGift(from, response.EntityId, response.CompanionId, out Entity? companion, out FoxPackRecordV2? owned, out string reason))
        {
            packOffers.Respond(response.Token, response.From, "decline", now);
            SendPackMultiplayer(from, "notice", reason);
            SendPackMultiplayer(to, "notice", "The companion is unavailable for transfer.");
            return;
        }
        if (request.Action == "accept")
        {
            SendPackMultiplayer(from, "confirm",
                $"Are you sure you want to give {GetFoxRecordLabel(owned!)} to {to.PlayerName}? They will become its owner.", response);
            return;
        }

        CommitCompanionGift(companion!, owned!, to);
        SendPackMultiplayer(from, "transferred", $"{GetFoxRecordLabel(owned!)} now belongs to {to.PlayerName}.", response);
        SendPackMultiplayer(to, "notice", $"{GetFoxRecordLabel(owned!)} joined your pack.");
    }

    private bool CanShowGiftPicker(IServerPlayer owner, long entityId) =>
        socialViewByOwner.TryGetValue(owner.PlayerUID, out long opened) && opened == entityId
        && serverApi?.World.GetEntityById(entityId) is Entity entity
        && IsOwner(entity, owner.PlayerUID) && IsSocialActionInRange(entity, owner);

    private bool TryGetGift(IServerPlayer owner, long entityId, string? expectedId,
        out Entity? animal, out FoxPackRecordV2? record, out string refusal)
    {
        animal = serverApi?.World.GetEntityById(entityId);
        record = null;
        refusal = "Keep the companion nearby and in the world until the transfer is confirmed.";
        if (packRepository is not { CanCheckpointRecovery: true } ledger || animal == null || !animal.Alive
            || !IsTamedFox(animal) || !IsOwner(animal, owner.PlayerUID) || !IsSocialActionInRange(animal, owner)
            || animal.Teleporting || animal.ShouldDespawn)
            return false;

        ITreeAttribute? status = GetDomesticationStatus(animal);
        string id = status?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        refusal = "This companion's saved identity could not be verified.";
        if (id.Length == 0 || (expectedId != null && id != expectedId)
            || !ledger.TryGetRecord(id, out record) || record == null || record.Archived
            || record.OwnerUid != owner.PlayerUID || record.EntityId != entityId
            || !ExactRecoveryCodeEquals(record.EntityCode, animal.Code))
            return false;

        refusal = "This companion uses an ownership provider that has not been verified for gifts.";
        if (animal.Code.Domain != "feralkinship") return false;
        refusal = "Wait for the companion's expedition, delivery, work, or recovery to finish before giving it away.";
        if (ledger.GetExpeditionForMember(owner.PlayerUID, id) != null || IsFoxAwayFromWorld(animal)
            || IsCompanionTransportBusy(animal) || IsFoxAssignedToWorkCart(animal) || HasFoxStorageJob(animal)
            || IsFoxIncapacitated(animal) || !string.IsNullOrEmpty(record.PendingDepartureStatus)
            || !string.IsNullOrEmpty(record.PendingReturnStatus) || !string.IsNullOrEmpty(record.RetainedTrip)
            || record.EmergencyRebuilds.Count != 0 || record.EmergencyBody != null
            || pendingFullRebuilds.Contains(id) || pendingRecoveryChecks.Contains(id)
            || pendingRecoveryBatches.Contains(owner.PlayerUID) || LastNativeLink(record) != null
            || record.MissingContentArchive?.Active == true)
            return false;

        refusal = "A companion with a pending birth or a bonded mate cannot be given away.";
        return !record.PendingBirth && string.IsNullOrEmpty(record.BondedPartnerId) && !IsCompanionJuvenile(animal);
    }

    private void CommitCompanionGift(Entity companion, FoxPackRecordV2 record, IServerPlayer recipient)
    {
        FoxPackRepository ledger = packRepository!;
        ITreeAttribute status = GetDomesticationStatus(companion)!;
        string previousOwner = record.OwnerUid;
        ledger.GetPackPoints(previousOwner);
        ledger.GetPackPoints(recipient.PlayerUID);
        if (record.OwnershipTransferNativeId != companion.EntityId)
            record.PreviousTransferOwners.Clear();
        record.OwnershipTransferNativeId = companion.EntityId;
        record.OwnershipTransferEntityCode = companion.Code.ToString();
        if (!record.PreviousTransferOwners.Contains(previousOwner))
            record.PreviousTransferOwners.Add(previousOwner);
        record.PreviousTransferOwners.Remove(recipient.PlayerUID);

        var proof = new TreeAttribute();
        proof.SetString("id", record.FoxId);
        proof.SetLong("native", companion.EntityId);
        proof.SetString("code", record.OwnershipTransferEntityCode);
        proof.SetString("to", recipient.PlayerUID);
        proof.SetString("prior", string.Join("\n", record.PreviousTransferOwners));
        status[OwnershipTransferKey] = proof;

        ledger.UnassignCompanionGiftBed(record.FoxId, previousOwner);
        record.OwnerUid = recipient.PlayerUID;
        record.ActivityMode = CompanionActivityMode.AtEase;
        ledger.Save();
        status.SetString("owner", recipient.PlayerUID);
        status.RemoveAttribute(SharedFollowTargetKey);
        SetCompanionActivityState(companion, CompanionActivityMode.AtEase);
        MarkSocialStateDirty(companion);
        if (socialViewByOwner.Remove(previousOwner, out long viewed)) EndMenuAttention(viewed);
        if (perkViewByOwner.Remove(previousOwner, out long perk)) EndMenuAttention(perk);
        if (backpackViewByOwner.Remove(previousOwner, out long pack)) EndMenuAttention(pack);
        RegisterFoxInPack(companion);
        ledger.Save();
    }

    // The ledger is the authority for the exact registered body. Both checks
    // cover opposite save orders without allowing unrelated bodies or UID
    // changes to use another companion's proof.
    private void ReconcileGiftOwner(Entity entity)
    {
        if (packRepository?.Loaded != true || GetDomesticationStatus(entity) is not ITreeAttribute status)
            return;
        string id = status.GetString(FoxIdKey, string.Empty);
        string actual = status.GetString("owner", string.Empty);
        if (id.Length == 0 || !packRepository.TryGetRecord(id, out var record) || record == null || record.Archived
            || record.EntityId != entity.EntityId || record.OwnerUid == actual || !ExactRecoveryCodeEquals(record.EntityCode, entity.Code))
            return;

        string code = entity.Code.ToString();
        bool ledgerProof = record.OwnershipTransferNativeId == entity.EntityId
            && record.OwnershipTransferEntityCode == code && record.PreviousTransferOwners.Contains(actual);
        ITreeAttribute? proof = status.GetTreeAttribute(OwnershipTransferKey);
        bool nativeProof = proof != null && proof.GetString("id") == id && proof.GetLong("native") == entity.EntityId
            && proof.GetString("code") == code && proof.GetString("to") == actual
            && proof.GetString("prior", string.Empty).Split('\n').Contains(record.OwnerUid);
        if (!ledgerProof && !nativeProof) return;
        status.SetString("owner", record.OwnerUid);
        if (nativeProof && !ledgerProof) status.RemoveAttribute(OwnershipTransferKey);
        SetCompanionActivityState(entity, CompanionActivityMode.AtEase);
        MarkSocialStateDirty(entity);
    }

    private void HandlePackMultiplayerReply(PackMultiplayerReply reply)
    {
        if (clientApi == null) return;
        if(reply.Stage=="membership")
        {
            socialDialog?.TryClose();perkDialog?.TryClose();
            foreach(var dialog in clientApi.Gui.OpenedGuis.OfType<GuiDialogFeralKinshipCompanionBackpack>().ToArray()) dialog.TryClose();
            packMultiplayerDialog?.TryClose();clientApi.ShowChatMessage(reply.Message);return;
        }
        if (reply.Stage == "members")
        {
            clientPackOwners.Clear();
            foreach (PackPlayerChoice choice in reply.Players) clientPackOwners.Add(choice.Uid);
            return;
        }
        if (reply.Stage is "blocked" or "busy")
        {
            foreach (string line in reply.Message.Split('\n')) clientApi.ShowChatMessage(line);
            if (reply.Stage == "busy" && socialDialog?.TargetEntityId == reply.EntityId) socialDialog.TryClose();
            return;
        }
        if (reply.Stage is "notice" or "transferred")
        {
            clientApi.ShowChatMessage(reply.Message);
            if (reply.Stage == "transferred") socialDialog?.TryClose();
            return;
        }
        packMultiplayerDialog?.TryClose();
        if (reply.Stage == "players")
        {
            if (reply.Players.Count == 0)
            {
                clientApi.ShowChatMessage(string.IsNullOrEmpty(reply.Message) ? "There are no other connected players to choose." : reply.Message);
                return;
            }
            packMultiplayerDialog = new GuiDialogPackPlayerPicker(clientApi, reply.Kind == "merge" ? "Merge packs" : "Give companion", reply.Players,
                uid => packMultiplayerClient?.SendPacket(new PackMultiplayerRequest
                {
                    Action = "offer", Kind = reply.Kind, EntityId = reply.EntityId, PeerUid = uid
                }));
        }
        else if (reply.Stage is "accept" or "confirm")
        {
            packMultiplayerDialog = new GuiDialogConfirm(clientApi, reply.Message, confirmed =>
                packMultiplayerClient?.SendPacket(new PackMultiplayerRequest
                {
                    Action = confirmed ? reply.Stage : "decline", Token = reply.Token
                }));
        }
        packMultiplayerDialog?.TryOpen();
    }
}

internal sealed class GuiDialogPackPlayerPicker : GuiDialog
{
    public override string? ToggleKeyCombinationCode => null;
    public override double DrawOrder => 2.1;

    internal GuiDialogPackPlayerPicker(ICoreClientAPI api, string title, IReadOnlyList<PackPlayerChoice> players, Action<string> select, string submitLabel = "Send request")
        : base(api)
    {
        string selected = players[0].Uid;
        var bounds = ElementBounds.Fixed(0, 0, 400, 101).WithFixedPadding(10);
        SingleComposer = api.Gui.CreateCompo("feralkinship-player-picker", ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle))
            .AddCompanionDialogBG(bounds)
            .AddDialogTitleBar(title, () => TryClose())
            .BeginChildElements(bounds)
            .AddDropDown(players.Select(p => p.Uid).ToArray(), players.Select(p => p.Name).ToArray(), 0,
                (uid, enabled) => { if (enabled) selected = uid; },
                ElementBounds.Fixed(12, 36, 376, 26), CairoFont.WhiteSmallText(), "player")
            .AddSmallButton(submitLabel, () => { TryClose(); select(selected); return true; },
                ElementBounds.Fixed(235, 70, 152, 25), EnumButtonStyle.Normal)
            .EndChildElements().Compose();
    }
}

internal sealed partial class FoxPackRepository
{
    internal void UnassignCompanionGiftBed(string id, string previousOwner)
    {
        foreach (FoxBedRecord bed in bedsByPosition.Values.Where(b => b.OwnerUid == previousOwner && b.FoxId == id))
            bed.FoxId = string.Empty;
        ClearFoxHome(id);
    }
}

