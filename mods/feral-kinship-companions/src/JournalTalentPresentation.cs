#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Datastructures;

namespace FeralKinshipCompanions;

internal static class JournalTalentPresentation
{
    internal static JournalTalent[] Pack(IReadOnlyList<string>? unlocked, int range, int capacity, int points)
    {
        int Rank(string id) => id == "far-reaching-pack" ? range : id == "many-trails" ? capacity : unlocked?.Contains(id) == true ? 1 : 0;
        return PackTalentCatalog.Groups.SelectMany(group => group.Talents.Select(talent =>
        {
            int rank = Rank(talent.Id);
            int cost = talent.Repeatable ? FeralKinshipCompanionSystem.GetNextRepeatablePackTalentCost(rank) : talent.UnlockCost;
            bool parent = string.IsNullOrEmpty(talent.ParentId) || Rank(talent.ParentId) > 0;
            bool available = talent.Implemented && parent && points >= cost && (talent.Repeatable || rank == 0);
            string reason = !talent.Implemented ? CompanionLang.Get("journal-talent-filter-planned")
                : !parent ? CompanionLang.Get("notice-unlock-first", PackTalentCatalog.GetTalent(talent.ParentId)?.Name ?? talent.ParentId)
                : rank != 0 && !talent.Repeatable ? CompanionLang.Get("journal-max-rank")
                : points < cost ? CompanionLang.Get("ui-need-more-pack-points", cost - points) : "";
            return new JournalTalent(talent.Id, talent.Name, talent.Description, group.Id, group.Name,
                "pack/" + talent.Id, rank, talent.Repeatable ? 0 : 1, cost, available, talent.Implemented, reason,
                string.IsNullOrEmpty(talent.ParentId) ? Array.Empty<JournalTalentLink>() : new[] { new JournalTalentLink(talent.ParentId, 1) });
        })).ToArray();
    }

    internal static JournalTalent[] Personal(FoxPerkStatePacket state)
    {
        var tree = new TreeAttribute();
        foreach (var entry in state.Ranks) tree.SetInt(entry.Id, entry.Rank);
        string[] groups = { FoxPerkTreeId.Combat, FoxPerkTreeId.Survival, FoxPerkTreeId.Social };
        string[] labels = { "tutorial-combat-heading", "ui-survival-2", "ui-social-2" };
        return groups.SelectMany((group, i) => FoxPerkCatalog.ForTree(group, state.SpeciesId, state.SpeciesBonusKey)
            .OrderBy(definition => definition.Row).ThenBy(definition => definition.Column)
            .Select(definition =>
            {
                int rank = FoxPerkCatalog.GetRank(tree, definition);
                bool available = FoxPerkCatalog.CanBuy(tree, definition, state.AvailablePoints, out string reason);
                var links = new List<JournalTalentLink>();
                if (!string.IsNullOrEmpty(definition.RequiredNodeId))
                    links.Add(new JournalTalentLink(definition.RequiredNodeId, definition.RequiredNodeRank));
                links.AddRange(definition.RequiredAnyNodeIds.Select(id => new JournalTalentLink(id, 1)));
                return new JournalTalent(definition.Id, definition.Name,
                    string.Join(" ", new[] {definition.Description, definition.UsageRequirement}.Where(value => value.Length > 0)),
                    group, CompanionLang.Get(labels[i]), "companion/" + definition.Id, rank, definition.MaxRank,
                    FoxPerkCatalog.GetRankCost(definition, rank), available, definition.IsImplemented, reason, links.Distinct().ToArray());
            })).ToArray();
    }

    internal static List<(string Label, string Value)> Totals(JournalTalent[] personal, JournalTalent[] pack)
    {
        var personalRanks = personal.ToDictionary(n => n.Id, n => n.Rank, StringComparer.Ordinal);
        var packRanks = pack.ToDictionary(n => n.Id, n => n.Rank, StringComparer.Ordinal);
        int PersonalRank(string id) => personalRanks.GetValueOrDefault(id);
        int PackRank(string id) => packRanks.GetValueOrDefault(id);
        var totals = new List<(string, string)>();
        void Add(string key, double value, string suffix = "%")
        {
            if (value > 0) totals.Add((CompanionLang.Get("journal-stat-"+key), $"+{value:0.##}{suffix}"));
        }
        int health = 5 * PersonalRank("hardiness") + 2 * PersonalRank("even-more-health") + 10 * PersonalRank("iron-fox");
        int healthPct = PackRank("hardy-pack") * 10;
        if (health > 0 && healthPct > 0)
            totals.Add((CompanionLang.Get("journal-stat-health"), CompanionLang.Get("journal-health-combined", health, healthPct)));
        else if (health > 0) Add("health", health, "");
        else Add("health", healthPct);

        Add("damage", 10 * (PersonalRank("feral-damage") + PersonalRank("damage-training") + PersonalRank("predators-force") + PackRank("pack-strength"))
            + 20 * PersonalRank("predator"));
        Add("speed", 10 * (PersonalRank("more-speed") + PackRank("fleet-pack")) + 5 * PersonalRank("even-more-speed"));
        Add("attack-speed", 5 * PersonalRank("attack-speed") + 10 * PackRank("quick-fangs"));
        Add("regen", 20 * PackRank("shared-recovery"));
        Add("armor", .5 * (PersonalRank("armor") + PersonalRank("hardened-frame")), "");
        Add("resistance", Math.Min(75, 10 * (PersonalRank("natural-resistance") + PackRank("weathered-pack"))));
        Add("dodge", Math.Min(75, 15 * (PersonalRank("dodge") + PersonalRank("ghoststep"))));
        Add("expeditions", PackRank("many-trails"), "");
        Add("travel-reduction", 10 * PackRank("trailcraft"));
        Add("risk-reduction", 10 * (PackRank("pathfinder") + PackRank("expedition-hardiness")));
        Add("injury-reduction", 10 * PackRank("safe-passage"));
        Add("lost-reduction", 15 * PackRank("scent-trail"));
        Add("cargo-reduction", 25 * PackRank("cargo-care"));
        Add("range", 10 * PackRank("far-reaching-pack"));
        Add("follow-range", 20 * PersonalRank("alert-senses"));
        return totals;
    }
}
