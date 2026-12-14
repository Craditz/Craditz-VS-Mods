using System;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinship;

internal sealed class FeverstoneKinshipTargeting : IDisposable
{
    private const string Domain = "feverstonewilds";
    private readonly Harmony harmony = new("feralkinship.feverstonewilds");

    public void Install(ICoreServerAPI api)
    {
        var patch = new HarmonyMethod(typeof(FeverstoneKinshipTargeting), nameof(FilterTarget));
        foreach (string name in new[] {
            nameof(AiTaskBaseTargetable.IsTargetableEntity),
            nameof(AiTaskBaseTargetable.IsTargetableEntityNoTagsNoAll),
            nameof(AiTaskBaseTargetable.IsTargetableEntityNoTagsAll)
        })
        {
            harmony.Patch(AccessTools.Method(typeof(AiTaskBaseTargetable), name,
                new[] { typeof(Entity), typeof(float) }), prefix: patch);
        }

        PatchOptional(api, "FeverstoneWilds.AiTaskGriffonGuardNest", "IsIntruder",
            new[] { typeof(Entity), typeof(Entity), typeof(double), typeof(EnumGameMode) },
            nameof(FilterNestIntruder));
        PatchOptional(api, "FeverstoneWilds.Commands.FSWildsBehavior", "CanAttack",
            new[] { typeof(Entity), typeof(Entity), typeof(bool) },
            nameof(FilterNativeCombat));
    }

    private void PatchOptional(ICoreServerAPI api, string typeName, string methodName, Type[] signature, string patch)
    {
        Type? type = AccessTools.TypeByName(typeName);
        var method = type == null ? null : AccessTools.Method(type, methodName, signature);
        if (method == null)
        {
            api.Logger.Warning("[feralkinship] Feverstone kinship could not attach to {0}.{1}.", typeName, methodName);
            return;
        }
        harmony.Patch(method, postfix: new HarmonyMethod(typeof(FeverstoneKinshipTargeting), patch));
    }

    private static bool FilterTarget(AiTaskBaseTargetable __instance, Entity __0, EntityAgent ___entity,
        Entity ___attackedByEntity, long ___attackedByEntityMs, ref bool __result)
    {
        if (___entity?.Code?.Domain != Domain || __0 is not EntityPlayer player) return true;
        if (__instance is not (AiTaskSeekEntity or AiTaskMeleeAttack or AiTaskFleeEntity)
            && __instance.GetType().FullName is not (
                "FeverstoneWilds.Flight.AiTask.AiTaskFlightSeekEntity"
                or "FeverstoneWilds.Flight.AiTask.AiTaskFlightMeleeAttack")) return true;
        if (!IsKin(___entity, player) || (___attackedByEntity == player
            && ___entity.World.ElapsedMilliseconds - ___attackedByEntityMs < 30_000)) return true;
        __result = false;
        return false;
    }

    private static void FilterNestIntruder(Entity __0, Entity __1, ref bool __result)
    {
        if (__result && __1?.Code?.Domain == Domain && __0 is EntityPlayer player
            && FeralRaceResolver.GetRace(player) == "griffon") __result = false;
    }

    private static void FilterNativeCombat(Entity __0, Entity __1, bool __2, ref bool __result)
    {
        if (__result && !__2 && __0 is EntityAgent animal && animal.Code?.Domain == Domain
            && __1 is EntityPlayer player && IsKin(animal, player)) __result = false;
    }

    private static bool IsKin(EntityAgent animal, EntityPlayer player) =>
        FeralRaceResolver.GetAnimalRace(animal) is string race && race == FeralRaceResolver.GetRace(player);

    public void Dispose() => harmony.UnpatchAll(harmony.Id);
}
