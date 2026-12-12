#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private void RegisterPackMergeCheckCommand(ICoreServerAPI api) =>
        api.ChatCommands.Create("packmergecheck")
            .WithDescription("Check both online players' packs for conditions that block a merge.")
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(api.ChatCommands.Parsers.Word("keeping-cart-player"),
                api.ChatCommands.Parsers.Word("joining-player"))
            .HandleWith(args =>
            {
                var online = api.World.AllOnlinePlayers.OfType<IServerPlayer>().ToArray();
                IServerPlayer? primary = online.FirstOrDefault(player =>
                    string.Equals(player.PlayerName, args[0] as string, StringComparison.OrdinalIgnoreCase));
                IServerPlayer? joining = online.FirstOrDefault(player =>
                    string.Equals(player.PlayerName, args[1] as string, StringComparison.OrdinalIgnoreCase));
                if (primary == null || joining == null)
                    return TextCommandResult.Error("Select two currently connected players.");
                if (primary.PlayerUID == joining.PlayerUID)
                    return TextCommandResult.Error("Select two different players.");

                IReadOnlyList<string> blockers = GetPackMergeBlockers(primary, joining);
                return blockers.Count == 0
                    ? TextCommandResult.Success("Both packs passed the merge preflight.")
                    : TextCommandResult.Error("Pack merge blockers:\n - " + string.Join("\n - ", blockers));
            });

    private IReadOnlyList<string> GetPackMergeBlockers(IServerPlayer primary, IServerPlayer joining)
    {
        if (serverApi == null || packRepository is not { CanCheckpointRecovery: true } repository)
            return new[] { "The companion ledger is unavailable. Wait for the world to finish loading or check the server log." };

        var blockers = new List<string>();
        if(repository.SamePack(primary.PlayerUID,joining.PlayerUID)) return new[]{"These players already belong to the same pack."};
        string a=repository.PackAccount(primary.PlayerUID),b=repository.PackAccount(joining.PlayerUID);
        string[] owners=repository.PackOwners(a).Concat(repository.PackOwners(b)).ToArray();
        foreach(string uid in owners)
        {
            if (GetConnectedPackPeer(uid) is not {} online)
                blockers.Add($"{PackOwnerName(uid)} is offline. Every affected pack owner must approve the merge.");
            else if (online.ConnectionState != EnumClientState.Playing || online.Entity == null)
                blockers.Add($"{online.PlayerName} is connected and still entering the world. Wait for them to finish joining.");
            else if (!online.HasPrivilege(Privilege.chat))
                blockers.Add($"{online.PlayerName} needs chat access to respond to the merge request.");
            AppendMembershipBlockers(uid,blockers);
        }
        if(repository.ProjectMergedPackPoints(a,b)>int.MaxValue) blockers.Add("Spend some pack points before merging. Combined points and perk refunds exceed the ledger limit.");
        repository.AppendMergedHistoryBlockers(a,b,blockers);
        var primaryCarts=repository.GetCairnsForOwner(a).Where(c=>c.IsPackCart).ToArray();
        var joiningCarts=repository.GetCairnsForOwner(b).Where(c=>c.IsPackCart).ToArray();
        if(joiningCarts.Length>0 && primaryCarts.Length==0) blockers.Add($"{PackOwnerName(a)} must place a main Pack Cart before retiring {PackOwnerName(b)}'s cart.");
        foreach(string uid in owners)
        {
            var carts=repository.GetCairnsForOwner(uid).Where(c=>c.IsPackCart).ToArray();
            if(uid!=a && uid!=b && carts.Length>0) blockers.Add($"{PackOwnerName(uid)} has an extra Pack Cart placed. Pick it up before merging.");
            if(GetReadyMergePeer(uid) is {} player) CheckPackMergeCarts(player,carts,uid==b,blockers);
        }
        return blockers.Distinct(StringComparer.Ordinal).ToArray();
    }

    private void CheckPackMergeCarts(IServerPlayer owner, FoxPackCairnRecord[] carts, bool retire, List<string> blockers)
    {
        if (carts.Length > 1)
            blockers.Add($"{owner.PlayerName} has more than one registered Pack Cart. Pick up the extra carts before merging.");

        IBlockAccessor blocks = serverApi!.World.BlockAccessor;
        foreach (FoxPackCairnRecord cart in carts)
        {
            var pos = new BlockPos(cart.X, cart.Y, cart.Z, cart.Dimension);
            string label = $"{owner.PlayerName}'s Pack Cart at {pos.X}, {pos.Y}, {pos.Z} (dimension {pos.dimension})";
            if (blocks.GetChunkAtBlockPos(pos) == null)
            {
                blockers.Add($"{label} is unloaded. Visit it before merging.");
                continue;
            }

            AssetLocation? code = blocks.GetBlock(pos).Code;
            if (code?.Domain != "feralkinshipcompanions"
                || !code.Path.StartsWith("packcart", StringComparison.Ordinal)
                || blocks.GetBlockEntity(pos) is not BlockEntityFeralKinshipPackCart blockEntity
                || PackCartOwnershipPolicy.Resolve(blockEntity.OwnerUid, cart.OwnerUid).OwnerUid != owner.PlayerUID)
            {
                blockers.Add($"{label} could not be verified. Check the cart and its ownership before merging.");
                continue;
            }

            if (retire && blockEntity.OwnerUid != owner.PlayerUID)
                blockers.Add($"{label} needs an ownership tag. Open the cart to refresh it before merging.");
            if (retire && !CanPlayerModifyBlock(owner, pos))
                blockers.Add($"{label} is protected from pickup. Restore build access so it can be returned as a block.");
        }
    }
}

internal sealed partial class FoxPackRepository
{
    internal void AppendPackMergeLedgerBlockers(string ownerUid, string ownerName, List<string> blockers)
    {
        IReadOnlyList<FoxExpeditionRecord> expeditions = GetExpeditions(ownerUid);
        foreach (FoxExpeditionRecord expedition in expeditions)
            blockers.Add($"{ownerName} has an active expedition ({expedition.Type} #{expedition.ExpeditionId}). Wait for it to finish.");

        if (PackAccount(ownerUid)==ownerUid && HasLoot(ownerUid))
            blockers.Add($"{ownerName} has unclaimed expedition loot. Empty the Pack Cart cache.");
        if (PackAccount(ownerUid)==ownerUid && HasPendingRecruitment(ownerUid))
            blockers.Add($"{ownerName} has an unclaimed recruit. Resolve it at the Pack Cart.");
        if (IsCargoUnloadingActive(ownerUid))
            blockers.Add($"{ownerName}'s pack is unloading cargo. Wait for it to finish.");

        foreach (FoxWorkCartRecord cart in GetWorkCartsForOwner(ownerUid))
            blockers.Add($"{ownerName} has a {cart.Kind} Work Cart placed at {cart.X}, {cart.Y}, {cart.Z} (dimension {cart.Dimension}). Pick it up.");

        foreach (FoxPackRecordV2 record in GetRecordsForOwner(ownerUid))
        {
            string label = $"{ownerName}'s companion {(string.IsNullOrWhiteSpace(record.Name) ? $"#{record.Number}" : record.Name)}";
            if (!string.IsNullOrEmpty(record.PendingReturnStatus) || !string.IsNullOrEmpty(record.PendingDepartureStatus))
                blockers.Add($"{label} has an expedition departure or return pending. Resolve it before merging.");
            else if (!string.IsNullOrEmpty(record.RetainedTrip) && record.RetainedPhase != "Complete"
                && !expeditions.Any(expedition => expedition.SelectedFoxIds.Contains(record.FoxId)))
                blockers.Add($"{label} is away or awaiting retrieval. Bring them back before merging.");
        }
    }
}
