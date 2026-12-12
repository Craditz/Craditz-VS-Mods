using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SqueezeSalve;

[HarmonyPatch]
internal static class MovementCollision
{
    private const float MaximumWidth = 0.8f;
    private const float MaximumHeight = 1.8f;
    private const float MaximumCrawlHeight = 0.95f;
    private const string CrawlDimensionMask = "crawlanddive:dimMask";
    private const int CrawlPose = 1;

    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> PhysicsMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(EntityBehaviorPlayerPhysics),
            nameof(EntityBehaviorPlayerPhysics.SimPhysics), [typeof(float), typeof(EntityPos)]);
        yield return AccessTools.DeclaredMethod(typeof(EntityBehaviorPlayerPhysics),
            nameof(EntityBehaviorPlayerPhysics.HandleRemotePhysics), [typeof(float), typeof(bool)]);
    }

    private readonly record struct PhysicsBounds(Cuboidf? Current, Cuboidf? Origin, Cuboidf? SneakProbe);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    private static void UseReducedBox(EntityBehaviorPlayerPhysics __instance,
        ref Cuboidf ___sneakTestCollisionbox, out PhysicsBounds __state)
    {
        __state = default;
        if (__instance.entity is not EntityPlayer player || !SalveSystem.IsApplied(player)
            || player.MountedOn != null || player.Controls.NoClip
            || player.CollisionBox is not { } current || player.OriginCollisionBox is not { } origin)
        {
            return;
        }

        // Crawl&Dive sets this flag on both sides for the crawl pose.
        float maximumHeight = (player.Attributes.GetInt(CrawlDimensionMask) & CrawlPose) != 0
            ? MaximumCrawlHeight : MaximumHeight;
        if (!NeedsCap(current, maximumHeight) && !NeedsCap(origin, maximumHeight)) return;

        __state = new PhysicsBounds(current, origin, ___sneakTestCollisionbox);
        player.CollisionBox = Cap(current, maximumHeight);
        player.OriginCollisionBox = Cap(origin, maximumHeight);
        if (___sneakTestCollisionbox is { } probe)
        {
            // Preserve any tighter existing ledge probe.
            float width = Math.Max(0.01f, player.CollisionBox.XSize - 0.2f);
            float length = Math.Max(0.01f, player.CollisionBox.ZSize - 0.2f);
            var reducedProbe = probe.Clone();
            LimitFootprint(reducedProbe, width, length);
            reducedProbe.Y2 = Math.Max(reducedProbe.Y1,
                Math.Min(reducedProbe.Y2, player.CollisionBox.Y2 / 2));
            ___sneakTestCollisionbox = reducedProbe;
        }
    }

    [HarmonyFinalizer]
    private static void RestoreBox(EntityBehaviorPlayerPhysics __instance,
        ref Cuboidf ___sneakTestCollisionbox, PhysicsBounds __state)
    {
        if (__state.Current == null) return;
        __instance.entity.CollisionBox = __state.Current;
        __instance.entity.OriginCollisionBox = __state.Origin!;
        ___sneakTestCollisionbox = __state.SneakProbe!;
    }

    internal static bool NeedsCap(Cuboidf box, float maximumHeight = MaximumHeight) =>
        box.XSize > MaximumWidth || box.ZSize > MaximumWidth || box.YSize > maximumHeight;

    internal static Cuboidf Cap(Cuboidf source, float maximumHeight = MaximumHeight)
    {
        Cuboidf box = source.Clone();
        LimitFootprint(box, MaximumWidth, MaximumWidth);
        box.Y2 = Math.Min(box.Y2, box.Y1 + maximumHeight);
        return box;
    }

    private static void LimitFootprint(Cuboidf box, float width, float length)
    {
        float insetX = Math.Max(0, box.XSize - width) / 2;
        float insetZ = Math.Max(0, box.ZSize - length) / 2;
        box.X1 += insetX;
        box.X2 -= insetX;
        box.Z1 += insetZ;
        box.Z2 -= insetZ;
    }
}

[HarmonyPatch(typeof(EntityPlayer), "canStandUp")]
internal static class SalveStandingClearance
{
    [ThreadStatic]
    private static CollisionTester? clearance;

    [HarmonyPostfix]
    private static void CheckReducedStandingBox(EntityPlayer __instance, ref bool __result)
    {
        if (__result || !SalveSystem.IsApplied(__instance) || __instance.MountedOn != null
            || __instance.OriginCollisionBox is not { } origin)
        {
            return;
        }

        // Use the ordinary standing height even while the current box is crouched.
        var standing = origin.Clone();
        standing.Y2 = __instance.Properties.CollisionBoxSize.Y;
        if (!MovementCollision.NeedsCap(standing)) return;

        var reduced = MovementCollision.Cap(standing);
        if (reduced.Y2 <= reduced.Y1 + 1f) return;
        reduced.Y1 += 1f; // The game's standing check examines the upper body.
        clearance ??= new CollisionTester();
        __result = !clearance.IsColliding(
            __instance.World.BlockAccessor, reduced, __instance.Pos.XYZ, false);
    }
}
