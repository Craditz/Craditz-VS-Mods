#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;

namespace FeralKinshipCompanions;

internal readonly record struct JournalTalentLink(string Id, int Rank);
internal sealed record JournalTalent(string Id, string Name, string Description, string GroupId, string GroupName,
    string Icon, int Rank, int MaxRank, int Cost, bool Available, bool Implemented, string Reason, JournalTalentLink[] Links);

internal sealed class CompanionTalentJournal(ICoreClientAPI api, CompanionJournalArt art)
{
    private readonly CompanionJournalSearch search = new();
    private readonly List<(JournalRect Rect, Action Run)> actions = new();
    private static readonly string[] Filters = { "all", "available", "learned", "locked", "planned" };
    private string selectedGroup = "";
    private string selectedId = "";
    private int filter;
    private bool picker;
    private bool activeEffects;
    private double scroll;
    private double maxScroll;
    private JournalRect viewport;
    private JournalRect searchBox;
    private static double[] Ink => FoxGuiTheme.Text;
    private static double[] Muted => FoxGuiTheme.Muted;
    private static double[] Accent => FoxGuiTheme.Accent;

    internal bool KeyDown(ICoreClientAPI capi, KeyEvent args)
    {
        if (!search.KeyDown(capi, args)) return false;
        scroll = 0;
        return true;
    }

    internal bool KeyPress(KeyEvent args)
    {
        if (!search.KeyPress(args)) return false;
        scroll = 0;
        return true;
    }

    internal void BlurSearch() => search.Blur();

    internal bool Scroll(double x, double y, double amount)
    {
        if (!viewport.Contains(x, y) || picker) return false;
        scroll = Math.Clamp(scroll - amount * 57, 0, maxScroll);
        return true;
    }

    internal bool Click(double x, double y)
    {
        if (!activeEffects && !picker && search.Click(searchBox, x, y))
        {
            scroll = 0;
            return true;
        }
        if (picker)
        {
            // Options were painted last and always take priority over nodes.
            picker = false;
            for (int i = actions.Count - Filters.Length; i < actions.Count; i++)
                if (i >= 0 && actions[i].Rect.Contains(x, y)) { actions[i].Run(); break; }
            return true;
        }
        for (int i = actions.Count - 1; i >= 0; i--)
        {
            if (!actions[i].Rect.Contains(x, y)) continue;
            actions[i].Run();
            return true;
        }
        return false;
    }

    private void Button(Context ctx, JournalRect box, string label, Action run, bool selected = false, bool enabled = true)
    {
        if (selected) FoxGuiTheme.DrawTabSurface(ctx, box.X, box.Y, box.Width, box.Height, true, false);
        else FoxGuiTheme.DrawButtonSurface(ctx, box.X, box.Y, box.Width, box.Height, enabled);
        CompanionJournalUi.Text(ctx, label, box.X + 10, box.Y + box.Height / 2 + 5, box.Width - 20,
            15, enabled ? selected ? Accent : Ink : Muted);
        actions.Add((box, enabled ? run : () => FoxGuiTheme.PlayUnavailable(api)));
    }

    private void Switch(bool effects)
    {
        activeEffects = effects;
        search.Blur();
        scroll = 0;
        FoxGuiTheme.PlayNavigation(api);
    }

    internal void Draw(Context ctx, JournalRect area, string title, int points, JournalTalent[] nodes,
        JournalTalent[] pack, bool companion, Action<string> purchase, Action? reset, string innateEffects = "")
    {
        actions.Clear();
        var groups = nodes.Select(n => (n.GroupId, n.GroupName)).Distinct().ToArray();
        if (groups.Length > 0 && groups.All(g => g.GroupId != selectedGroup)) selectedGroup = groups[0].GroupId;
        CompanionJournalUi.Text(ctx, title, area.X + 8, area.Y + 25, area.Width - 215, 25, Accent, true);
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-points-available", points), area.X + 8,
            area.Y + 48, area.Width - 218, 15, Muted);
        if (reset != null)
            Button(ctx, new JournalRect(area.X + area.Width - 188, area.Y + 9, 175, 37),
                CompanionLang.Get("journal-reset-talents"), () => { FoxGuiTheme.PlayAction(api); reset(); });

        Button(ctx, new JournalRect(area.X + 8, area.Y + 60, 164, 34), CompanionLang.Get("journal-talent-tree"), () => Switch(false), !activeEffects);
        Button(ctx, new JournalRect(area.X + 180, area.Y + 60, 169, 34), CompanionLang.Get("journal-active-effects"), () => Switch(true), activeEffects);
        FoxGuiTheme.DrawSectionRule(ctx, area.X + 8, area.Y + 103, area.Width - 16);
        if (activeEffects)
        {
            DrawEffects(ctx, new JournalRect(area.X, area.Y + 114, area.Width, area.Height - 114),
                companion ? nodes : Array.Empty<JournalTalent>(), pack, innateEffects);
            return;
        }

        double groupWidth = Math.Min(182, (area.Width - 16 - Math.Max(0, groups.Length - 1) * 5) / Math.Max(1, groups.Length));
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            Button(ctx, new JournalRect(area.X + 8 + i * (groupWidth + 5), area.Y + 111, groupWidth, 33), group.GroupName, () =>
            {
                selectedGroup = group.GroupId;
                search.Restore("");
                filter = 0;
                selectedId = "";
                scroll = 0;
                FoxGuiTheme.PlayNavigation(api);
            }, group.GroupId == selectedGroup);
        }

        searchBox = new JournalRect(area.X + 8, area.Y + 151, area.Width - 241, 36);
        search.Draw(ctx, searchBox, CompanionLang.Get("journal-talent-search"));
        var filterBox = new JournalRect(area.X + area.Width - 222, area.Y + 151, 214, 36);
        Button(ctx, filterBox, CompanionLang.Get("journal-talent-filter-" + Filters[filter]) + " ▾", () => picker = true);
        viewport = new JournalRect(area.X, area.Y + 201, area.Width - 304, area.Height - 201);
        var detail = new JournalRect(viewport.X + viewport.Width + 11, viewport.Y, 293, viewport.Height);
        string term = search.Text.Trim();
        bool filterAcrossGroups = term.Length > 0 || filter != 0;
        var visible = nodes.Where(n => filterAcrossGroups || n.GroupId == selectedGroup)
            .Where(n => term.Length == 0 || n.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || n.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Where(n => filter switch
            {
                1 => n.Available, 2 => n.Rank > 0, 3 => n.Implemented && !n.Available && n.Rank == 0,
                4 => !n.Implemented, _ => true
            }).ToArray();
        var positions = Layout(visible, viewport.Width, !filterAcrossGroups, out double height);
        maxScroll = Math.Max(0, height - viewport.Height);
        scroll = Math.Clamp(scroll, 0, maxScroll);
        var selected = visible.FirstOrDefault(n => n.Id == selectedId);
        CompanionJournalUi.Panel(ctx, viewport);
        CompanionJournalUi.Panel(ctx, detail);
        if (visible.Length == 0)
            CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-no-talents"), viewport.X + 20,
                viewport.Y + 38, viewport.Width - 40, 17, Muted);
        ctx.Save();
        viewport.Clip(ctx);
        var byId = visible.ToDictionary(node => node.Id, StringComparer.Ordinal);
        foreach (var node in visible)
        {
            var target = positions[node.Id];
            foreach (var edge in node.Links)
            {
                if (!positions.TryGetValue(edge.Id, out var source)) continue;
                DrawEdge(ctx, source, target, byId[edge.Id].Rank >= edge.Rank);
            }
        }
        foreach (var node in visible)
        {
            var cell = positions[node.Id];
            var box = cell with { X = cell.X + viewport.X, Y = cell.Y + viewport.Y - scroll };
            if (box.Y + box.Height < viewport.Y || box.Y >= viewport.Y + viewport.Height) continue;
            bool isSelected = node.Id == selectedId;
            CompanionJournalUi.Panel(ctx, box, isSelected || node.Rank > 0);
            string[] iconParts = node.Icon.Split('/');
            if (!art.Draw(ctx, node.Icon, box.X + (box.Width - 28) / 2, box.Y + 5, 28))
                art.Draw(ctx, "tabs/" + (iconParts[0] == "pack" ? "pack-talents" : "companion-talents"),
                    box.X + (box.Width - 28) / 2, box.Y + 5, 28);
            Wrap(ctx, node.Name, box.X + 8, box.Y + 47, box.Width - 16, 14, isSelected ? Accent : Ink, 2);
            string label = node.Rank > 0 ? CompanionLang.Get("journal-rank", node.Rank)
                : CompanionLang.Get(!node.Implemented ? "journal-talent-filter-planned" : node.Available
                    ? "journal-talent-filter-available" : "journal-talent-filter-locked");
            CompanionJournalUi.Text(ctx, label, box.X + 8, box.Y + 78, box.Width - 16, 13, node.Available || node.Rank > 0 ? Accent : Muted);
            var clickable = new JournalRect(box.X, Math.Max(box.Y, viewport.Y), box.Width,
                Math.Max(0, Math.Min(box.Y + box.Height, viewport.Y + viewport.Height) - Math.Max(box.Y, viewport.Y)));
            actions.Add((clickable, () => { selectedId = node.Id; FoxGuiTheme.PlayChoice(api); }));
        }
        ctx.Restore();
        CompanionJournalUi.Scrollbar(ctx, viewport, height, scroll);
        DrawInspector(ctx, detail, selected, nodes, purchase);

        if (picker)
            for (int i = 0; i < Filters.Length; i++)
            {
                int next = i;
                JournalRect r = new(filterBox.X, filterBox.Y + 39 + i * 31, filterBox.Width, 31);
                DrawFill(ctx, r, FoxGuiTheme.PanelColor);
                Button(ctx, r, CompanionLang.Get("journal-talent-filter-"+Filters[i]), () => { filter = next; scroll = 0; }, filter == i);
            }
    }

    private static Dictionary<string, JournalRect> Layout(JournalTalent[] nodes, double width, bool tree, out double height)
    {
        var levels = new Dictionary<string, int>(StringComparer.Ordinal);
        var byId = nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        int Level(JournalTalent node)
        {
            if (!tree) return 0;
            if (levels.TryGetValue(node.Id, out int existing)) return existing;
            if (!visiting.Add(node.Id)) return 0;
            int result = 0;
            foreach (var link in node.Links)
                if (byId.TryGetValue(link.Id, out var parent))
                    result = Math.Max(result, Level(parent) + 1);
            visiting.Remove(node.Id);
            return levels[node.Id] = result;
        }

        var positions = new Dictionary<string, JournalRect>(StringComparer.Ordinal);
        int across = Math.Max(1, (int)((width - 16) / 125));
        double cardWidth = (width - 24 - 8 * (across - 1)) / across;
        double y = 13;
        foreach (var row in nodes.GroupBy(Level).OrderBy(group => group.Key))
        {
            int i = 0;
            foreach (var node in row)
            {
                positions[node.Id] = new JournalRect(10 + i % across * (cardWidth + 8), y + i / across * 103, cardWidth, 88);
                i++;
            }
            y += Math.Ceiling(i / (double)across) * 103 + (tree ? 18 : 0);
        }
        height = y + 6;
        return positions;
    }

    private void DrawEdge(Context ctx, JournalRect from, JournalRect to, bool met)
    {
        double x0 = viewport.X + from.X + from.Width / 2;
        double x1 = viewport.X + to.X + to.Width / 2;
        double y0 = viewport.Y + from.Y + from.Height - scroll;
        double y1 = viewport.Y + to.Y - scroll;
        if (y1 <= y0) return;
        double elbow = Math.Min(y0 + 15, (y0 + y1) / 2);
        var color = met ? Accent : Muted;
        ctx.Save();
        ctx.SetSourceRGBA(color[0], color[1], color[2], met ? .95 : .50);
        ctx.LineWidth = met ? 2.5 : 1.5;
        ctx.MoveTo(x0, y0);
        ctx.LineTo(x0, elbow);
        ctx.LineTo(x1, elbow);
        ctx.LineTo(x1, y1 - 5);
        ctx.Stroke();
        ctx.MoveTo(x1 - 4, y1 - 7);
        ctx.LineTo(x1, y1);
        ctx.LineTo(x1 + 4, y1 - 7);
        ctx.Stroke();
        ctx.Restore();
    }

    private void DrawInspector(Context ctx, JournalRect panel, JournalTalent? selected, JournalTalent[] nodes, Action<string> purchase)
    {
        if (selected == null)
        {
            Wrap(ctx, CompanionLang.Get("journal-select-talent"), panel.X + 14, panel.Y + 31, panel.Width - 28, 18, Muted, 5);
            return;
        }
        double x = panel.X + 14;
        double y = panel.Y + 29;
        y = Wrap(ctx, selected.Name, x, y, panel.Width - 28, 22, Accent, 2);
        y = Wrap(ctx, selected.GroupName, x, y + 3, panel.Width - 28, 15, Muted, 1);
        if (selected.Rank > 0) y = Wrap(ctx, CompanionLang.Get("journal-rank", selected.Rank), x, y, panel.Width - 28, 15, Ink, 1);
        y = Wrap(ctx, selected.Description, x, y + 10, panel.Width - 28, 17, Ink, 7);
        if (selected.Reason.Length != 0)
            y = Wrap(ctx, selected.Reason, x, y + 6, panel.Width - 28, 15, Muted, 3);
        var unlocks = nodes.Where(n => n.Links.Any(link => link.Id == selected.Id)).Select(n => n.Name).ToArray();
        if (unlocks.Length > 0 && y < panel.Y + panel.Height - 90)
            Wrap(ctx, CompanionLang.Get("journal-unlocks", string.Join(", ", unlocks)), x, y + 4, panel.Width - 28, 15, Muted, 3);
        string label = selected.Available ? CompanionLang.Get("journal-learn-points", selected.Cost)
            : CompanionLang.Get(!selected.Implemented ? "journal-talent-filter-planned"
                : selected.Rank >= selected.MaxRank && selected.MaxRank > 0 ? "journal-max-rank" : "journal-talent-filter-locked");
        Button(ctx, new JournalRect(x, panel.Y + panel.Height - 45, panel.Width - 28, 34), label, () => purchase(selected.Id),
            enabled: selected.Available);
    }

    private void DrawEffects(Context ctx, JournalRect area, JournalTalent[] personal, JournalTalent[] pack, string innate)
    {
        viewport = area;
        var totals = JournalTalentPresentation.Totals(personal, pack);
        double y = area.Y + 22 - scroll;
        double x = area.X + 15;
        double width = area.Width - 42;
        CompanionJournalUi.Panel(ctx, area);
        ctx.Save();
        area.Clip(ctx);
        y = Wrap(ctx, CompanionLang.Get("journal-stacked-totals"), x, y + 3, width, 20, Accent, 1) + 5;
        foreach (var entry in totals)
            y = Wrap(ctx, $"{entry.Label} · {entry.Value}", x, y, width, 17, Ink, 2);
        if (totals.Count == 0)
            y = Wrap(ctx, CompanionLang.Get(personal.Concat(pack).Any(n => n.Rank > 0)
                ? "journal-no-combined-totals" : "journal-no-stacked-effects"), x, y, width, 17, Muted, 2);
        foreach (var section in new[] { (Name:"journal-personal-effects", Nodes:personal), (Name:"journal-pack-effects", Nodes:pack) })
        {
            var learned = section.Nodes.Where(n => n.Rank > 0).ToArray();
            if (learned.Length == 0) continue;
            y = Wrap(ctx, CompanionLang.Get(section.Name), x, y + 12, width, 19, Accent, 1);
            foreach (var group in learned.GroupBy(n => n.GroupName))
            {
                y = Wrap(ctx, group.Key, x, y + 4, width, 16, Muted, 1);
                foreach (var node in group)
                {
                    if (y > area.Y + 10 && y < area.Y + area.Height + 28)
                        art.Draw(ctx, node.Icon, x, y - 12, 25);
                    y = Wrap(ctx, $"{node.Name} · {CompanionLang.Get("journal-rank", node.Rank)}", x + 35, y, width - 35, 17, Ink, 2);
                    y = Wrap(ctx, node.Description, x + 35, y, width - 35, 16, Muted, 8) + 7;
                }
            }
        }
        if (innate.Length > 0)
        {
            y = Wrap(ctx, CompanionLang.Get("journal-innate-effects"), x, y + 10, width, 19, Accent, 1);
            y = Wrap(ctx, innate, x, y, width, 16, Muted, 15);
        }
        ctx.Restore();
        double height = y + scroll - area.Y + 15;
        maxScroll = Math.Max(0, height - area.Height);
        scroll = Math.Clamp(scroll, 0, maxScroll);
        CompanionJournalUi.Scrollbar(ctx, area, height, scroll);
    }

    private static void DrawFill(Context ctx, JournalRect r, double[] color)
    {
        ctx.SetSourceRGBA(color[0], color[1], color[2], color[3]);
        ctx.Rectangle(r.X, r.Y, r.Width, r.Height);
        ctx.Fill();
    }

    private static double Wrap(Context ctx, string text, double x, double y, double width,
        double size, double[] color, int maxLines)
    {
        if (text.Length == 0) return y;
        string remaining = text;
        ctx.Save();
        ctx.SelectFontFace("sans-serif", FontSlant.Normal, FontWeight.Normal);
        ctx.SetFontSize(size * FeralKinshipCompanionUiSettings.TextScale);
        double step = Math.Ceiling(size * FeralKinshipCompanionUiSettings.TextScale * 1.22);
        for (int i = 0; i < maxLines && remaining.Length > 0; i++)
        {
            int end = remaining.IndexOf('\n');
            if (end < 0) end = remaining.Length;
            if (ctx.TextExtents(remaining[..end]).XAdvance > width)
            {
                while (end > 1 && ctx.TextExtents(remaining[..end]).XAdvance > width) end--;
                int space = remaining.LastIndexOf(' ', Math.Min(end, remaining.Length - 1));
                if (space > 0) end = space;
            }
            string line = remaining[..end];
            remaining = remaining[end..].TrimStart();
            if (i == maxLines - 1 && remaining.Length > 0) line += " …";
            CompanionJournalUi.Text(ctx, line, x, y, width, size, color);
            y += step;
        }
        ctx.Restore();
        return y;
    }
}
