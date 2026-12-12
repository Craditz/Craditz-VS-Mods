
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

[ProtoContract]
public sealed class SharedCompanionPack
{
    [ProtoMember(1)] public string Primary = string.Empty;
    [ProtoMember(2)] public string Joining = string.Empty;
    [ProtoMember(3)] public string CartCode = string.Empty;
    [ProtoMember(4)] public int CartX;
    [ProtoMember(5)] public int CartY;
    [ProtoMember(6)] public int CartZ;
    [ProtoMember(7)] public int CartDimension;
    [ProtoMember(8)] public bool CartCreditIssued;
    [ProtoMember(9)] public List<string> Members = new();
    [ProtoMember(10)] public List<SharedPackEquity> Equity = new();
    [ProtoMember(11)] public int AccountingVersion;
    [ProtoMember(12)] public string CartPlacementId = string.Empty;
}

public sealed partial class FoxPackSaveData
{
    [ProtoMember(21)] public List<SharedCompanionPack> SharedPacks = new();
    [ProtoMember(22)] public List<RetiredPackCart> RetiredPackCarts = new();
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string SharedFollowTargetKey = "feralkinship:sharedFollowPlayer";
    private readonly HashSet<string> clientPackOwners = new(StringComparer.Ordinal);

    private bool CanTalkToCompanion(Entity animal, string uid) =>
        IsOwner(animal, uid) || packRepository?.SamePack(GetCompanionOwnerUid(animal), uid) == true;

    private bool HasSharedCompanionMenu(Entity entity, IServerPlayer player, bool opening)
    {
        string owner = GetCompanionOwnerUid(entity);
        if (packRepository?.SharedPack(owner) == null) return true;
        long id = entity.EntityId;
        bool IsOtherViewer(KeyValuePair<string, long> item) =>
            item.Value == id && item.Key != player.PlayerUID;
        if (socialViewByOwner.Any(IsOtherViewer) || perkViewByOwner.Any(IsOtherViewer)
            || backpackViewByOwner.Any(IsOtherViewer))
        {
            SendPackMultiplayer(player, opening ? "busy" : "notice", "Another pack owner is talking to this companion.",
                new PackOffer("", "", "", "", id, "", 0));
            return false;
        }
        return true;
    }

    private void SendSharedPackMembers(IServerPlayer player)
    {
        SharedCompanionPack? pack = packRepository?.SharedPack(player.PlayerUID);
        packMultiplayerServer?.SendPacket(new PackMultiplayerReply
        {
            Stage = "members",
            Players = (pack?.Members ?? new List<string>()).Select(uid => new PackPlayerChoice
            { Uid=uid, Name=serverApi?.World.PlayerByUid(uid)?.PlayerName ?? uid }).ToList()
        }, player);
    }

    internal int ClientPackOwnerCount => clientPackOwners.Count;
    internal void ShowLeavePackConfirmation() => packMultiplayerClient?.SendPacket(new PackMultiplayerRequest {Action="leave"});

    internal bool CanPlaceMainSharedCart(string uid) => packRepository?.PackAccount(uid) is not string account || account == uid;

    internal static string GetCompanionFollowPlayerUid(Entity animal)
    {
        string owner=GetCompanionOwnerUid(animal);
        string selected=GetDomesticationStatus(animal)?.GetString(SharedFollowTargetKey,string.Empty) ?? string.Empty;
        return selected.Length>0 && animal.World.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>()?.packRepository?.SamePack(owner,selected)==true
            ? selected : owner;
    }

    private void RecordSharedFollowPlayer(Entity animal, IServerPlayer player, string activity)
    {
        if (packRepository?.SharedPack(GetCompanionOwnerUid(animal)) == null) return;
        ITreeAttribute status = GetDomesticationStatus(animal, true)!;
        if (activity == CompanionActivityMode.Follow)
        {
            if (status.GetString(SharedFollowTargetKey) == player.PlayerUID) return;
            status.SetString(SharedFollowTargetKey, player.PlayerUID);
        }
        else
        {
            if (!status.HasAttribute(SharedFollowTargetKey)) return;
            status.RemoveAttribute(SharedFollowTargetKey);
        }
        MarkSocialStateDirty(animal);
    }

    private void CommitSharedPack(IServerPlayer primary, IServerPlayer joining, PackOffer response)
    {
        IReadOnlyList<string> blockers = GetPackMergeBlockers(primary, joining);
        if (blockers.Count != 0)
        {
            SendPackMultiplayer(primary, "blocked", string.Join("\n", blockers));
            SendPackMultiplayer(joining, "blocked", string.Join("\n", blockers));
            return;
        }
        FoxPackRepository repository = packRepository!;
        string primaryAccount=repository.PackAccount(primary.PlayerUID), joiningAccount=repository.PackAccount(joining.PlayerUID);
        string[] affected=repository.PackOwners(primaryAccount).Concat(repository.PackOwners(joiningAccount)).ToArray();
        FoxPackCairnRecord? marker = repository.GetCairnsForOwner(joiningAccount).SingleOrDefault(cart => cart.IsPackCart);
        var markerPos=marker==null?null:new BlockPos(marker.X,marker.Y,marker.Z,marker.Dimension);
        string code=markerPos==null?string.Empty:serverApi!.World.BlockAccessor.GetBlock(markerPos).Code.ToString();
        string placement=markerPos==null?string.Empty:(serverApi!.World.BlockAccessor.GetBlockEntity(markerPos) as BlockEntityFeralKinshipPackCart)?.PlacementId ?? string.Empty;

        if (!repository.MergePackData(primaryAccount, joiningAccount, marker, code, placement))
        {
            SendPackMultiplayer(primary, "notice", "The shared pack could not be saved.");
            return;
        }
        ProcessMergedPackCarts();
        NotifyPackMembershipChanged(affected, "Your packs are now shared. Pack perks were refunded. Any spare main cart is returned once to the Pack Cache.");
    }

    // Keep the retirement record so that the same old cart cannot come back
    // from a chunk saved before the ledger. Its one return goes in the ledger
    // cache, alongside the credit flag, instead of a free floating item.
    private void ProcessMergedPackCarts()
    {
        if (serverApi == null || packRepository is not { Loaded: true } ledger) return;
        foreach (RetiredPackCart cart in ledger.RetiredCarts())
        {
            var pos=new BlockPos(cart.X,cart.Y,cart.Z,cart.Dimension);
            var blocks=serverApi.World.BlockAccessor;
            if(blocks.GetChunkAtBlockPos(pos)==null) continue;
            Block block=blocks.GetBlock(pos);
            if(block.Code?.ToString()==cart.Code && blocks.GetBlockEntity(pos) is not BlockEntityFeralKinshipPackCart) continue;
            if(block.Code?.ToString()==cart.Code && blocks.GetBlockEntity(pos) is BlockEntityFeralKinshipPackCart be
                && be.OwnerUid==cart.Owner && be.PlacementId==cart.PlacementId)
            {
                blocks.SetBlock(0,pos);if(blocks.GetBlock(pos).Id!=0) continue;ledger.RemoveCairn(pos);
            }
            if(cart.Credited) continue;
            Block? item=serverApi.World.GetBlock(new AssetLocation(cart.Code));if(item==null || item.Id==0) continue;
            ledger.AddLoot(cart.CreditOwner,new ItemStack(item));cart.Credited=true;ledger.Save();
        }
    }
}
