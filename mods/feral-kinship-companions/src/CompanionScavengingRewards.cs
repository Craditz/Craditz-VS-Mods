#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal sealed record ScavengingTable(string Id, int Weight);
internal sealed record ScavengingCarcass(Item Item, EntityProperties? Source, string[] AnimalKinds, EntityProperties[] Sources);

/// <summary>Uses loaded rewards and native item attributes without requiring optional assemblies.</summary>
internal sealed class CompanionScavengingRewards
{
    private readonly ICoreServerAPI api;
    private readonly List<Block> sandSources = new();
    private readonly List<Block> bonySources = new();
    private readonly List<ScavengingCarcass> carcasses = new();
    private readonly List<Item> fish = new();
    private readonly List<Item> treeSeeds = new();
    private readonly List<Item> books = new();
    private readonly List<Item> supplies = new();
    private readonly BlockPan? pan;

    internal CompanionScavengingRewards(ICoreServerAPI api)
    {
        this.api = api;
        pan = api.World.Blocks.OfType<BlockPan>().FirstOrDefault();
        foreach (Block block in api.World.Blocks)
        {
            if (block.IsMissing || block.Code == null || block.Attributes?.IsTrue("pannable") != true
                || block.Variant.ContainsKey("layer")) continue;
            if (block.FirstCodePart() == "bonysoil") bonySources.Add(block);
            else sandSources.Add(block);
        }

        Type? carcassType = AccessTools.TypeByName("Butchering.src.common.item.ItemButcherable");
        Type? bookType = AccessTools.TypeByName("XLib.XLeveling.ItemSkillBook");
        var sourceAnimals = BuildCarcassSources();
        foreach (Item item in api.World.Items)
        {
            if (item.IsMissing || item.Code == null) continue;
            if (carcassType?.IsInstanceOfType(item) == true && item.Variant["state"] == "dead"
                && FitsOrdinaryChest(new ItemStack(item)))
            {
                sourceAnimals.TryGetValue(CarcassKey(item), out var sources);
                sources ??= FindCarcassFamilySources(item);
                if (sources.Count == 0)
                {
                    api.Logger.Warning("[FeralKinshipCompanions] Scavenging carcass {0} has no registered source animal.", item.Code);
                    continue;
                }
                foreach (var family in sources.GroupBy(AnimalKind, StringComparer.OrdinalIgnoreCase))
                    carcasses.Add(new(item, family.First(), new[] { family.Key }, family.ToArray()));
            }
            if (item.Code.Path.StartsWith("fishraw-", StringComparison.Ordinal) && item.MaxStackSize >= 16)
                fish.Add(item);
            if (item.Code.Path.StartsWith("treeseed-", StringComparison.Ordinal)) treeSeeds.Add(item);
            if (bookType?.IsInstanceOfType(item) == true) books.Add(item);
        }
        foreach (string code in new[] { "game:flaxtwine", "game:rope", "game:metalnailsandstrips-copper", "game:sewingkit" })
        {
            if (api.World.GetItem(new AssetLocation(code)) is { IsMissing: false } item) supplies.Add(item);
        }
    }

    internal IReadOnlyList<ScavengingCarcass> Carcasses => carcasses;

    internal static bool FitsOrdinaryChest(ItemStack stack)
    {
        var inventory = new InventoryGeneric(1, "chest", "companion-scavenging-preview", null);
        return inventory[0].CanHold(new DummySlot(stack));
    }

    private static string CarcassKey(Item item) => item.Variant.ContainsKey("texture")
        ? item.CodeWithVariant("texture", "1").ToString() : item.Code.ToString();

    private Dictionary<string, List<EntityProperties>> BuildCarcassSources()
    {
        var result = new Dictionary<string, List<EntityProperties>>(StringComparer.OrdinalIgnoreCase);
        foreach (EntityProperties animal in api.World.EntityTypes)
        {
            JsonObject? behavior = animal.Server?.BehaviorsAsJsonObj?.FirstOrDefault(b => b["code"].AsString() == "butcherable");
            string? code = behavior?["item"].AsString();
            if (string.IsNullOrEmpty(code) || api.World.GetItem(AssetLocation.Create(code, animal.Code.Domain)) is not { } item)
                continue;
            string key = CarcassKey(item);
            if (!result.TryGetValue(key, out var sources)) result[key] = sources = new();
            sources.Add(animal);
        }
        return result;
    }

    private List<EntityProperties> FindCarcassFamilySources(Item item)
    {
        // Some vanilla carcass coats/ages have no exact pickup mapping. Their native item family
        // still identifies the animal, whose registered harvest blueprint supplies the drops.
        string family = item.FirstCodePart();
        if (family.StartsWith("dead", StringComparison.Ordinal)) family = family[4..];
        var sources = api.World.EntityTypes.Where(animal => AnimalKind(animal) == family
            && animal.Server?.BehaviorsAsJsonObj?.Any(b => b["code"].AsString() == "harvestable") == true).ToList();
        bool baby = item.Variant.TryGetValue("type", out string? age) && age == "baby";
        var sameAge = sources.Where(animal => CompanionNativeRecruitmentCatalog.IsJuvenile(animal) == baby).ToList();
        return sameAge.Count > 0 ? sameAge : sources;
    }

    internal static string AnimalKind(EntityProperties animal)
    {
        string original = CompanionSpeciesPresentation.SourceCode(animal, animal.Code.ToString());
        string code = string.IsNullOrEmpty(original) ? animal.Code.ToString() : original;
        if (CompanionSpeciesCatalog.TryGetRecruitmentVariant(code, out var species, out var variant))
        {
            string kind = FotsaSpeciesBonusCatalog.Equivalent(FotsaSpeciesBonusCatalog.Resolve(species.Id, variant.TameEntityCode));
            if (kind.Length > 0 && kind != "tamables-critters") return kind;
        }
        if (CompanionSpeciesCatalog.TryGetByTameEntityCode(animal.Code, out species)
            && !CompanionNativeRecruitmentCatalog.IsNative(species)) return species.Id;

        // The audited FotSA mapping also classifies wild sources when the taming provider is absent.
        var source = new AssetLocation(code);
        string mapped = FotsaSpeciesBonusCatalog.Resolve("tamables-fotsa", "tamablesfotsa:tame-" + source.Domain + "-" + source.Path);
        if (mapped.Length > 0) return FotsaSpeciesBonusCatalog.Equivalent(mapped);
        animal.Variant.TryGetValue("genus", out string? genus);
        genus = genus?.ToLowerInvariant();
        if (genus is "vulpes" or "urocyon" or "otocyon" or "nyctereutes") return "fox";
        if (genus is "canis" or "aenocyon" or "lycaon" or "cuon") return "wolf";
        if (genus == "procyon") return "raccoon";
        if (!string.IsNullOrEmpty(genus)) return source.Domain + ":" + genus;
        animal.Variant.TryGetValue("species", out string? speciesName);
        if (!string.IsNullOrEmpty(speciesName)) return source.Domain + ":" + source.Path.Split('-')[0] + ":" + speciesName;
        return source.Path.Split('-')[0];
    }

    internal IReadOnlyList<ScavengingTable> AvailableTables(Entity scavenger)
    {
        var result = new List<ScavengingTable>();
        if (pan != null && bonySources.Any(HasPanningPool)) result.Add(new("panning-bony", 30));
        if (pan != null && sandSources.Any(HasPanningPool)) result.Add(new("panning-sand", 20));
        if (HasRandomizer("game:stackrandomizer-seed") || treeSeeds.Count > 0) result.Add(new("plants", 15));
        if (api.ModLoader.IsModEnabled("butchering") && EligibleCarcasses(scavenger).Any()) result.Add(new("carcass", 15));
        if (fish.Count > 0) result.Add(new("fishing", 10));
        if (supplies.Count > 0 || HasRandomizer("game:stackrandomizer-accessory-lowstatus")) result.Add(new("belongings", 5));
        if (books.Count > 0 && GetBookSkills().Count > 0) result.Add(new("skillbook", 5));
        return result;
    }

    internal ItemStack? Roll(Entity scavenger, string table, Random random, System.Func<string, ItemStack?> resolveRandomizer)
    {
        if (table == "panning-bony") return RollPan(bonySources, random);
        if (table == "panning-sand") return RollPan(sandSources, random);
        if (random.NextDouble() < .5) return null;

        switch (table)
        {
            case "plants":
                if (treeSeeds.Count > 0 && (random.NextDouble() < .25 || !HasRandomizer("game:stackrandomizer-seed")))
                    return new ItemStack(treeSeeds[random.Next(treeSeeds.Count)]);
                return resolveRandomizer("game:stackrandomizer-seed");
            case "carcass":
                var eligible = EligibleCarcasses(scavenger).ToArray();
                return eligible.Length == 0 ? null : CreateCarcass(eligible[random.Next(eligible.Length)], random);
            case "fishing":
                return fish.Count == 0 ? null : new ItemStack(fish[random.Next(fish.Count)]);
            case "belongings":
                if (supplies.Count > 0 && random.NextDouble() < .5)
                    return new ItemStack(supplies[random.Next(supplies.Count)]);
                return resolveRandomizer("game:stackrandomizer-accessory-lowstatus");
            case "skillbook":
                return CreateSkillBook(random);
            default:
                return null;
        }
    }

    internal IEnumerable<ScavengingCarcass> EligibleCarcasses(Entity scavenger)
    {
        string kind = AnimalKind(scavenger.Properties);
        return carcasses.Where(c => !c.AnimalKinds.Contains(kind, StringComparer.OrdinalIgnoreCase));
    }

    internal ItemStack CreateCarcass(ScavengingCarcass carcass, Random random)
    {
        var stack = new ItemStack(carcass.Item);
        EntityProperties source = carcass.Sources[random.Next(carcass.Sources.Length)];
        stack.Attributes.SetString("feralKinshipScavengedAnimal", source.Code.ToString());
        JsonObject[] behaviors = source.Server?.BehaviorsAsJsonObj ?? Array.Empty<JsonObject>();
        JsonObject? harvest = behaviors.FirstOrDefault(b => b["code"].AsString() == "harvestable");
        float weight = harvest?["fixedweight"].AsBool(false) == true ? 1f : .66f + (float)random.NextDouble() * .20f;
        stack.Attributes.SetFloat("animalWeight", weight);
        BlockDropItemStack[] drops = harvest?["drops"].AsObject<BlockDropItemStack[]>() ?? Array.Empty<BlockDropItemStack>();
        stack.Attributes.SetString("AnimalDrops", JsonConvert.SerializeObject(drops));
        JsonObject? decay = behaviors.FirstOrDefault(b => b["code"].AsString() == "deaddecay");
        string? remains = decay?["decayedBlock"].AsString();
        if (!string.IsNullOrEmpty(remains)) stack.Attributes.SetString("AnimalCarcass", remains);
        return stack;
    }

    private Dictionary<string, PanningDrop[]>? PanPools => pan == null ? null
        : AccessTools.Field(typeof(BlockPan), "dropsBySourceMat")?.GetValue(pan) as Dictionary<string, PanningDrop[]>;

    private PanningDrop[]? PoolFor(Block source)
    {
        PanningDrop[]? result = null;
        if (PanPools is not { } pools) return null;
        foreach (var entry in pools)
            if (WildcardUtil.Match(entry.Key, source.Code.ToShortString())) result = entry.Value;
        return result;
    }

    private bool HasPanningPool(Block source) => PoolFor(source) is { Length: > 0 };

    private ItemStack? RollPan(List<Block> sources, Random random)
    {
        Block[] available = sources.Where(HasPanningPool).ToArray();
        if (available.Length == 0) return null;
        Block source = available[random.Next(available.Length)];
        PanningDrop[] drops = PoolFor(source)!.ToArray();
        drops.Shuffle(random);
        foreach (PanningDrop drop in drops)
        {
            double roll = random.NextDouble();
            ItemStack? stack = drop.ResolvedItemstack;
            if (drop.Code.Path.Contains("{rocktype}", StringComparison.Ordinal))
            {
                if (!source.Variant.TryGetValue("rock", out string? rock)) continue;
                var code = new AssetLocation(drop.Code.Domain, drop.Code.Path.Replace("{rocktype}", rock));
                CollectibleObject? collectible = drop.Type == EnumItemClass.Block ? api.World.GetBlock(code) : api.World.GetItem(code);
                stack = collectible == null || collectible.IsMissing ? null : new ItemStack(collectible, drop.StackSize);
                if (stack != null && drop.Attributes?.ToAttribute() is ITreeAttribute attributes) stack.Attributes = attributes;
            }
            // Animal finds use normal, unmodified panning odds. Player class/skill stats belong to the player.
            if (roll < drop.Chance.nextFloat(1, random) && stack?.Collectible is { IsMissing: false }) return stack.Clone();
        }
        return null;
    }

    private bool HasRandomizer(string code) => api.World.GetItem(new AssetLocation(code)) is { IsMissing: false };

    private static object? Member(object? value, string name) => value == null ? null
        : AccessTools.Property(value.GetType(), name)?.GetValue(value) ?? AccessTools.Field(value.GetType(), name)?.GetValue(value);

    private object? Leveling => (api.ModLoader.IsModEnabled("xskills") || api.ModLoader.IsModEnabled("xskillsfork"))
        ? api.ModLoader.GetModSystem("XLib.XLeveling.XLeveling") : null;

    private List<(string Name, float Experience)> GetBookSkills()
    {
        object? leveling = Leveling;
        object? config = Member(leveling, "Config");
        float multiplier = Convert.ToSingle(Member(config, "skillBookExpMult") ?? 1f);
        float chance = Convert.ToSingle(Member(config, "skillBookChanceMult") ?? 1f);
        var result = new List<(string, float)>();
        if (!float.IsFinite(multiplier) || multiplier <= 0 || chance <= 0
            || Member(Member(leveling, "SkillSetTemplate"), "Skills") is not IEnumerable skills) return result;
        foreach (object skill in skills)
        {
            if (Member(skill, "Enabled") is not true || Member(skill, "Name") is not string name) continue;
            float experience = Convert.ToSingle(Member(skill, "ExpBase") ?? 0f) * .25f * multiplier;
            if (float.IsFinite(experience) && experience > 0) result.Add((name, experience));
        }
        return result;
    }

    private ItemStack? CreateSkillBook(Random random)
    {
        var skills = GetBookSkills();
        if (skills.Count == 0 || books.Count == 0) return null;
        var skill = skills[random.Next(skills.Count)];
        var stack = new ItemStack(books[random.Next(books.Count)]);
        stack.Attributes.SetString("skill", skill.Name);
        stack.Attributes.SetFloat("experience", skill.Experience);
        return stack;
    }
}
