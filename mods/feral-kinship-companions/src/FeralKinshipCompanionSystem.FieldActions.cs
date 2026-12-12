#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private static int FieldGatherOption(Block block, IBlockAccessor blocks, BlockPos pos)
    {
        if (AiTaskFeralKinshipMowGrass.IsMowableGrass(block)) return 0;
        int natural = FeralKinshipNaturalCleanup.GetPriority(block);
        if (natural == 2) return 1;
        if (natural == 1) return 2;
        if (IsRipeResinLog(block)) return 3;
        if (block is BlockCrop crop && crop.CropProps != null && crop.CurrentCropStage >= crop.CropProps.GrowthStages
            && !IsWitheredPlantBlock(crop) && blocks.GetBlock(pos.DownCopy()) is not BlockFarmland) return 4;
        return -1;
    }

    private bool PlanFieldForageTarget(Entity worker, BlockEntityFeralKinshipWorkCart cart, BlockPos target,
        out int option)
    {
        var blocks = serverApi!.World.BlockAccessor;
        option = FieldGatherOption(blocks.GetBlock(target), blocks, target);
        return option >= 0 && (cart.Field.Gather & (1 << option)) != 0
            && CompanionCampBounds.Contains(target.X, target.Z, target.dimension,
                cart.Pos.X, cart.Pos.Z, cart.Pos.dimension, GetWorkCartRadius(worker))
            && CanCompanionModifyBlock(worker, target);
    }

    private FieldJob? PlanFieldForage(Entity worker, BlockEntityFeralKinshipWorkCart cart)
    {
        if (!TryGetWorkCartChoreQueue(worker, out var queue) || queue == null) return null;
        var world = serverApi!.World;
        foreach (var target in queue.FieldForage.OrderBy(pos => worker.Pos.SquareDistanceTo(pos.ToVec3d())))
        {
            if (!PlanFieldForageTarget(worker, cart, target, out int option)) continue;
            ItemStack? preview = option switch
            {
                0 => new ItemStack(world.GetItem(new AssetLocation("game:drygrass"))),
                3 => new ItemStack(world.GetItem(new AssetLocation("game:resin"))),
                _ => world.BlockAccessor.GetBlock(target).GetDrops(world, target, null)?.FirstOrDefault()
            };
            if (!TryGetFoxStorage(worker, out _, preview, requireFullStack: false)) continue;
            var job = CreateFieldJob(worker, cart, target, FieldWorkKind.Gather);
            if (job != null) return job;
        }
        return null;
    }

    internal bool RunFieldJob(Entity worker, FieldJob job)
    {
        bool applied = false;
        WithWorkCrewDropOrigin(job.Cart, () => applied = RunFieldJobCore(worker, job));
        return applied;
    }

    private bool RunFieldJobCore(Entity worker, FieldJob job)
    {
        if (worker is not EntityAgent agent || worker.Pos.SquareDistanceTo(job.Approach) > 1.45 * 1.45
            || !CanContinueFieldJob(worker, job)) return false;
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var field = job.Cart.Field;
        var target = job.Target;
        Block current = blocks.GetBlock(target);
        ItemStack? carried = worker.WatchedAttributes.GetItemstack(FoxStorageCarryKey);
        if (job.Supply != null && (carried == null || carried.Class != job.Supply.Class || carried.Id != job.Supply.Id)) return false;
        switch (job.Kind)
        {
            case FieldWorkKind.Gather:
                if (!GatherFieldResource(worker, job)) return false;
                break;
            case FieldWorkKind.Cut:
                if (!CutFieldGround(worker, job, current)) return false;
                break;
            case FieldWorkKind.Fill:
            case FieldWorkKind.Soil:
                if (!PlaceFieldSoil(worker, job, current, carried)) return false;
                break;
            case FieldWorkKind.Till:
                if (!TillFieldBed(target, current)) return false;
                break;
            case FieldWorkKind.Fence:
                if (current.Id != 0 || FieldBlockOccupied(target) || carried?.Block is not { } fence
                    || GetCompanionBlockAccessPlayer(worker) is not { } builder
                    || !PlaceFieldFence(builder, target, carried, fence)) return false;
                ConsumeFieldCargo(worker);
                break;
            case FieldWorkKind.Plant:
                if (carried == null || !PlantFieldSeed(agent, target, new DummySlot(carried))) return false;
                field.BedSeeds.TryAdd(FieldLayout.BedKey(target.X - job.Cart.Pos.X, target.Z - job.Cart.Pos.Z),
                    carried.Collectible.Code.ToString());
                ConsumeFieldCargo(worker);
                break;
            case FieldWorkKind.Harvest:
                if (!TryTakeFinishedProduct(worker, target, fieldWork: true)) return false;
                break;
            case FieldWorkKind.Water:
                if (current is not BlockCrop || blocks.GetBlockEntity(target.DownCopy()) is not BlockEntityFarmland farm
                    || field.Water < job.Seconds || farm.MoistureLevel >= FieldDryThreshold) return false;
                farm.WaterFarmland(job.Seconds, false);
                farm.MarkDirty(true);
                field.Water -= job.Seconds;
                break;
            case FieldWorkKind.Refill:
                if (world.GetBlock(FieldWateringCan) is not BlockWateringCan can) return false;
                field.Water = can.CapacitySeconds;
                world.PlaySoundAt(new AssetLocation("game:sounds/block/water"), target, 0, range: 12);
                break;
        }
        job.Cart.MarkDirty(true);
        SyncCartWorkBlock(target);
        return true;
    }

    private bool CutFieldGround(Entity worker, FieldJob job, Block current)
    {
        var target = job.Target;
        var field = job.Cart.Field;
        if (GetCompanionBlockAccessPlayer(worker) is not { } owner || field.Layout == null
            || !FieldGradeWork(owner, job.Cart.Pos,
                new BlockPos(target.X, field.GroundY, target.Z, target.dimension), field.Layout, out var fresh, out var action, out _)
            || action != FieldWorkKind.Cut || !target.Equals(fresh) || FieldBlockOccupied(target)) return false;
        var world = serverApi!.World;
        var drops = current.GetDrops(world, target, null);
        world.BlockAccessor.SetBlock(0, target);
        SaveFieldGroundDrops(job, drops);
        return true;
    }

    private bool PlaceFieldSoil(Entity worker, FieldJob job, Block current, ItemStack? carried)
    {
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var target = job.Target;
        var field = job.Cart.Field;
        bool fill = job.Kind == FieldWorkKind.Fill;
        if (fill ? current.Id != 0 || blocks.GetBlock(target, BlockLayersAccess.Fluid).IsLiquid()
            : !IsFieldGround(current) || blocks.GetBlockId(target.UpCopy()) != 0) return false;
        if (fill && (GetCompanionBlockAccessPlayer(worker) is not { } owner || field.Layout == null
            || !FieldGradeWork(owner, job.Cart.Pos,
                new BlockPos(target.X, field.GroundY, target.Z, target.dimension), field.Layout,
                out var nextFill, out var action, out _)
            || action != FieldWorkKind.Fill || !target.Equals(nextFill))) return false;
        if (FieldBlockOccupied(target)) return false;
        Block? replacement = job.StoredSoil == null ? carried?.Block : world.GetBlock(new AssetLocation(job.StoredSoil));
        if (replacement == null || !(fill ? IsGradeSoil(replacement) : IsCropSoil(replacement))
            || job.StoredSoil != null && field.Fill.GetValueOrDefault(job.StoredSoil) <= 0) return false;
        var drops = fill ? null : current.GetDrops(world, target, null);
        blocks.SetBlock(replacement.Id, target);
        if (job.StoredSoil == null) ConsumeFieldCargo(worker);
        else if (--field.Fill[job.StoredSoil] == 0) field.Fill.Remove(job.StoredSoil);
        SaveFieldGroundDrops(job, drops);
        return true;
    }

    private void SaveFieldGroundDrops(FieldJob job, ItemStack[]? drops)
    {
        if (drops == null) return;
        var field = job.Cart.Field;
        foreach (var stack in drops)
        {
            if (stack.StackSize <= 0) continue;
            if (stack.Block is { } soil && IsGradeSoil(soil))
            {
                string code = soil.Code.ToString();
                field.Fill[code] = field.Fill.GetValueOrDefault(code) + stack.StackSize;
            }
            else serverApi!.World.SpawnItemEntity(stack, job.Target.ToVec3d().Add(.5, .5, .5));
        }
    }

    private bool TillFieldBed(BlockPos target, Block current)
    {
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        if (!IsCropSoil(current) || blocks.GetBlockId(target.UpCopy()) != 0
            || blocks.GetBlock(target, BlockLayersAccess.Fluid).IsLiquid()
            || world.GetBlock(new AssetLocation("game", "farmland-dry-" + current.LastCodePart(1))) is not BlockFarmland tilled)
            return false;
        TreeAttribute? nutrition = null;
        if (blocks.GetBlockEntity(target) is BlockEntitySoilNutrition existing)
        {
            nutrition = new TreeAttribute();
            existing.ToTreeAttributes(nutrition);
        }
        blocks.SetBlock(tilled.Id, target);
        if (blocks.GetBlockEntity(target) is BlockEntityFarmland farmland)
        {
            farmland.OnCreatedFromSoil(current, nutrition);
            farmland.MarkDirty(true);
        }
        return true;
    }

    private bool PlaceFieldFence(IPlayer builder, BlockPos target, ItemStack carried, Block fence)
    {
        var world = serverApi!.World;
        var selection = new BlockSelection { Position = target, Face = BlockFacing.UP, HitPosition = new Vec3d(.5, .5, .5) };
        string failure = "";
        if (fence is BlockFence) return fence.TryPlaceBlock(world, builder, carried, selection, ref failure);
        if (!IsFieldGate(fence)) return false;
        Block? aligned = world.GetBlock(fence.CodeWithVariants(new[] { "type", "state" }, new[] { "n", "closed" }));
        if (aligned == null || !aligned.CanPlaceBlock(world, builder, selection, ref failure)) return false;
        world.BlockAccessor.SetBlock(aligned.Id, target);
        return true;
    }

    private bool FieldBlockOccupied(BlockPos target) => serverApi!.World.GetEntitiesAround(
        target.ToVec3d().Add(.5, 1, .5), 1.2f, 1.8f, e => e.Alive && e is EntityAgent
            && Math.Abs(e.Pos.X - target.X - .5) < .7 && Math.Abs(e.Pos.Z - target.Z - .5) < .7
            && e.Pos.InternalY >= target.InternalY - .2 && e.Pos.InternalY < target.InternalY + 2).Length > 0;

    private bool GatherFieldResource(Entity worker, FieldJob job)
    {
        if (!PlanFieldForageTarget(worker, job.Cart, job.Target, out int option) || HasFoxStorageCargo(worker)) return false;
        if (option == 3)
        {
            var resin = serverApi!.World.GetItem(new AssetLocation("game:resin"));
            return resin != null && TryGetFoxStorage(worker, out _, new ItemStack(resin), requireFullStack: false)
                && HarvestRipeResin(worker, job.Target);
        }
        if (option == 4) return TryTakeFinishedProduct(worker, job.Target, fieldWork: true);
        if (option != 0) return TryTakeNaturalStorageItem(worker, job.Target);
        Item? grass = serverApi!.World.GetItem(new AssetLocation("game:drygrass"));
        if (grass == null || !TryGetFoxStorage(worker, out _, new ItemStack(grass))) return false;
        serverApi.World.BlockAccessor.SetBlock(0, job.Target);
        SetFieldCargo(worker, new ItemStack(grass));
        return true;
    }

    private bool PlantFieldSeed(EntityAgent worker, BlockPos target, ItemSlot seed)
    {
        var blocks = serverApi!.World.BlockAccessor;
        return seed.Itemstack != null && FieldSeedCrop(seed.Itemstack) is { } crop
            && blocks.GetBlockEntity(target.DownCopy()) is BlockEntityFarmland land && land.CanPlant()
            && land.TryPlant(crop, seed, worker, new BlockSelection
            { Position = target.DownCopy(), Face = BlockFacing.UP, HitPosition = new Vec3d(.5, 1, .5) });
    }

    private void TryReseedFieldHarvest(Entity worker, BlockPos target, BlockCrop harvested, List<ItemStack> drops)
    {
        if (worker is not EntityAgent agent || !IsManagedFieldBed(worker, target)) return;
        ItemStack? seed = drops.FirstOrDefault(stack => FieldSeedCrop(stack) is { } crop
            && crop.Code.Domain == harvested.Code.Domain && crop.Variant["type"] == harvested.Variant["type"]);
        if (seed == null) return;
        ItemSlot seeds = new DummySlot(seed);
        CompanionReseeding.TryPlant(seeds, () => CanCompanionModifyBlock(worker, target),
            slot => PlantFieldSeed(agent, target, slot), () => serverApi!.World.BlockAccessor.GetBlockId(target) != 0);
        seed.StackSize = seeds.StackSize;
    }

    private bool IsManagedFieldBed(Entity worker, BlockPos crop) =>
        TryGetFieldCart(worker, out var cart) && cart!.Field.Mode == WorkCartFieldState.Farm
        && crop.Y == cart.Field.GroundY + 1 && crop.dimension == cart.Pos.dimension
        && cart.Field.Layout?.IsBed(crop.X - cart.Pos.X, crop.Z - cart.Pos.Z) == true;
}
