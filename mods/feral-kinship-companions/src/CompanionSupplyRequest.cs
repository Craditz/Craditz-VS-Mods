#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Common;

namespace FeralKinshipCompanions;

internal enum SupplyAmount
{
    One, Some, ABit, GoodAmount, ALot, Carry
}

internal sealed record SupplyChoice(string Key, string[] Families, EnumTool? Tool = null)
{
    internal bool Matches(ItemSlot slot)
    {
        if (slot.Empty || slot.Itemstack?.Collectible is not CollectibleObject item) return false;
        if (Tool.HasValue) return item.GetTool(slot) == Tool;
        string path = item.Code.Path;
        return Families.Any(family => path == family || path.StartsWith(family + "-", StringComparison.Ordinal));
    }
}

internal static class CompanionSupplyRequest
{
    internal static readonly IReadOnlyList<SupplyChoice> Choices = new SupplyChoice[]
    {
        new("sticks", new[] { "stick" }),
        new("flint", new[] { "flint" }),
        new("stones", new[] { "stone" }),
        new("barren-dirt", new[] { "soil-verylow" }),
        new("low-dirt", new[] { "soil-low" }),
        new("medium-dirt", new[] { "soil-medium" }),
        new("high-dirt", new[] { "soil-high" }),
        new("terra-preta", new[] { "soil-compost", "terrapreta" }),
        new("bony-soil", new[] { "bonysoil" }),
        new("peat", new[] { "peat" }),
        new("sand", new[] { "sand" }),
        new("gravel", new[] { "gravel" }),
        new("clay", new[] { "clay" }),
        new("planks", new[] { "planks", "plank" }),
        new("logs", new[] { "log" }),
        new("firewood", new[] { "firewood" }),
        new("dry-grass", new[] { "drygrass" }),
        new("rope", new[] { "rope" }),
        new("charcoal", new[] { "charcoal" }),
        new("resin", new[] { "resin" }),
        new("torches", new[] { "torch-basic", "torch" }),
        new("ladders", new[] { "ladder" }),
        new("nails", new[] { "metalnailsandstrips" }),
        new("saw", Array.Empty<string>(), EnumTool.Saw),
        new("hammer", Array.Empty<string>(), EnumTool.Hammer),
        new("axe", Array.Empty<string>(), EnumTool.Axe),
        new("pickaxe", Array.Empty<string>(), EnumTool.Pickaxe),
        new("shovel", Array.Empty<string>(), EnumTool.Shovel),
        new("knife", Array.Empty<string>(), EnumTool.Knife),
        new("shears", Array.Empty<string>(), EnumTool.Shears),
        new("hoe", Array.Empty<string>(), EnumTool.Hoe),
        new("chisel", Array.Empty<string>(), EnumTool.Chisel)
    };

    internal static SupplyChoice? Find(string? key) =>
        Choices.FirstOrDefault(choice => choice.Key == key);

    internal static (int Min, int Max) QuantityRange(SupplyAmount amount, int stackSize)
    {
        if (stackSize <= 1)
        {
            int count = (int)amount + 1;
            return (count, count);
        }

        (double min, double max) = amount switch
        {
            SupplyAmount.Some => (0.05, 0.10),
            SupplyAmount.ABit => (0.30, 0.40),
            SupplyAmount.GoodAmount => (0.80, 1.20),
            SupplyAmount.ALot => (1.30, 2.00),
            SupplyAmount.Carry => (4.00, 4.00),
            _ => (0, 0)
        };
        int low = (int)Math.Clamp(Math.Ceiling(stackSize * min), 1, int.MaxValue);
        int high = (int)Math.Clamp(Math.Floor(stackSize * max), 1, int.MaxValue);
        if (low <= high) return (low, high);
        int nearest = (int)Math.Clamp(Math.Round(stackSize * (min + max) / 2), 1, int.MaxValue);
        return (nearest, nearest);
    }
}

public sealed partial class FoxPackRecordV2
{
    [ProtoMember(212)] public string BackpackSupplyItem = string.Empty;
}
