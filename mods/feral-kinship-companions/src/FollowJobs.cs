#nullable enable

using System;
using System.Linq;
using System.Numerics;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal enum FollowJob
{
    Enemies, WildAnimals, WildKin, Ruins, Flint, Copper, Tin, Beehives, Resin,
    WildCrops, GoodSoil, Peat, Clay, FireClay
}

internal static class FollowJobs
{
    internal const string RangeTalent = "alert-senses";
    internal const int LargestBlockRange = 32;
    internal static readonly (string Key, int Radius, int Height)[] Options =
    {
        ("enemies", 28, 9), ("wild-animals", 24, 9), ("wild-kin", 28, 9), ("ruins", 36, 10),
        ("flint", 10, 5), ("copper", 14, 5), ("tin", 16, 5), ("beehives", 20, 12),
        ("resin", 14, 12), ("wild-crops", 14, 5), ("good-soil", 12, 5), ("peat", 12, 5),
        ("clay", 12, 5), ("fire-clay", 16, 5)
    };

    internal const int All = (1 << 14) - 1;
    internal const int BlockJobs = All & ~15;
    internal const int AnimalJobs = 7;

    internal static bool Enabled(int mask, FollowJob job) => (mask & (1 << (int)job)) != 0;

    internal static double Scale(int mask) => 1 - 0.03 * Math.Max(0, BitOperations.PopCount((uint)(mask & All)) - 1);

    internal static double Radius(int mask, FollowJob job, int rank) =>
        Options[(int)job].Radius * Scale(mask) * (1 + .20 * Math.Clamp(rank, 0, 3));

    internal static bool InRange(int mask, FollowJob job, int rank, double dx, double dy, double dz)
    {
        double radius = Radius(mask, job, rank);
        return Enabled(mask, job) && Math.Abs(dy) <= Options[(int)job].Height && dx * dx + dz * dz <= radius * radius;
    }

    internal static FollowJob? BlockJob(Block block)
    {
        var code = block.Code;
        if (code == null) return null;
        string path = code.Path;
        if (path.StartsWith("looseflints-", StringComparison.Ordinal)) return FollowJob.Flint;
        if (path.StartsWith("looseores-", StringComparison.Ordinal))
        {
            if (path.StartsWith("looseores-nativecopper-", StringComparison.Ordinal)
                || path.StartsWith("looseores-malachite-", StringComparison.Ordinal)) return FollowJob.Copper;
            if (path.StartsWith("looseores-cassiterite-", StringComparison.Ordinal)) return FollowJob.Tin;
        }
        if (CompanionMilestoneRules.IsNaturalBeehiveBlockPath(path)) return FollowJob.Beehives;
        if (path.StartsWith("log-resin-", StringComparison.Ordinal)) return FollowJob.Resin;
        if (block is BlockCrop) return FollowJob.WildCrops;
        if (path.StartsWith("soil-high-", StringComparison.Ordinal)
            || path.StartsWith("soil-compost-", StringComparison.Ordinal)) return FollowJob.GoodSoil;
        if (path.StartsWith("peat-", StringComparison.Ordinal)) return FollowJob.Peat;
        if (path.StartsWith("rawclay-fire-", StringComparison.Ordinal)) return FollowJob.FireClay;
        if (path.StartsWith("rawclay-", StringComparison.Ordinal)) return FollowJob.Clay;
        return null;
    }

    internal static string SpeciesKey(AssetLocation? code, CompanionSpeciesProfile? nativeTameProfile = null)
    {
        if (code == null) return string.Empty;
        string domain = code.Domain;
        string path = code.Path;
        if (nativeTameProfile != null && path.StartsWith(nativeTameProfile.TameCodePathBase + "-", StringComparison.Ordinal)
            && path.StartsWith("tame", StringComparison.Ordinal) && nativeTameProfile.WildCodeTemplate.StartsWith("game:"))
        {
            domain = "game";
            path = path[4..];
        }
        if (domain == "game" && path.StartsWith("fox-", StringComparison.Ordinal)) return "game:fox";

        // Preserve provider namespace and the breed/species portion. A broad
        // compatibility profile can represent dozens of unrelated species.
        string species = string.Join("-", path.Split('-').Where(part => part is not
            ("male" or "female" or "adult" or "baby" or "juvenile" or "young"
            or "pup" or "calf" or "piglet" or "kit" or "kitten" or "lamb"
            or "hen" or "rooster" or "chick")));
        return species.Length == 0 ? string.Empty : domain + ":" + species;
    }

    internal static string Direction(double dx, double dy, double dz)
    {
        if (dx * dx + dz * dz < 9) return dy > 2 ? "above" : dy < -2 ? "below" : "nearby";
        double bearing = Math.Atan2(dx, -dz) * (4d / Math.PI);
        return (((int)Math.Round(bearing) + 8) % 8) switch
        {
            0 => "north", 1 => "northeast", 2 => "east", 3 => "southeast",
            4 => "south", 5 => "southwest", 6 => "west", _ => "northwest"
        };
    }
}

public sealed partial class FoxPackRecordV2
{
    [ProtoBuf.ProtoMember(213)] public int FollowJobsMask;
}
