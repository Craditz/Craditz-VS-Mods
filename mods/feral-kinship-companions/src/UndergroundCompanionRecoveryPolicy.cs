using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

internal static class UndergroundCompanionRecoveryPolicy
{
    internal static bool ShouldRecover(
        int dimension,
        bool swimming,
        bool teleporting,
        bool mounted,
        bool intersectsTerrain)
    {
        return dimension == 0
            && !swimming
            && !teleporting
            && !mounted
            && intersectsTerrain;
    }

    internal static IEnumerable<int> EnumerateVerticalOffsets(int verticalRange)
    {
        yield return 0;
        for (int distance = 1; distance <= Math.Max(0, verticalRange); distance++)
        {
            yield return distance;
            yield return -distance;
        }
    }

    // A bed occupies its own floor cell. Exhaust the surrounding floor before
    // considering a different elevation in the bed's column (often the roof).
    internal static IEnumerable<(int X, int Y, int Z)> Landings(
        BlockPos origin, int firstRadius, int maxRadius, int verticalRange)
    {
        foreach (int dy in EnumerateVerticalOffsets(verticalRange))
        for (int radius = firstRadius; radius <= maxRadius; radius++)
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != radius) continue;
            yield return (origin.X + dx, origin.Y + dy, origin.Z + dz);
        }
    }

    // Preserve single steps and open slopes. A ceiling over the lower end
    // or an unsupported upper deck separates rooms, even if the deck itself
    // has plenty of headroom. Never use that deck as an indoor fallback.
    internal static bool SharesLevel(IBlockAccessor blocks, BlockPos origin, BlockPos feet)
    {
        if (origin.dimension != feet.dimension) return false;
        if (Math.Abs(feet.Y - origin.Y) <= 1) return true;

        BlockPos lower = feet.Y > origin.Y ? origin : feet;
        BlockPos upper = feet.Y > origin.Y ? feet : origin;
        BlockPos probe = lower.Copy();
        for (int y = lower.Y + 1; y < upper.Y; y++)
        {
            probe.Y = y;
            if (blocks.GetChunkAtBlockPos(probe) == null ||
                blocks.GetBlock(probe).GetCollisionBoxes(blocks, probe) is { Length: > 0 }) return false;
        }
        // When dropping to an open landing beside an airborne owner there
        // may be no floor at the origin. Do not require one in that case.
        if (feet.Y < origin.Y) return true;
        probe.Set(upper);
        for (int y = lower.Y; y < upper.Y - 1; y++)
        {
            probe.Y = y;
            if (blocks.GetChunkAtBlockPos(probe) == null ||
                blocks.GetBlock(probe).GetCollisionBoxes(blocks, probe) is not { Length: > 0 }) return false;
        }
        return true;
    }
}
