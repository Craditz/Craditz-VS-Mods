#nullable enable
using System.Linq;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private WorkCampJob? PlanCampDoors(Entity fox, BlockEntityFeralKinshipWorkCart cart, bool underground, ref string issue)
    {
        var blocks = serverApi!.World.BlockAccessor;
        foreach (var door in WorkCartCampState.Doors(underground))
        {
            if (cart.Camp.Built.Contains(door.Key)) continue;
            bool ready = true;
            foreach (var trim in WorkCartCampState.DoorTrim(door))
            {
                var at = CampTarget(cart, trim);
                if (blocks.GetChunkAtBlockPos(at) != null)
                {
                    Block existing = blocks.GetBlock(at);
                    if (existing.SideSolid[BlockFacing.FromCode(cart.Camp.FlapSide).Index]
                        && !blocks.GetBlock(at, BlockLayersAccess.Fluid).IsLiquid()) continue;
                }
                ready = false;
                var build = PlanCampStep(fox, cart, trim, ref issue);
                if (build != null) return build;
            }
            if (!ready) continue;
            var flap = PlanCampStep(fox, cart, door, ref issue);
            if (flap != null) return flap;
        }
        return null;
    }

    private IEnumerable<(BlockPos At, Block? Prop)> CampRoofCourse(BlockEntityFeralKinshipWorkCart cart, WorkCampStep course)
    {
        var world = serverApi!.World;
        var towardRight = BlockFacing.FromCode(cart.Camp.FlapSide).GetCW();
        var leftSlope = world.GetBlock(new AssetLocation("feralkinshipcompanions", $"slantedroofing-thatch-{towardRight.Code}-free"));
        var rightSlope = world.GetBlock(new AssetLocation("feralkinshipcompanions", $"slantedroofing-thatch-{towardRight.Opposite.Code}-free"));
        string ridgeAxis = towardRight.Axis == EnumAxis.X ? "ns" : "we";
        var ridge = world.GetBlock(new AssetLocation("feralkinshipcompanions", $"slantedroofingridge-thatch-{ridgeAxis}-free"));
        var boards = world.GetBlock(new AssetLocation("feralkinshipcompanions:planks-pine-ud"));
        int eaves = course.Annex > 0 ? 4 : 5;
        bool gable = course.Annex > 0 ? course.Z == WorkCartCampState.AnnexStart(false, course.Annex) + 4
            : course.Z is 5 or 12;
        BlockPos At(int x, int y) => cart.Camp.Position(cart.Pos, course with { X = x, Y = y });

        for (int x = -eaves; x <= eaves; x++)
        {
            int roofY = eaves + 3 - System.Math.Abs(x);
            if (gable)
                for (int y = 4; y < roofY; y++) yield return (At(x, y), boards);
            yield return (At(x, roofY), x < 0 ? leftSlope : x > 0 ? rightSlope : ridge);
        }
    }

    private bool CanBuildCampRoof(Entity fox, BlockEntityFeralKinshipWorkCart cart, BlockPos at, Block? prop)
    {
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        double offsetX = at.X - cart.Pos.X, offsetZ = at.Z - cart.Pos.Z;
        return prop is { Id: > 0 } && at.Y < blocks.MapSizeY - 1
            && offsetX * offsetX + offsetZ * offsetZ <= cart.Camp.Radius * cart.Camp.Radius
            && blocks.GetChunkAtBlockPos(at) != null && CanCompanionModifyBlock(fox, at)
            && blocks.GetBlock(at, BlockLayersAccess.Solid).Id == 0
            && blocks.GetBlock(at, BlockLayersAccess.Fluid).Id == 0;
    }

    private bool ApplyCampRoof(Entity fox, WorkCampJob job)
    {
        var blocks = serverApi!.World.BlockAccessor;
        var course = CampRoofCourse(job.Cart, job.Step).ToArray();
        if (course.Any(piece => !CanBuildCampRoof(fox, job.Cart, piece.At, piece.Prop) || CampOccupied(piece.At)))
            return false;

        foreach (var (at, prop) in course) blocks.SetBlock(prop!.Id, at);
        job.Cart.Camp.Built.Add(job.Step.Key);
        job.Cart.MarkDirty(true);
        SetCampStatus(job.Cart, "Adding the thatched roof.");
        return true;
    }

    private static readonly string[] CampPropCodes =
        ["table-normal", "chair-green", "lognarrow-placed-cypress-ud", "clayplanter-red-fired"];


}

public sealed class BlockFeralKinshipCampDecor : Block
{
    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack,
        BlockSelection blockSel, ref string failureCode)
    {
        failureCode = "camp-built-only";
        return false;
    }

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer,
        float dropQuantityMultiplier = 1f) => System.Array.Empty<ItemStack>();

    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos) => null!;
}



public sealed class BlockEntityFeralKinshipCampFlower : BlockEntity
{
    internal string FlowerCode { get; private set; } = "";

    internal void SetFlower(Block flower)
    {
        FlowerCode = flower.Code.ToString();
        MarkDirty(true);
    }

    public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessellator)
    {
        if (Api is ICoreClientAPI client && FlowerCode.Length != 0
            && client.World.GetBlock(new AssetLocation(FlowerCode)) is { Id: > 0 } flower
            && client.TesselatorManager.GetDefaultBlockMesh(flower) is { } mesh)
            mesher.AddMeshData(mesh);
        return true;
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetString("flowerCode", FlowerCode);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
    {
        base.FromTreeAttributes(tree, worldForResolving);
        string prior = FlowerCode;
        FlowerCode = tree.GetString("flowerCode", "");
        if (Api is ICoreClientAPI client && prior != FlowerCode) client.World.BlockAccessor.MarkBlockDirty(Pos);
    }
}
