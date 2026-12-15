#nullable enable
using System;
using HarmonyLib;
using Vintagestory.API.MathTools;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal static class CompanionFlapHooks
{
    internal const string Owner = "feralkinshipcompanions.companion-flaps";
    private static readonly object gate = new();
    private static Harmony? hooks;
    private static int leases;

    // A local server and client may share one CLR. Install once across both,
    // and keep hooks alive until both systems have released their lease.
    // These patch classes deliberately have no assembly-wide Harmony attributes.
    internal static void Acquire()
    {
        lock (gate)
        {
            if (leases > 0) { leases++; return; }
            var harmony = new Harmony(Owner);
            try
            {
                Add(harmony, typeof(CollisionTester), nameof(CollisionTester.ApplyTerrainCollision), typeof(CompanionFlapPhysicsPatch));
                Add(harmony, typeof(MultiCollisionTester), nameof(MultiCollisionTester.ApplyTerrainCollision), typeof(CompanionFlapMultiPhysicsPatch));
                Add(harmony, typeof(CachingCollisionTester), nameof(CachingCollisionTester.PushOutFromBlocks), typeof(CompanionFlapPushOutPatch));
                Add(harmony, typeof(EntityBehaviorControlledPhysics), nameof(EntityBehaviorControlledPhysics.ApplyTests), typeof(CompanionFlapControlledPhysicsPatch));
                Add(harmony, typeof(EntityBehaviorPlayerPhysics), nameof(EntityBehaviorPlayerPhysics.OnPhysicsTick), typeof(CompanionFlapPlayerPhysicsPatch));
                Add(harmony, typeof(WaypointsTraverser), nameof(WaypointsTraverser.PreparePathfinderTask), typeof(CompanionFlapAsyncSearchPatch), true);
                Add(harmony, typeof(WaypointsTraverser), "FindPath", typeof(CompanionFlapSyncSearchPatch));
                Add(harmony, typeof(WaypointsTraverser), "FindEscapePath", typeof(CompanionFlapSyncSearchPatch));
                Add(harmony, typeof(AStar), nameof(AStar.FindPathOrEscapePath), typeof(CompanionFlapSearchPatch));
                Add(harmony, typeof(AStar), "traversable", typeof(CompanionFlapNodePatch));
                Add(harmony, typeof(AStar), nameof(AStar.ToWaypoints), typeof(CompanionFlapWaypointPatch), true);
                hooks = harmony; leases = 1;
            }
            catch { harmony.UnpatchAll(Owner); throw; }
        }
    }
    private static void Add(Harmony harmony, Type target, string method, Type patch, bool postfix = false)
    {
        var original = AccessTools.Method(target, method) ?? throw new MissingMethodException(target.FullName, method);
        if (postfix) harmony.Patch(original, postfix: new HarmonyMethod(AccessTools.Method(patch, "Postfix")));
        else harmony.Patch(original, prefix: new HarmonyMethod(AccessTools.Method(patch, "Prefix")),
            finalizer: new HarmonyMethod(AccessTools.Method(patch, "Finalizer")));
    }
    internal static void Release(int count)
    {
        if (count <= 0) return;
        lock (gate)
        {
            leases = Math.Max(0, leases - count);
            if (leases != 0) return;
            hooks?.UnpatchAll(Owner); hooks = null;
        }
    }
}
