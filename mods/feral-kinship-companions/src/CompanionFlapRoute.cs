#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Essentials;

namespace FeralKinshipCompanions;

// A two-block opening is centered on the seam between two path nodes.
// Use that seam for both the clearance check and the actual walking target.
// Keep the original body, frame, support tests and actor admission rules.
internal static class CompanionFlapRoute
{
    [ThreadStatic] private static BlockPos? scratch;

    internal static bool TryCenter(IBlockAccessor blocks, BlockPos node, Cuboidf box, out double x, out double z)
    {
        x = z = .5;
        if (box.XSize <= .8125f && box.ZSize <= .8125f) return false;

        // Include both landings. Wide bodies overlap the wall before their
        // center reaches the panel, and must stay aligned until clear of it.
        BlockPos pos = scratch ??= new BlockPos(node.dimension);
        pos.dimension = node.dimension;
        for (int i = 0; i < 5; i++)
        {
            int dx = i == 1 ? 1 : i == 2 ? -1 : 0;
            int dz = i == 3 ? 1 : i == 4 ? -1 : 0;
            Block block = blocks.GetBlock(pos.Set(node.X + dx, node.Y, node.Z + dz), BlockLayersAccess.Solid);
            if (block is not BlockFeralKinshipLargeFlap
                || !BlockFeralKinshipLargeFlap.Describe(block, out var cell)
                || cell.V != 0 || cell.Size != 2) continue;

            var axis = cell.Axis;
            int u = cell.U - (cell.Legacy ? 1 : 0);
            if (u is < 0 or > 1 || axis.X * dx + axis.Z * dz != 0) continue;
            x += (.5 - u) * axis.X;
            z += (.5 - u) * axis.Z;
            return true;
        }
        return false;
    }
}

internal static class CompanionFlapNodePatch
{
    internal readonly record struct Offset(double X, double Z, bool Changed);
    // Only nodes on the short approach to a flap acquire an override. Path
    // conversion happens after the actor's search scope has been released.
    internal static readonly ConditionalWeakTable<PathNode, Vec3d> Centers = new();

    private static void Prefix(AStar __instance, ICachingBlockAccessor ___blockAccess,
        PathNode node, Cuboidf entityCollBox, out Offset __state)
    {
        __state = default;
        if (!CompanionFlapAccess.Permitted ||
            !CompanionFlapRoute.TryCenter(___blockAccess, node, entityCollBox, out double x, out double z)) return;
        __state = new(__instance.centerOffsetX, __instance.centerOffsetZ, true);
        __instance.centerOffsetX = x;
        __instance.centerOffsetZ = z;
        Centers.AddOrUpdate(node, new Vec3d(x, 0, z));
    }

    private static void Finalizer(AStar __instance, Offset __state)
    {
        if (!__state.Changed) return;
        __instance.centerOffsetX = __state.X;
        __instance.centerOffsetZ = __state.Z;
    }
}

internal static class CompanionFlapWaypointPatch
{
    private static void Postfix(List<PathNode> path, List<Vec3d> __result)
    {
        // Vanilla skips the first step. Keep that step when it is the
        // alignment point for an animal starting next to a narrow opening.
        if (path.Count != __result.Count + 1) return;
        for (int i = 1; i < path.Count; i++)
        {
            PathNode node = path[i];
            if (!CompanionFlapNodePatch.Centers.TryGetValue(node, out var offset)) continue;
            __result[i - 1].Set(node.X + offset.X, node.InternalY, node.Z + offset.Z);
        }
        if (CompanionFlapNodePatch.Centers.TryGetValue(path[0], out var first))
            __result.Insert(0, path[0].ToWaypoint().Add(first));
    }
}
