#nullable enable
using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal static class CompanionFlapAccess
{
    // A block has no entity argument. Permission is scoped to one synchronous
    // physics/search call, restored even on exceptions, and never stored on a block.
    [ThreadStatic] private static bool permitted;
    internal static bool Permitted => permitted;
    internal readonly struct Scope : IDisposable
    {
        private readonly bool previous;
        internal Scope(bool allow) { previous = permitted; permitted = allow; }
        public void Dispose() => permitted = previous;
    }
    private sealed class ActorBox { internal WeakReference<Entity>? Actor; }
    private sealed class CacheOwner { internal Entity? Actor; internal bool Allowed; }
    private static readonly ConditionalWeakTable<Cuboidf, ActorBox> actors = new();
    private static readonly ConditionalWeakTable<CollisionTester, CacheOwner> caches = new();
    internal static bool Allows(Entity? entity)
    {
        if (entity is EntityPlayer player) return !string.IsNullOrWhiteSpace(player.PlayerUID);
        return entity is EntityAgent && FeralKinshipCompanionSystem.IsFlapCompanion(entity);
    }
    internal static void Bind(Cuboidf? box, Entity? entity)
    {
        if (box == null || entity == null) return;
        ActorBox owner = actors.GetOrCreateValue(box);
        if (owner.Actor == null) owner.Actor = new WeakReference<Entity>(entity);
        else if (!owner.Actor.TryGetTarget(out Entity? previous) || !ReferenceEquals(previous, entity)) owner.Actor.SetTarget(entity);
    }
    internal static Scope Enter(Entity? entity)
    {
        Bind(entity?.CollisionBox, entity);
        return new Scope(Allows(entity));
    }
    internal static Scope Search(Cuboidf box)
    {
        Entity? actor = null;
        if (actors.TryGetValue(box, out ActorBox? owner)) owner.Actor?.TryGetTarget(out actor);
        return new Scope(Allows(actor));
    }
    internal static Scope Physics(CollisionTester tester, Entity entity, EntityPos pos)
    {
        bool allow = Allows(entity);
        if (tester is CachingCollisionTester cached)
        {
            CacheOwner owner = caches.GetOrCreateValue(tester);
            // The same bounds can otherwise reuse a player's open passage for
            // a hostile body, or retain a sealed box after admission changes.
            if (!ReferenceEquals(owner.Actor, entity) || owner.Allowed != allow) cached.NewTick(pos);
            owner.Actor = entity; owner.Allowed = allow;
        }
        Bind(entity.CollisionBox, entity);
        return new Scope(allow);
    }
    internal static Exception? Finish(Exception? error, Scope scope) { scope.Dispose(); return error; }
}

public partial class FeralKinshipCompanionSystem
{
    internal static bool IsFlapCompanion(Entity entity)
    {
        // Positive admission/owner identity, not species names, tameness alone,
        // hostility flags or a list of vanilla monsters. Babies retain these IDs.
        var status = GetDomesticationStatus(entity);
        return status != null && !string.IsNullOrWhiteSpace(status.GetString(FoxIdKey, string.Empty))
            && !string.IsNullOrWhiteSpace(status.GetString("owner", string.Empty)) && IsTamedFox(entity);
    }
}

internal static class CompanionFlapPhysicsPatch
{
    private static void Prefix(CollisionTester __instance, Entity entity, EntityPos entityPos, out CompanionFlapAccess.Scope __state)
        => __state = CompanionFlapAccess.Physics(__instance, entity, entityPos);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapMultiPhysicsPatch
{
    private static void Prefix(Entity entity, out CompanionFlapAccess.Scope __state) => __state = CompanionFlapAccess.Enter(entity);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapPushOutPatch
{
    private static void Prefix(CachingCollisionTester __instance, Entity entity, out CompanionFlapAccess.Scope __state)
        => __state = CompanionFlapAccess.Physics(__instance, entity, entity.Pos);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapControlledPhysicsPatch
{
    private static void Prefix(EntityBehaviorControlledPhysics __instance, out CompanionFlapAccess.Scope __state) => __state = CompanionFlapAccess.Enter(__instance.Entity);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapPlayerPhysicsPatch
{
    private static void Prefix(EntityBehaviorPlayerPhysics __instance, out CompanionFlapAccess.Scope __state) => __state = CompanionFlapAccess.Enter(__instance.Entity);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapAsyncSearchPatch
{
    private static void Postfix(EntityAgent ___entity, PathfinderTask __result) => CompanionFlapAccess.Bind(__result.collisionBox, ___entity);
}
internal static class CompanionFlapSyncSearchPatch
{
    private static void Prefix(EntityAgent ___entity, out CompanionFlapAccess.Scope __state) => __state = CompanionFlapAccess.Enter(___entity);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
internal static class CompanionFlapSearchPatch
{
    private static void Prefix(Cuboidf entityCollBox, out CompanionFlapAccess.Scope __state) => __state = CompanionFlapAccess.Search(entityCollBox);
    private static Exception? Finalizer(Exception? __exception, CompanionFlapAccess.Scope __state) => CompanionFlapAccess.Finish(__exception, __state);
}
