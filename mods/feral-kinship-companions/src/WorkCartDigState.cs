#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace FeralKinshipCompanions;

/// <summary>Selections belong to the placed cart, independently of worker duties.</summary>
internal sealed class WorkCartDigState
{
    internal bool Enabled = true;
    internal HashSet<string> Materials = new(StringComparer.Ordinal)
        { "soil-high", "soil-compost", "clay", "bonysoil", "peat" };

    internal void Save(ITreeAttribute tree)
    {
        tree.SetBool("digEnabled", Enabled);
        tree["digMaterials"] = new StringArrayAttribute(Materials.OrderBy(x => x).ToArray());
    }

    internal void Load(ITreeAttribute tree)
    {
        Enabled = tree.GetBool("digEnabled", true);
        if (tree.HasAttribute("digMaterials"))
            Materials = new HashSet<string>((tree["digMaterials"] as StringArrayAttribute)?.value ?? Array.Empty<string>(), StringComparer.Ordinal);
    }

    // Enumerate all loaded shovel-material families, including modded blocks.
    // Functional blocks (farmland, containers, etc.) are never excavation targets.
    internal static string? Category(Block? block)
    {
        if (block?.Code == null || block.Id == 0 || block.EntityClass != null
            || block.Code.Path.StartsWith("farmland", StringComparison.Ordinal)) return null;
        if (block.BlockMaterial is not (EnumBlockMaterial.Soil or EnumBlockMaterial.Sand
            or EnumBlockMaterial.Gravel or EnumBlockMaterial.Snow)) return null;
        string root = block.FirstCodePart();
        if (block.Code.Domain == "game")
        {
            if (root == "soil") return "soil-" + (block.Variant["fertility"] ?? "other");
            if (root == "rawclay") return "clay";
            if (root is "peat" or "bonysoil" or "sand" or "gravel") return root;
            if (block.BlockMaterial == EnumBlockMaterial.Snow) return "snow";
        }
        return block.Code.Domain + ":" + root;
    }

    internal static string Label(string category, Block representative) => category switch
    {
        "soil-high" => Lang.Get("game:block-soil-high-none"),
        "soil-compost" => Lang.Get("game:block-soil-compost-none"),
        "soil-medium" => Lang.Get("game:block-soil-medium-none"),
        "soil-low" => Lang.Get("game:block-soil-low-none"),
        "soil-verylow" => Lang.Get("game:block-soil-verylow-none"),
        "clay" => CompanionLang.Get("ui-dig-clay"),
        "peat" => CompanionLang.Get("ui-dig-peat"),
        "bonysoil" => CompanionLang.Get("ui-dig-bonysoil"),
        "sand" => CompanionLang.Get("ui-dig-sand"),
        "gravel" => CompanionLang.Get("ui-dig-gravel"),
        "snow" => CompanionLang.Get("ui-dig-snow"),
        "game:saltpeter" => Lang.Get("game:item-saltpeter"),
        _ => new ItemStack(representative).GetName() + " (" + category + ")"
    };
}
