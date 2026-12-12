#nullable enable
using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private WorkCampJob? PlanCampFlower(Entity fox, BlockEntityFeralKinshipWorkCart cart)
    {
        var state = cart.Camp;
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var step = WorkCartCampState.Flower;
        var target = state.Position(cart.Pos, step);
        if (blocks.GetBlockId(target) != 0 || !CampSiteSafe(fox, cart, step, target, blocks.GetBlock(target), false, out _)
            || !TryCampApproach(fox, target, out var approach)) return null;
        int edge = (int)Math.Ceiling(state.Radius);
        int width = edge * 2 + 1;
        int count = width * width;
        for (int scanned = 0; scanned < Math.Min(count, 120); scanned++)
        {
            int column = state.FlowerColumn++ % count;
            if (state.FlowerColumn == count) state.FlowerColumn = 0;
            int dx = column % width - edge, dz = column / width - edge;
            if (dx * dx + dz * dz > state.Radius * state.Radius) continue;
            var at = cart.Pos.AddCopy(dx, 0, dz);
            if (blocks.GetChunkAtBlockPos(at) == null) continue;
            int surface = blocks.GetRainMapHeightAt(at);
            for (int y = surface + 1; y >= surface - 2; y--)
            {
                at.Y = y;
                Block flower = blocks.GetBlock(at);
                if (at.Equals(target) || !CampFlower(flower) || !CanCompanionModifyBlock(fox, at)
                    || IsCampEdited(cart, at) || !TryCampApproach(fox, at, out var source)
                    || source == null) continue;
                return new(cart, step, target, approach!, 0, flower, [], [source], at.Copy());
            }
        }
        return null;
    }

    private static bool CampFlower(Block block) => block is not BlockFeralKinshipCampDecor && block.Code is { } code
        && block.BlockMaterial == EnumBlockMaterial.Plant && block.EntityClass == null
        && code.Path.StartsWith("flower-", StringComparison.Ordinal);

    private bool TransplantCampFlower(Entity fox, WorkCampJob job, IPlayer owner)
    {
        if (job.FlowerSource is not { } source || !CanCompanionModifyBlock(fox, source)
            || IsCampEdited(job.Cart, source) || job.Building == null) return false;
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        if (blocks.GetChunkAtBlockPos(source) == null || blocks.GetBlockId(source) != job.Building.Id) return false;
        var soil = blocks.GetBlock(job.Target.DownCopy());
        if (soil.BlockMaterial != EnumBlockMaterial.Soil) return false;
        var selection = new BlockSelection { Position = job.Target, Face = BlockFacing.UP, HitPosition = new(.5, .5, .5) };
        string refusal = "";


        string flowerPath = job.Building.Code.Path;
        if (flowerPath.EndsWith("-snow", StringComparison.Ordinal)) flowerPath = flowerPath[..^5] + "-free";
        Block? prop = job.Building.Code.Domain == "game"
            ? world.GetBlock(new AssetLocation("feralkinshipcompanions", flowerPath))
            : null;
        bool dynamicDisplay = prop?.Id is not > 0;
        if (dynamicDisplay) prop = world.GetBlock(new AssetLocation("feralkinshipcompanions:campflower"));
        if (prop?.Id is not > 0 || !prop.CanPlaceBlock(world, owner, selection, ref refusal)
            || !prop.DoPlaceBlock(world, owner, selection, new ItemStack(prop))) return false;
        if (dynamicDisplay)
        {
            if (blocks.GetBlockEntity(job.Target) is not BlockEntityFeralKinshipCampFlower display)
            {
                if (blocks.GetBlockId(job.Target) == prop.Id) blocks.SetBlock(0, job.Target);
                return false;
            }
            display.SetFlower(job.Building);
        }

        blocks.SetBlock(0, source);
        job.Cart.Camp.Built.Add(job.Step.Key);
        SyncCartWorkBlock(source);
        SyncCartWorkBlock(job.Target);
        job.Cart.MarkDirty(true);
        return true;
    }

    private static string CampEditKey(BlockPos at) => $"{at.X},{at.Y},{at.Z}";
    private static bool IsCampEdited(BlockEntityFeralKinshipWorkCart cart, BlockPos at) =>
        cart.Camp.Edited.Contains(CampEditKey(at));

    private void OnPlayerBrokeCampLight(IServerPlayer player, int oldBlockId, BlockSelection selection) =>
        ObserveCampPlayerEdit(selection?.Position, oldBlockId, false);

    private void ObserveCampPlayerEdit(BlockPos? at, int oldBlockId, bool placing)
    {
        if (at == null || serverApi == null || packRepository?.Loaded != true) return;
        var old = serverApi.World.GetBlock(oldBlockId);
        bool torch = IsManagedCampTorch(old, "lit") || IsManagedCampTorch(old, "burnedout")
            || IsManagedCampTorch(old, "extinct");
        bool flower = placing && CampFlower(serverApi.World.BlockAccessor.GetBlock(at));
        bool natural = placing && CampNatural(serverApi.World.BlockAccessor.GetBlock(at));
        if (!torch && !flower && !natural) return;
        foreach (var record in packRepository.GetAllWorkCarts())
        {
            if (!WorkCartCampState.Supported(record.Kind) || record.Dimension != at.dimension
                || Math.Abs(record.X - at.X) > 72 || Math.Abs(record.Z - at.Z) > 72
                || serverApi.World.BlockAccessor.GetBlockEntity(new BlockPos(record.X, record.Y, record.Z, record.Dimension))
                    is not BlockEntityFeralKinshipWorkCart cart || cart.Camp.Radius <= 0) continue;
            bool changed = false;
            if (torch)
            {
                foreach (var step in CampLights(cart, record.Kind))
                {
                    if (CampTarget(cart, step).Equals(at)) changed |= cart.Camp.ManagedLights.Remove(step.Key);
                }
            }
            if (natural && WorkCartCampState.BelowGround(record.Kind) && at.Y >= cart.Pos.Y - 5 && at.Y <= cart.Pos.Y + 2
                && at.HorDistanceSqTo(cart.Pos.X, cart.Pos.Z) <= 225
                && WorkCartCampState.Digout().Any(step => CampTarget(cart, step).Equals(at)))
                changed |= cart.Camp.Edited.Add(CampEditKey(at));
            if (flower
                && at.HorDistanceSqTo(cart.Pos.X, cart.Pos.Z) <= cart.Camp.Radius * cart.Camp.Radius)
                changed |= cart.Camp.Edited.Add(CampEditKey(at));
            if (changed) cart.MarkDirty(true);
        }
    }

    private static BlockPos CampTarget(BlockEntityFeralKinshipWorkCart cart, WorkCampStep step) =>
        step.Stage < 0 ? cart.Pos.AddCopy(step.X, step.Y, step.Z) : cart.Camp.Position(cart.Pos, step);

    private bool FieldCampUsesSurface(BlockPos origin, BlockPos ground)
    {
        if (serverApi?.World.BlockAccessor.GetBlockEntity(origin) is not BlockEntityFeralKinshipWorkCart cart
            || !cart.Camp.Strict && !cart.Camp.HasPlacedTrunk) return false;
        // Field camps face along the existing farm's north service lane.
        int dx = ground.X - origin.X, z = origin.Z - ground.Z;
        return Math.Abs(dx) <= 1 && z is >= 2 and <= 6
            || z == 1 && dx is -4 or -3 or -2 or 2 or 4 or 5;
    }
}

