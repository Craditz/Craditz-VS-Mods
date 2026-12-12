using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

/// <summary>
/// A Companion that is returning home is no longer a valid target for the
/// ordinary target-acquisition paths used by vanilla hostile AI. The system
/// also clears active hostile tasks when Return Home begins; these guards keep
/// the same enemy from immediately selecting the Companion again next tick.
/// </summary>
internal static class FeralKinshipReturningTargetGuard
{
    private static readonly FieldInfo? TaskEntityField = AccessTools.Field(typeof(AiTaskBase), "entity");
    private static readonly FieldInfo? LastAttackerField = AccessTools.Field(typeof(AiTaskBaseTargetable), "attackedByEntity");
    private static readonly PropertyInfo? RecentlyAttackedProperty = AccessTools.Property(typeof(AiTaskBaseTargetable), "RecentlyAttacked");
    internal static bool BlocksTarget(Entity target)
    {
        return FeralKinshipCompanionSystem.IsTamedFox(target)
            && FeralKinshipCompanionSystem.GetCompanionActivityMode(target)
                == CompanionActivityMode.ReturnHome;
    }

    internal static bool BlocksOwnedDirewolfCompanionTarget(AiTaskBaseTargetable task, Entity target)
    {
        if (task is not (AiTaskMeleeAttack or AiTaskSeekEntity)
            || string.IsNullOrWhiteSpace(FeralKinshipCompanionSystem.GetCompanionOwnerUid(target))
            || !FeralKinshipCompanionSystem.IsTamedFox(target))
        {
            return false;
        }

        EntityAgent? seeker = TaskEntityField?.GetValue(task) as EntityAgent;
        if (seeker?.Code is not { Domain: "feverstonewilds", Path: "tame-direwolf-male" or "tame-direwolf-female" })
        {
            return false;
        }

        // Feverstone's PetAI tasks can select any entity code. Apply the same
        // companion exclusion as Kinship's combat selection to their ordinary
        // acquisition paths. The source tasks handle retaliation separately.
        return !string.IsNullOrWhiteSpace(FeralKinshipCompanionSystem.GetCompanionOwnerUid(seeker))
            && string.Equals(
                FeralKinshipCompanionSystem.GetDomesticationStatus(seeker)?.GetString("domesticationLevel"),
                "DOMESTICATED",
                System.StringComparison.OrdinalIgnoreCase);
    }

    internal static bool BlocksOwnedJuvenileTarget(AiTaskBaseTargetable task, Entity target)
    {
        if (target is not EntityPlayer player) return false;
        EntityAgent? seeker = TaskEntityField?.GetValue(task) as EntityAgent;
        if (seeker == null) return false;
        if (!FeralKinshipCompanionSystem.IsCompanionJuvenile(seeker)) return false;
        string ownerUid = FeralKinshipCompanionSystem.GetCompanionOwnerUid(seeker);
        if (string.IsNullOrWhiteSpace(ownerUid)) return false;
        if (string.Equals(ownerUid, player.PlayerUID, System.StringComparison.Ordinal)) return true;
        // Visitors are not a reason to flee. Keep the native recent-aggressor
        // exception and damage-triggered startle; do not change combat tasks.
        return task is AiTaskFleeEntity && LastAttackerField != null && RecentlyAttackedProperty != null
            && !IsRecentAggressor(player, LastAttackerField.GetValue(task) as Entity,
                RecentlyAttackedProperty.GetValue(task) is true);
    }

    internal static bool IsRecentAggressor(Entity target, Entity? attacker, bool recent) =>
        recent && attacker?.EntityId == target.EntityId;
}

// Refactored flee tasks have a separate target-acquisition base. Resolve it
// optionally so this fix does not introduce a mandatory newer-engine type.
[HarmonyPatch]
internal static class FeralKinshipJuvenileRefactoredFleePatch
{
    private static readonly System.Type? FleeType = AccessTools.TypeByName("Vintagestory.GameContent.AiTaskFleeEntityR");
    private static readonly System.Type? BaseType = AccessTools.TypeByName("Vintagestory.GameContent.AiTaskBaseTargetableR");
    private static readonly MethodInfo? TargetMethod = BaseType == null ? null : AccessTools.DeclaredMethod(BaseType, "IsTargetableEntity");
    private static readonly FieldInfo? EntityField = BaseType == null ? null : AccessTools.Field(BaseType, "entity");
    private static readonly FieldInfo? AttackerField = BaseType == null ? null : AccessTools.Field(BaseType, "attackedByEntity");
    private static readonly PropertyInfo? RecentProperty = BaseType == null ? null : AccessTools.Property(BaseType, "RecentlyAttacked");
    private static bool Prepare() => FleeType != null && TargetMethod != null && EntityField != null && AttackerField != null && RecentProperty != null;
    private static IEnumerable<MethodBase> TargetMethods() { if (TargetMethod != null) yield return TargetMethod; }
    private static bool Prefix(object __instance, [HarmonyArgument(0)] Entity target, ref bool __result)
    {
        if (target is not EntityPlayer || FleeType?.IsInstanceOfType(__instance) != true
            || EntityField?.GetValue(__instance) is not EntityAgent animal
            || !FeralKinshipCompanionSystem.IsCompanionJuvenile(animal)
            || string.IsNullOrWhiteSpace(FeralKinshipCompanionSystem.GetCompanionOwnerUid(animal))
            || FeralKinshipReturningTargetGuard.IsRecentAggressor(target,
                AttackerField?.GetValue(__instance) as Entity, RecentProperty?.GetValue(__instance) is true)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(AiTaskBaseTargetable), nameof(AiTaskBaseTargetable.IsTargetableEntity))]
internal static class FeralKinshipReturningTargetPatch
{
    private static bool Prefix(AiTaskBaseTargetable __instance, Entity e, ref bool __result)
    {
        if ((!__instance.AggressiveTargeting
                || (!FeralKinshipReturningTargetGuard.BlocksTarget(e)
                    && !FeralKinshipReturningTargetGuard.BlocksOwnedDirewolfCompanionTarget(__instance, e)))
            && !FeralKinshipReturningTargetGuard.BlocksOwnedJuvenileTarget(__instance, e))
        {
            return true;
        }

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(AiTaskBaseTargetable), nameof(AiTaskBaseTargetable.IsTargetableEntityNoTagsAll))]
internal static class FeralKinshipReturningTargetNoTagsAllPatch
{
    private static bool Prefix(AiTaskBaseTargetable __instance, Entity e, ref bool __result)
    {
        if ((!__instance.AggressiveTargeting
                || (!FeralKinshipReturningTargetGuard.BlocksTarget(e)
                    && !FeralKinshipReturningTargetGuard.BlocksOwnedDirewolfCompanionTarget(__instance, e)))
            && !FeralKinshipReturningTargetGuard.BlocksOwnedJuvenileTarget(__instance, e))
        {
            return true;
        }

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(AiTaskBaseTargetable), nameof(AiTaskBaseTargetable.IsTargetableEntityNoTagsNoAll))]
internal static class FeralKinshipReturningTargetNoTagsNoAllPatch
{
    private static bool Prefix(AiTaskBaseTargetable __instance, Entity e, ref bool __result)
    {
        if ((!__instance.AggressiveTargeting
                || (!FeralKinshipReturningTargetGuard.BlocksTarget(e)
                    && !FeralKinshipReturningTargetGuard.BlocksOwnedDirewolfCompanionTarget(__instance, e)))
            && !FeralKinshipReturningTargetGuard.BlocksOwnedJuvenileTarget(__instance, e))
        {
            return true;
        }

        __result = false;
        return false;
    }
}
