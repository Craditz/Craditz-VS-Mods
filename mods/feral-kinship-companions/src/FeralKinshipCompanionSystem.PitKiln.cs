#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal sealed record CompanionPitKilnJob(BlockPos Position, BlockEntityGroundStorage Target, BlockPos Source,
    int SourceSlot, ItemStack Material, Vec3d SourceApproach, Vec3d KilnApproach);

public sealed partial class FeralKinshipCompanionSystem
{
    private const string PitKilnCarryKey = "feralKinshipPitKilnCarry";
    private const int PitKilnMinimumWellbeing = 75;
    private readonly Dictionary<string, (BlockPos Cart, float Radius, long RefreshAt, List<BlockPos> Pits)> pitKilnSurveys =
        new(StringComparer.Ordinal);

    private static bool IsPitKilnPrepEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.PitKilnPrep)) == true;

    private bool TryGetPitKilnCamp(Entity entity, out IServerPlayer owner, out BlockPos cart, out float radius)
    {
        owner = null!;
        cart = null!;
        radius = 0;
        if (serverApi == null || !PitKilnSupplyHand.Available || !IsPitKilnPrepEnabled(entity) || !entity.Alive || !IsTamedFox(entity)
            || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity) || IsCompanionJuvenile(entity)
            || IsFoxAssignedToWorkCart(entity) || HasFoxCommandedStorageJob(entity) || IsCompanionOwnerOffline(entity)
            || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || GetCompanionBlockAccessPlayer(entity) is not IServerPlayer player || !player.Entity.Alive
            || !AllowsWellbeingDuty(entity, demanding: true)) return false;

        string id = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        if (packRepository?.Loaded != true || !packRepository.TryGetRecord(id, out var record)
            || record?.OwnerUid != player.PlayerUID
            || record.Wellbeing is not { HasObservation: true, Version: CompanionWellbeingRules.Version } wellbeing
            || !float.IsFinite(wellbeing.Value) || wellbeing.Value < PitKilnMinimumWellbeing) return false;

        var marker = GetActiveCairnPosition(player.PlayerUID);
        if (marker == null || marker.dimension != entity.Pos.Dimension
            || serverApi.World.BlockAccessor.GetBlock(marker).Code is not { } code
            || !IsPackMarkerCode(code)) return false;

        radius = GetCompanionCampRadius(entity, marker);
        owner = player;
        cart = marker;
        return true;
    }

    private static bool IsInPitKilnCamp(BlockPos pos, BlockPos cart, float radius) =>
        CompanionCampBounds.Contains(pos.X, pos.Z, pos.dimension, cart.X, cart.Z, cart.dimension, radius);

    private List<BlockPos> FindPitKilnSites(IServerPlayer owner, BlockPos cart, float radius)
    {
        var world = serverApi!.World;
        if (pitKilnSurveys.TryGetValue(owner.PlayerUID, out var survey) && survey.Cart.Equals(cart)
            && survey.Radius == radius && world.ElapsedMilliseconds < survey.RefreshAt) return survey.Pits;

        var sites = EnumerateCampBlockEntities(cart, radius)
            .OfType<BlockEntityGroundStorage>()
            .Where(IsPotentialPitKiln)
            .Select(storage => storage.Pos.Copy())
            .ToList();
        pitKilnSurveys[owner.PlayerUID] = (cart.Copy(), radius, world.ElapsedMilliseconds + 2500, sites);
        return sites;
    }

    private IEnumerable<BlockEntity> EnumerateCampBlockEntities(BlockPos cart, float radius)
    {
        // Inspect loaded block entities, including sunken pits, without walking all the blocks in camp.
        var blocks = serverApi!.World.BlockAccessor;
        const int chunkSize = GlobalConstants.ChunkSize;
        int minX = Math.Max(0, cart.X - (int)radius) / chunkSize;
        int minZ = Math.Max(0, cart.Z - (int)radius) / chunkSize;
        int maxX = Math.Min(blocks.MapSizeX - 1, cart.X + (int)radius) / chunkSize;
        int maxZ = Math.Min(blocks.MapSizeZ - 1, cart.Z + (int)radius) / chunkSize;
        var probe = cart.Copy();
        for (int x = minX; x <= maxX; x++)
        for (int z = minZ; z <= maxZ; z++)
        for (int y = 0; y < blocks.MapSizeY; y += chunkSize)
        {
            probe.Set(x * chunkSize, y, z * chunkSize);
            if (blocks.GetChunkAtBlockPos(probe)?.BlockEntities is not { } entities) continue;
            foreach (var blockEntity in entities.Values)
                if (IsInPitKilnCamp(blockEntity.Pos, cart, radius)) yield return blockEntity;
        }
    }

    private static bool IsPotentialPitKiln(BlockEntityGroundStorage storage) =>
        storage.GetType() == typeof(BlockEntityGroundStorage) && storage.Block.Code.Domain == "game"
        || storage.GetType() == typeof(BlockEntityPitKiln)
            && storage.Block.Code is { Domain: "game", Path: "pitkiln" }
            && storage is BlockEntityPitKiln { Lit: false, IsComplete: false };

    private bool TryGetPitKilnStages(IServerPlayer owner, BlockPos pos, out BlockEntityGroundStorage target,
        out BlockPitkiln block, out BuildStage[] stages, out int stageIndex)
    {
        target = null!;
        block = null!;
        stages = null!;
        stageIndex = 0;
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        if (blocks.GetBlockEntity(pos) is not BlockEntityGroundStorage storage || !IsPotentialPitKiln(storage)
            || world.Claims.TestAccess(owner, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted
            || !CanPlayerModifyBlock(owner, pos)
            || world.GetBlock(new AssetLocation("game:pitkiln")) is not BlockPitkiln kilnBlock
            || blocks.GetBlock(pos, BlockLayersAccess.Fluid).Id != 0
            || blocks.GetBlock(pos.UpCopy()).Replaceable < 6000) return false;

        foreach (var face in BlockFacing.ALLFACES)
        {
            if (face == BlockFacing.UP) continue;
            var side = pos.AddCopy(face);
            var support = blocks.GetBlock(side);
            if (!support.CanAttachBlockAt(blocks, kilnBlock, side, face.Opposite)
                || support.GetCombustibleProperties(world, null, side) != null) return false;
        }

        if (storage.Inventory.FirstNonEmptySlot?.Itemstack == null
            || (storage is not BlockEntityPitKiln && !storage.OnTryCreateKiln())) return false;

        BuildStage[]? matchingStages = null;
        if (storage.Inventory[0].Itemstack is { } first)
        {
            foreach (var model in kilnBlock.BuildStagesByBlock)
            {
                if (!WildcardUtil.Match(new AssetLocation(model.Key), first.Collectible.Code)) continue;
                matchingStages = model.Value;
                break;
            }
        }
        matchingStages ??= kilnBlock.BuildStagesByBlock.GetValueOrDefault("*");
        if (matchingStages == null || matchingStages.Length == 0) return false;
        if (storage is BlockEntityPitKiln kiln)
        {
            stageIndex = Array.IndexOf(matchingStages, kiln.NextBuildStage);
            if (stageIndex < 0) return false;
        }

        target = storage;
        block = kilnBlock;
        stages = matchingStages;
        return true;
    }

    private bool SameKilnMaterial(ItemStack expected, ItemStack actual) =>
        expected.Equals(serverApi!.World, actual, GlobalConstants.IgnoredStackAttributes);

    private int PitKilnBatchSize(BlockEntityGroundStorage kiln, BuildStage[] stages, int start, ItemStack supply)
    {
        if (stages[start].Materials.FirstOrDefault(material => material?.ItemStack is { } stack
            && SameKilnMaterial(stack, supply))?.ItemStack is not { StackSize: > 0 } firstLayer) return 0;

        // Once a fuel type is in the pit, vanilla requires the remaining fuel to match it.
        if (kiln is BlockEntityPitKiln && kiln.Inventory.Any(slot => slot.Itemstack is { } existing
            && stages[start].Materials.Any(material => material?.ItemStack is { } stack && SameKilnMaterial(stack, existing))
            && !SameKilnMaterial(firstLayer, existing))) return 0;

        int count = 0;
        for (int index = start; index < stages.Length; index++)
        {
            var layer = stages[index].Materials.FirstOrDefault(material => material?.ItemStack is { } stack
                && SameKilnMaterial(stack, supply))?.ItemStack;
            if (layer == null || layer.StackSize <= 0 || layer.StackSize > supply.StackSize - count) break;
            count += layer.StackSize;
        }
        return count;
    }

    internal bool TryPlanPitKilnPrep(Entity entity, out CompanionPitKilnJob? job)
    {
        job = null;
        if (HasFoxStorageCargo(entity) || !TryGetPitKilnCamp(entity, out var owner, out var cart, out float radius)
            || !IsInPitKilnCamp(entity.Pos.AsBlockPos, cart, radius)) return false;

        foreach (var pos in FindPitKilnSites(owner, cart, radius).OrderBy(pos => entity.Pos.SquareDistanceTo(pos.ToVec3d())))
        {
            if (IsNaturalCleanupTargetBackedOff(pos) || !IsNaturalCleanupTargetAvailable(entity, pos)
                || !TryGetPitKilnStages(owner, pos, out var kiln, out _, out var stages, out int stage)
                || !TryGetFoxStorageApproachTarget(entity, pos.UpCopy(), out var kilnApproach)
                || kilnApproach == null) continue;

            double bestDistance = double.MaxValue;
            foreach (var record in packRepository!.GetAmenitiesForOwner(owner.PlayerUID))
            {
                var source = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
                if (!TryGetDutySupply(entity, source, out var container)
                    || !TryGetFoxStorageApproachTarget(entity, source, out var sourceApproach)
                    || sourceApproach == null) continue;
                double distance = entity.Pos.SquareDistanceTo(sourceApproach) + sourceApproach.SquareDistanceTo(kilnApproach);
                if (distance >= bestDistance) continue;

                for (int index = 0; index < container!.Inventory.Count; index++)
                {
                    var slot = container.Inventory[index];
                    if (slot?.Itemstack is not { } stack || !CompanionFertilizer.SupportedSourceSlot(slot)
                        || !StorageRoutingAccepts(record, stack)) continue;
                    int quantity = PitKilnBatchSize(kiln, stages, stage, stack);
                    if (quantity == 0) continue;

                    var material = stack.Clone();
                    material.StackSize = quantity;
                    job = new CompanionPitKilnJob(pos, kiln, source, index, material, sourceApproach, kilnApproach);
                    bestDistance = distance;
                    break;
                }
            }
            if (job != null) return true;
        }
        return false;
    }

    private bool TryGetPitKilnJob(Entity entity, CompanionPitKilnJob job, out IServerPlayer owner,
        out BlockEntityGroundStorage kiln, out BlockPitkiln block, out BuildStage[] stages, out int stage)
    {
        kiln = null!;
        block = null!;
        stages = null!;
        stage = 0;
        return TryGetPitKilnCamp(entity, out owner, out var cart, out float radius)
            && IsInPitKilnCamp(job.Position, cart, radius)
            && TryGetPitKilnStages(owner, job.Position, out kiln, out block, out stages, out stage)
            && ReferenceEquals(kiln, job.Target);
    }

    internal bool CanContinuePitKilnPrep(Entity entity, CompanionPitKilnJob job) =>
        TryGetPitKilnJob(entity, job, out _, out var kiln, out _, out var stages, out int stage)
        && PitKilnBatchSize(kiln, stages, stage, job.Material) > 0;

    internal bool ReservePitKiln(Entity entity, CompanionPitKilnJob job) =>
        CanContinuePitKilnPrep(entity, job) && TryReserveNaturalCleanupTarget(entity, job.Position);

    internal bool TryTakePitKilnSupplies(Entity entity, CompanionPitKilnJob job)
    {
        if (HasFoxStorageCargo(entity) || entity.Pos.SquareDistanceTo(job.SourceApproach) > 4
            || !TryGetPitKilnJob(entity, job, out _, out var kiln, out _, out var stages, out int stage)
            || !TryGetDutySupply(entity, job.Source, out var source) || job.SourceSlot >= source!.Inventory.Count) return false;

        var slot = source.Inventory[job.SourceSlot];
        if (slot?.Itemstack is not { } stack || !SameKilnMaterial(job.Material, stack)
            || !CompanionFertilizer.SupportedSourceSlot(slot)
            || !StorageRoutingAccepts(packRepository!.GetAmenity(job.Source)!, stack)) return false;
        var available = stack.Clone();
        available.StackSize = Math.Min(job.Material.StackSize, stack.StackSize);
        int count = PitKilnBatchSize(kiln, stages, stage, available);
        if (count == 0) return false;

        var attributes = entity.WatchedAttributes;
        ItemStack carried;
        if (count == stack.StackSize)
        {
            carried = stack;
            slot.Itemstack = null;
        }
        else carried = slot.TakeOut(count);
        attributes.SetItemstack(FoxStorageCarryKey, carried);
        attributes.SetBool(PitKilnCarryKey, true);
        attributes.SetBool(FoxStorageCommandedCarryKey, false);
        SetFoxStorageReturnSource(entity, job.Source);
        attributes.MarkPathDirty(FoxStorageCarryKey);
        attributes.MarkPathDirty(PitKilnCarryKey);
        try
        {
            slot.MarkDirty();
            (source as BlockEntity)?.MarkDirty();
        }
        catch (Exception error)
        {
            serverApi!.Logger.Warning("[FeralKinshipCompanions] Pit kiln pickup notification failed: {0}", error);
        }
        return true;
    }

    internal bool TryPlacePitKilnSupplies(Entity entity, CompanionPitKilnJob job)
    {
        var attributes = entity.WatchedAttributes;
        var carried = attributes.GetItemstack(FoxStorageCarryKey);
        if (!attributes.GetBool(PitKilnCarryKey) || carried == null || entity.Pos.SquareDistanceTo(job.KilnApproach) > 2.25
            || !TryGetPitKilnJob(entity, job, out var owner, out var kiln, out var block, out var stages, out int stage)
            || PitKilnBatchSize(kiln, stages, stage, carried) == 0) return false;

        int before = carried.StackSize;
        var slot = new DummySlot(carried);
        var selection = new BlockSelection { Position = job.Position, Face = BlockFacing.UP };
        try
        {
            using var supplyHand = PitKilnSupplyHand.Use(owner.InventoryManager, slot);
            if (kiln is not BlockEntityPitKiln)
            {
                if (!block.TryCreateKiln(serverApi!.World, owner, job.Position)) return false;
                if (serverApi.World.BlockAccessor.GetBlockEntity(job.Position) is not BlockEntityPitKiln created) return false;
                kiln = created;
                stage++;
            }

            while (slot.Itemstack is { } remaining && stage < stages.Length
                && PitKilnBatchSize(kiln, stages, stage, remaining) > 0)
            {
                int size = slot.StackSize;
                // Some materials have no placement sound. Vanilla can consume them and return false.
                kiln.OnPlayerInteractStart(owner, selection);
                if (size == slot.StackSize) break;
                stage++;
            }
        }
        finally
        {
            attributes.SetItemstack(FoxStorageCarryKey, slot.Itemstack);
            attributes.MarkPathDirty(FoxStorageCarryKey);
            if (slot.Empty)
            {
                attributes.RemoveAttribute(PitKilnCarryKey);
                attributes.MarkPathDirty(PitKilnCarryKey);
                ClearFoxStorageReturnSource(entity);
            }
        }

        if (slot.StackSize < before) RecordWellbeingDuty(entity, .25, label: "Prepared a pit kiln");
        return slot.Empty;
    }

    internal bool TryReturnPitKilnSupplies(Entity entity, CompanionPitKilnJob job) =>
        entity.WatchedAttributes.GetBool(PitKilnCarryKey)
        && entity.Pos.SquareDistanceTo(job.SourceApproach) <= 4
        && TryReturnFoxStorageCargoToSource(entity);
}

// Only the native kiln build methods see the carried slot, and only during a companion delivery.
[HarmonyPatch]
internal static class PitKilnSupplyHand
{
    private static readonly HashSet<MethodBase> patched = new();
    [ThreadStatic] private static (IPlayerInventoryManager? Manager, ItemSlot? Slot) supplied;

    internal static bool Available => patched.Count == 3;

    internal static IDisposable Use(IPlayerInventoryManager manager, ItemSlot slot)
    {
        var scope = new SupplyScope(supplied);
        supplied = (manager, slot);
        return scope;
    }

    private sealed class SupplyScope((IPlayerInventoryManager? Manager, ItemSlot? Slot) previous) : IDisposable
    {
        public void Dispose() => supplied = previous;
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(BlockPitkiln), nameof(BlockPitkiln.TryCreateKiln));
        yield return AccessTools.Method(typeof(BlockEntityPitKiln), nameof(BlockEntityPitKiln.OnCreated));
        yield return AccessTools.Method(typeof(BlockEntityPitKiln), nameof(BlockEntityPitKiln.OnPlayerInteractStart));
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var getter = AccessTools.PropertyGetter(typeof(IPlayerInventoryManager), nameof(IPlayerInventoryManager.ActiveHotbarSlot));
        var getSupply = AccessTools.Method(typeof(PitKilnSupplyHand), nameof(GetSlot));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = getSupply;
                patched.Add(original);
            }
            yield return instruction;
        }
    }

    private static ItemSlot GetSlot(IPlayerInventoryManager manager) =>
        ReferenceEquals(manager, supplied.Manager) && supplied.Slot is { } slot ? slot : manager.ActiveHotbarSlot;
}
