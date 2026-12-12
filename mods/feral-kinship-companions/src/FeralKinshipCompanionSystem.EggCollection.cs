#nullable enable

using System;
using System.Text;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class CompanionEggCollectionBehavior(BlockEntity blockEntity) : BlockEntityBehavior(blockEntity)
{
    private const string OwnerKey = "feralKinshipEggCollectionOwner";
    internal string OwnerUid { get; set; } = string.Empty;

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        if (OwnerUid.Length > 0) tree.SetString(OwnerKey, OwnerUid);
        else tree.RemoveAttribute(OwnerKey);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        OwnerUid = tree.GetString(OwnerKey, string.Empty);
    }
}

internal static class CompanionEggCollectionInfoPatch
{
    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(BlockEntityHenBox), nameof(BlockEntityHenBox.GetBlockInfo)),
            postfix: new HarmonyMethod(typeof(CompanionEggCollectionInfoPatch), nameof(Postfix)));

    private static void Postfix(BlockEntityHenBox __instance, StringBuilder dsc)
    {
        if (__instance.GetBehavior<CompanionEggCollectionBehavior>()?.OwnerUid is { Length: > 0 })
            dsc.AppendLine(CompanionLang.Get("egg-box-marked-info"));
    }
}

internal sealed record CompanionEggJob(BlockEntityHenBox Nest, Vec3d Approach)
{
    internal BlockPos Position { get; } = Nest.Pos.Copy();
}

public sealed partial class FeralKinshipCompanionSystem
{
    private readonly record struct EggCamp(IServerPlayer Owner, BlockPos Cart, float Radius)
    {
        internal bool Contains(BlockPos pos) =>
            CompanionCampBounds.Contains(pos.X, pos.Z, pos.dimension, Cart.X, Cart.Z, Cart.dimension, Radius);
    }

    private static bool IsEggCollectionEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.EggCollection)) == true;

    private void RegisterEggCollectionCommand(ICoreServerAPI api) =>
        api.ChatCommands.Create("packeggs")
            .WithDescription("Mark or unmark the henbox you are looking at for companion egg collection.")
            .RequiresPlayer()
            .RequiresPrivilege(Privilege.chat)
            .HandleWith(args =>
            {
                if (args.Caller.Player is not IServerPlayer owner || owner.CurrentBlockSelection?.Position is not { } pos)
                    return TextCommandResult.Error(CompanionLang.Get("egg-box-look-at"));
                return ToggleEggCollectionBox(owner, pos);
            });

    private TextCommandResult ToggleEggCollectionBox(IServerPlayer owner, BlockPos pos)
    {
        if (serverApi == null || !owner.Entity.Alive || !IsNearVoxelWorkpiece(owner.Entity, pos, 5)
            || serverApi.World.BlockAccessor.GetBlockEntity(pos) is not BlockEntityHenBox nest
            || nest.GetBehavior<CompanionEggCollectionBehavior>() is not { } mark)
            return TextCommandResult.Error(CompanionLang.For(owner, "egg-box-look-at"));
        if (!CanPlayerModifyBlock(owner, pos)
            || serverApi.World.Claims.TestAccess(owner, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted)
            return TextCommandResult.Error(CompanionLang.For(owner, "egg-box-denied"));
        if (mark.OwnerUid.Length > 0 && mark.OwnerUid != owner.PlayerUID)
            return TextCommandResult.Error(CompanionLang.For(owner, "egg-box-other-owner"));

        bool marked = mark.OwnerUid.Length == 0;
        mark.OwnerUid = marked ? owner.PlayerUID : string.Empty;
        nest.MarkDirty();
        return TextCommandResult.Success(CompanionLang.For(owner, marked ? "egg-box-marked" : "egg-box-unmarked"));
    }

    private bool TryGetEggCamp(Entity entity, out EggCamp camp)
    {
        camp = default;
        if (serverApi == null || packRepository?.Loaded != true || !IsEggCollectionEnabled(entity)
            || !entity.Alive || !IsTamedFox(entity) || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity)
            || IsCompanionJuvenile(entity) || IsFoxAssignedToWorkCart(entity) || HasFoxStorageJob(entity)
            || IsCompanionOwnerOffline(entity) || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || GetCompanionBlockAccessPlayer(entity) is not IServerPlayer owner || !owner.Entity.Alive
            || !AllowsWellbeingDuty(entity)) return false;

        var marker = GetActiveCairnPosition(owner.PlayerUID);
        if (marker == null || marker.dimension != entity.Pos.Dimension
            || serverApi.World.BlockAccessor.GetBlock(marker).Code is not { } code
            || !IsPackMarkerCode(code)) return false;
        camp = new EggCamp(owner, marker, GetCompanionCampRadius(entity, marker));
        return true;
    }

    private bool IsEggNestEligible(BlockEntityHenBox nest, Entity entity, EggCamp camp) =>
        camp.Contains(nest.Pos) && nest.GetBehavior<CompanionEggCollectionBehavior>()?.OwnerUid == camp.Owner.PlayerUID
        && !nest.Occupied(entity) && nest.CountEggs() > 0
        && serverApi!.World.Claims.TestAccess(camp.Owner, nest.Pos, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted;

    private ItemSlot? FindRoutableEggSlot(Entity entity, BlockEntityHenBox nest)
    {
        foreach (var slot in nest.Inventory)
        {
            if (slot.Itemstack is { StackSize: > 0, Collectible: ItemEgg } stack && slot.CanTake()
                && TryGetFoxStorage(entity, out _, stack)) return slot;
        }
        return null;
    }

    internal bool TryPlanEggCollection(Entity entity, out CompanionEggJob? job)
    {
        job = null;
        if (!TryGetEggCamp(entity, out var camp) || !camp.Contains(entity.Pos.AsBlockPos)) return false;

        double nearest = double.MaxValue;
        foreach (var blockEntity in EnumerateCampBlockEntities(camp.Cart, camp.Radius))
        {
            if (blockEntity is not BlockEntityHenBox nest || !IsEggNestEligible(nest, entity, camp)
                || IsNaturalCleanupTargetBackedOff(nest.Pos) || !IsNaturalCleanupTargetAvailable(entity, nest.Pos)
                || !TryGetFoxStorageApproachTarget(entity, nest.Pos, out var approach) || approach == null) continue;

            double distance = entity.Pos.SquareDistanceTo(approach);
            if (distance >= nearest || FindRoutableEggSlot(entity, nest) == null) continue;
            nearest = distance;
            job = new CompanionEggJob(nest, approach);
        }
        return job != null;
    }

    internal bool CanCollectEggs(Entity entity, CompanionEggJob job) =>
        TryGetEggCamp(entity, out var camp)
        && ReferenceEquals(serverApi!.World.BlockAccessor.GetBlockEntity(job.Position), job.Nest)
        && IsEggNestEligible(job.Nest, entity, camp);

    internal bool ReserveEggNest(Entity entity, CompanionEggJob job) =>
        CanCollectEggs(entity, job) && TryReserveNaturalCleanupTarget(entity, job.Position);

    internal bool TryCollectEggs(Entity entity, CompanionEggJob job)
    {
        if (!CanCollectEggs(entity, job) || entity.Pos.SquareDistanceTo(job.Approach) > 2.25
            || FindRoutableEggSlot(entity, job.Nest) is not { Itemstack: { } stack } slot) return false;

        // Keep the actual stack, including the egg's native attributes. Establish cargo before notifying the nest.
        slot.Itemstack = null;
        ClearFoxStorageReturnSource(entity);
        ClearFoxStorageFailedTargets(entity);
        entity.WatchedAttributes.SetItemstack(FoxStorageCarryKey, stack);
        entity.WatchedAttributes.SetBool(FoxStorageCommandedCarryKey, false);
        entity.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
        try
        {
            slot.MarkDirty();
            job.Nest.MarkDirty(redrawOnClient: true);
        }
        catch (Exception error)
        {
            serverApi!.Logger.Warning("[FeralKinshipCompanions] Egg pickup notification failed: {0}", error);
        }

        serverApi!.World.PlaySoundAt(new AssetLocation("game:sounds/player/collect"), job.Position, 0, range: 10);
        RecordWellbeingDuty(entity, .25, label: "Collected eggs");
        return true;
    }
}
