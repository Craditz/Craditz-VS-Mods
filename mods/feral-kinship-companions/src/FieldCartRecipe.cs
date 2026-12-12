#nullable enable
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private const string FieldRecipeHarmonyId = "feralkinshipcompanions.field-cart-recipe";
    private static Harmony? fieldRecipeHarmony;
    private static int fieldRecipeUsers;

    private static void InstallFieldRecipeGuard()
    {
        if (fieldRecipeUsers++ != 0) return;
        fieldRecipeHarmony = new Harmony(FieldRecipeHarmonyId);
        fieldRecipeHarmony.Patch(AccessTools.Method(typeof(GridRecipe), nameof(GridRecipe.Matches)),
            postfix: new HarmonyMethod(typeof(FeralKinshipCompanionSystem), nameof(FieldRecipeMatch)));
        fieldRecipeHarmony.Patch(AccessTools.Method(typeof(GridRecipe), nameof(GridRecipe.ConsumeInput)),
            prefix: new HarmonyMethod(typeof(FeralKinshipCompanionSystem), nameof(FieldRecipeConsume)));
    }

    private static void RemoveFieldRecipeGuard()
    {
        if (--fieldRecipeUsers != 0) return;
        fieldRecipeHarmony?.UnpatchAll(FieldRecipeHarmonyId);
        fieldRecipeHarmony = null;
    }

    private static void FieldRecipeMatch(GridRecipe __instance, ItemSlot[] __2, ref bool __result)
    {
        if (__result) __result = FieldRecipeCanUse(__instance, __2);
    }

    private static bool FieldRecipeConsume(GridRecipe __instance, ItemSlot[] __1, ref bool __result)
    {
        if (FieldRecipeCanUse(__instance, __1)) return true;
        __result = false;
        return false;
    }

    private static bool FieldRecipeCanUse(GridRecipe recipe, ItemSlot[] slots)
    {
        if (recipe.Output?.Code is not { Domain: "feralkinshipcompanions", Path: "workcart-field-north" })
            return true;
        foreach (ItemSlot slot in slots)
        {
            if (slot.Itemstack is not { Collectible: BlockBucket bucket } stack) continue;
            if (bucket.GetContent(stack)?.StackSize > 0) return false;
        }
        return true;
    }
}
