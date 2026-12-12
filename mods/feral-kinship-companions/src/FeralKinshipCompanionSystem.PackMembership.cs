#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private void RegisterPackLeaveCommand(ICoreServerAPI api) =>
        api.ChatCommands.Create("packleave")
            .WithDescription("Open the confirmation to leave your shared Companion pack, even with your cart packed up.")
            .RequiresPlayer()
            .RequiresPrivilege(Privilege.chat)
            .HandleWith(args =>
            {
                if (args.Caller.Player is not IServerPlayer { Entity.Alive: true } player)
                    return TextCommandResult.Error("Enter the world before leaving your shared pack.");
                RequestPackLeave(player);
                return TextCommandResult.Success();
            });

    private void RequestPackLeave(IServerPlayer player)
    {
        var blockers = GetPackLeaveBlockers(player);
        if (blockers.Count > 0)
        {
            SendPackMultiplayer(player, "blocked", string.Join("\n", blockers));
            return;
        }
        PackOffer? offer = packOffers.Create(player.PlayerUID, player.PlayerUID, "leave", 0,
            PackLeaveStamp(player.PlayerUID), UtcNowMs());
        if (offer == null)
        {
            SendPackMultiplayer(player, "notice", "Finish or cancel the pending pack request first.");
            return;
        }
        long share = packRepository!.PreviewSharedEquity(player.PlayerUID).Single(entry => entry.Owner == player.PlayerUID).Value;
        SendPackMultiplayer(player, "confirm",
            $"Leave this shared pack? You keep your own companions and camps and receive {share} pack points. Pack perks are reset and refunded into the contribution split. Shared journals stay with the remaining pack. Are you sure?",
            offer);
    }

    private string PackOwnerName(string uid) => serverApi?.World.PlayerByUid(uid)?.PlayerName ?? uid;

    private void AppendMembershipBlockers(string uid,List<string> blockers)
    {
        FoxPackRepository ledger=packRepository!;
        string label=PackOwnerName(uid);
        ledger.AppendPackMergeLedgerBlockers(uid,label,blockers);
        foreach(var record in ledger.GetRecordsForOwner(uid))
        {
            string name=$"{label}'s {record.Name}";
            if(record.Courier?.Active==true) blockers.Add($"{name} is on an Animal Courier trip.");
            if(record.BackpackDeliveryActive) blockers.Add($"{name} has a backpack delivery in progress.");
            if(record.PendingBirth) blockers.Add($"{name} has a birth pending. Wait for it to finish.");
            Entity? activeBody = serverApi?.World.GetEntityById(record.EntityId);
            string recovery = RecoveryPackActionBlocker(record, activeBody);
            if (recovery.Length != 0) blockers.Add($"{name}: {recovery}");
            if(serverApi?.World.GetEntityById(record.EntityId) is Entity animal && animal.Alive)
            {
                if(IsCompanionTransportBusy(animal)) blockers.Add($"{name} is travelling or delivering supplies. Wait for it to finish.");
                if(HasFoxStorageJob(animal)) blockers.Add($"{name} is moving items to storage. Wait for it to finish.");
            }
        }
    }
    private IReadOnlyList<string> GetPackLeaveBlockers(IServerPlayer leaving)
    {
        var blockers=new List<string>();
        if(packRepository is not {CanCheckpointRecovery:true} ledger) return new[]{"The companion ledger is unavailable."};
        if(ledger.SharedPack(leaving.PlayerUID) is not {} pack) return new[]{"You do not belong to a shared pack."};
        foreach(string uid in pack.Members) AppendMembershipBlockers(uid,blockers);
        if(ledger.IsPatrolPrepared(leaving.PlayerUID)) blockers.Add("The shared pack has an unused patrol preparation. Use it before leaving.");
        foreach(var cart in ledger.RetiredCarts().Where(c=>!c.Credited && pack.Members.Contains(c.CreditOwner)))
            blockers.Add($"{PackOwnerName(cart.Owner)}'s retired Pack Cart has not finished returning. Visit {cart.X}, {cart.Y}, {cart.Z} first.");
        if(pack.Primary==leaving.PlayerUID)
            foreach(var cart in ledger.GetCairnsForOwner(leaving.PlayerUID).Where(c=>c.IsPackCart))
                blockers.Add($"Your main Pack Cart is placed at {cart.X}, {cart.Y}, {cart.Z}. Pick it up, then use /packleave to confirm. The remaining pack will need to place its own cart.");
        var shares=ledger.PreviewSharedEquity(leaving.PlayerUID);
        if(shares.Single(e=>e.Owner==leaving.PlayerUID).Value>int.MaxValue || shares.Where(e=>e.Owner!=leaving.PlayerUID).Sum(e=>e.Value)>int.MaxValue)
            blockers.Add("Spend some pack points before leaving. Refunded balances would exceed the ledger limit.");
        return blockers.Distinct(StringComparer.Ordinal).ToArray();
    }
    private string PackLeaveStamp(string uid) => string.Join(";",packRepository!.PreviewSharedEquity(uid).Select(e=>$"{e.Owner}:{e.Value}"))
        +"|"+packRepository.PackAccount(uid);

    private void CommitPackLeave(IServerPlayer leaving,PackOffer offer)
    {
        var blockers=GetPackLeaveBlockers(leaving).ToList();
        if(offer.CompanionId!=PackLeaveStamp(leaving.PlayerUID)) blockers.Add("The pack balance or membership changed. Open Leave shared pack again to review the new split.");
        if(blockers.Count>0) { SendPackMultiplayer(leaving,"blocked",string.Join("\n",blockers));return; }
        string[] affected=packRepository!.PackOwners(leaving.PlayerUID).ToArray();
        long share=packRepository.PreviewSharedEquity(leaving.PlayerUID).Single(e=>e.Owner==leaving.PlayerUID).Value;
        if(!packRepository.LeavePackData(leaving.PlayerUID)) { SendPackMultiplayer(leaving,"notice","The pack split could not be saved.");return; }
        foreach(string uid in affected) packOffers.Disconnect(uid);
        NotifyPackMembershipChanged(affected,$"{leaving.PlayerName} left the shared pack with their own companions and {share} pack points. Pack perks were refunded and reset.");
    }
    private void NotifyPackMembershipChanged(IEnumerable<string> owners,string message)
    {
        foreach(string uid in owners.Distinct(StringComparer.Ordinal))
        {
            if(socialViewByOwner.Remove(uid,out long social)) EndMenuAttention(social);
            if(perkViewByOwner.Remove(uid,out long perks)) EndMenuAttention(perks);
            if(backpackViewByOwner.Remove(uid,out long backpack))
            {
                if(GetPlayingPackPeer(uid) is {} viewer) serverApi?.World.GetEntityById(backpack)?.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.CloseCompanionBackpackServer(viewer);
                EndMenuAttention(backpack);
            }
            foreach(var record in packRepository!.GetRecordsForOwner(uid))
            {
                if(serverApi?.World.GetEntityById(record.EntityId) is not Entity animal) continue;
                var status=GetDomesticationStatus(animal);
                string target=status?.GetString(SharedFollowTargetKey,string.Empty) ?? string.Empty;
                if(target.Length>0 && !packRepository.SamePack(uid,target)) {status!.RemoveAttribute(SharedFollowTargetKey);MarkSocialStateDirty(animal);}
            }
            RefreshPackTalentSnapshots(uid);
            if(GetPlayingPackPeer(uid) is not {} player) continue;
            SendSharedPackMembers(player);
            SendPackMultiplayer(player,"membership",message);
            if(packViewers.Contains(uid)) SendPackState(player);
        }
    }
}
