using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AnimalicaBodyTools.Systems;

[HarmonyPatch(typeof(EntityProjectile), "IsColliding")]
internal static class CrossbowRecovery
{
    internal const string Pending = "animalicaCrossbowTerrainRecovery";

    private static void Postfix(EntityProjectile __instance, bool ___beforeCollided)
    {
        if (!___beforeCollided || !__instance.Alive || __instance.World.Side != EnumAppSide.Server)
            return;

        var attributes = __instance.Attributes;
        if (!attributes.HasAttribute(Pending)) return;

        float survival = attributes.GetFloat(Pending);
        attributes.RemoveAttribute(Pending);
        if (survival <= 0 || (survival < 1 && __instance.World.Rand.NextDouble() >= survival))
            __instance.Die();
    }
}

// The ordinary arrow has already made its recovery roll on the entity hit.
[HarmonyPatch(typeof(EntityProjectileBase), "DamageProjectile")]
internal static class CrossbowEntityRecovery
{
    private static void Postfix(EntityProjectileBase __instance)
    {
        if (__instance.Attributes.HasAttribute(CrossbowRecovery.Pending))
            __instance.Attributes.RemoveAttribute(CrossbowRecovery.Pending);
    }
}
