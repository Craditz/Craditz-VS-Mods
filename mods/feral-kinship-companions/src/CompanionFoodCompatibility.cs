#nullable enable
using System;
using System.Linq;
using Vintagestory.API.Common;

namespace FeralKinshipCompanions;

/// <summary>
/// Food-role aliases for the plain food families audited in the owner's cached
/// mod sets. Nutrition alone is deliberately not a meat tag: nuts, beans and
/// some quest items are Protein too. Mixed meals keep their existing contracts.
/// These are additive Companion contracts; source mod assets stay untouched.
/// </summary>
internal static class CompanionFoodCompatibility
{
    private static readonly string[] Fruit = { "fruit" };
    private static readonly string[] Vegetable = { "vegetable", "tastyvegetable" };
    private static readonly string[] Grain = { "grain" };
    private static readonly string[] PlantProtein = { "grain", "vegetable", "fruit" };
    private static readonly string[] Meat = { "meat" };
    private static readonly string[] Fish = { "meat", "fish" };
    private static readonly string[] Egg = { "egg" };
    private static readonly string[] FishEgg = { "egg", "fish" };
    private static readonly string[] Insect = { "insect" };

    internal static bool IsUnsafe(ItemStack stack, FoodNutritionProperties? nutrition, string[]? nativeTags)
    {
        AssetLocation code = stack.Collectible.Code;
        // A dining portion is one solid item. Never swallow a liquid portion or
        // a drink vessel, or credit one hundredth of a litre as a full meal.
        if (stack.Collectible.Attributes?["waterTightContainerProps"].Exists == true
            || nutrition?.Intoxication > 0f || code.Domain is "pipeleaf" or "coffeeandtea") return true;
        string[] parts = code.Path.Split('-');
        if (parts.Any(p => p is "chocolate" or "cocoa" or "cocoapowder")
            || nativeTags?.Any(t => t is "poisonmash" or "poisonous") == true) return true;
        if (nutrition?.Health < 0f)
        {
            // Feverstone's ordinary raw/part-cooked meat carries the player's
            // indigestion penalty. Retain authored carnivore foods, without
            // allowing poisonous Protein items (e.g. toxic newt skins).
            bool rawMeat = nutrition.FoodCategory == EnumFoodCategory.Protein
                && nutrition.Health >= -3f
                && nativeTags?.Any(t => t is "meat" or "fish") == true
                && parts.Any(p => p is "raw" or "partcooked");
            if (!rawMeat) return true;
        }
        return false;
    }

    internal static string[]? GetTags(AssetLocation code, FoodNutritionProperties? nutrition)
    {
        string p = code.Path;
        string family = p.Split('-')[0];
        bool fruit = nutrition?.FoodCategory == EnumFoodCategory.Fruit;
        bool vegetable = nutrition?.FoodCategory == EnumFoodCategory.Vegetable;
        bool grain = nutrition?.FoodCategory == EnumFoodCategory.Grain;
        switch (code.Domain)
        {
            case "game":
                if (family == "fruit" && fruit) return Fruit;
                if (family is "vegetable" or "pickledvegetable" or "mushroom" && vegetable) return Vegetable;
                if (family == "grain" && grain || family == "bread" && grain && p.EndsWith("-perfect", StringComparison.Ordinal)) return Grain;
                if (family is "legume" or "pickledlegume" || p == "treeseed-walnut") return PlantProtein;
                if (family is "fish" or "fishraw" or "fishchunk") return Fish;
                if (family is "redmeat" or "bushmeat" or "poultry" or "fat") return Meat;
                if (family == "egg") return Egg;
                if (family == "insect") return Insect;
                break;
            case "wildcraftfruit":
                if (family is "fruit" or "dryfruit" or "berrymush" or "citruspeel" or "flower" && fruit) return Fruit;
                if (family is "vegetable" or "dryvegetable" or "pickledvegetable" or "jackfruitrags" or "flower" && vegetable) return Vegetable;
                if (family is "nut" or "groundnut") return PlantProtein;
                if (family == "bread" && grain && p.EndsWith("-perfect", StringComparison.Ordinal)) return Grain;
                break;
            case "wildcraftgrain":
                if (family is "grain" or "wholegrain" or "cookedgrain" or "bran" && grain) return Grain;
                if (family is "bread" or "flatbread" && grain && p.EndsWith("-perfect", StringComparison.Ordinal)) return Grain;
                if (family is "cookedsoya" or "groundsoybean" or "soakedsoybean" or "tofu") return PlantProtein;
                break;
            case "wildcrafttree":
                if (family == "leaves" && vegetable) return Vegetable;
                if (family == "treeseed") return PlantProtein;
                break;
            case "expandedfoods":
            case "wcfefcompat":
                if (family is "dryfruit" or "dehydratedfruit" or "fruitleather" && fruit) return Fruit;
                if (family is "choppedvegetable" or "cookedchoppedvegetable" or "cookedveggie" or "driedseaweed" or "choppedmushroom" or "cookedchoppedmushroom" or "cookedmushroom" && vegetable) return Vegetable;
                if (family is "breadcrumbs" or "acornbreadcrumbs" or "roastedgrain" or "hardtack" && grain) return Grain;
                if (family is "peanut" or "acornportion") return PlantProtein;
                break;
            case "efchefstricks":
                if (family == "breadcrumbfeed") return Grain;
                break;
            case "newworldcrops":
                if (family is "grain" or "pickledgrain" && grain) return Grain;
                if (family is "vegetable" or "pickledvegetable" && vegetable) return Vegetable;
                if (family is "legume" or "pickledlegume") return PlantProtein;
                if (family == "bread" && grain && p.EndsWith("-perfect", StringComparison.Ordinal)) return Grain;
                break;
            case "pemmican":
                if (family is "choppedvegetable" or "cookedchoppedvegetable" or "cookedvegetable" or "vegetable" or "pickledvegetable")
                    return grain ? Grain : vegetable ? Vegetable : null;
                if (family is "rusks" or "ruskspack" && grain) return Grain;
                if (family == "bread" && grain && p.EndsWith("-perfect", StringComparison.Ordinal)) return Grain;
                break;
            case "primitivesurvival":
                if (family == "fishfillet") return Fish;
                if (family is "fisheggs" or "fisheggscooked" or "caviar") return FishEgg;
                if (family == "nightcrawler") return Insect;
                break;
            case "seafarer":
                if (family == "premiumfish") return Fish;
                break;
        }
        return null;
    }

    internal static bool IsPlantProtein(AssetLocation code)
    {
        string family = code.Path.Split('-')[0];
        return code.Domain switch
        {
            "game" => family is "legume" or "pickledlegume" || code.Path == "treeseed-walnut",
            "wildcraftfruit" => family is "nut" or "groundnut",
            "wildcraftgrain" => family is "cookedsoya" or "groundsoybean" or "soakedsoybean" or "tofu",
            "wildcrafttree" => family == "treeseed",
            "expandedfoods" => family is "peanut" or "acornportion",
            "newworldcrops" => family is "legume" or "pickledlegume",
            _ => false
        };
    }
}
