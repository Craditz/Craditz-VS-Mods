#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

internal sealed record CompanionRosterBookmark(long Source, string Search, string Filter, int Sort, string Selected, double Scroll);

internal sealed partial class GuiElementFeralKinshipFoxPackSurface
{
    private readonly CompanionJournalSearch rosterSearch = new();
    private int rosterSort;
    private string rosterPicker = "";
    private bool restoreRosterOnPacket;
    private double inspectorScroll;
    private double inspectorHeight;
    private static readonly JournalRect RosterSearchBox = new(18, ContentY + 8, 654, 40);
    private static readonly JournalRect RosterFilterBox = new(682, ContentY + 8, 232, 40);
    private static readonly JournalRect RosterSortBox = new(924, ContentY + 8, 238, 40);
    private static readonly JournalRect RosterList = new(18, 254, 438, 528);
    private static readonly JournalRect RosterInspector = new(468, 254, 694, 473);
    private const int JournalRosterRow = 76;

    public override bool Focusable => true;

    public override void OnFocusLost()
    {
        rosterSearch.Blur();
        talentJournal?.BlurSearch();
        base.OnFocusLost();
    }

    public override void OnKeyDown(ICoreClientAPI capi, KeyEvent args)
    {
        if (activeTab == PackTalentsTab && talentJournal?.KeyDown(capi, args) == true) { Redraw(); return; }
        if (activeTab != RosterTab || !rosterSearch.KeyDown(capi, args)) return;
        ResetRosterViewport();
    }

    public override void OnKeyPress(ICoreClientAPI capi, KeyEvent args)
    {
        if (activeTab == PackTalentsTab && talentJournal?.KeyPress(args) == true) { Redraw(); return; }
        if (activeTab != RosterTab || !rosterSearch.KeyPress(args)) return;
        ResetRosterViewport();
    }

    private void ResetRosterViewport()
    {
        rosterScrollOffset = 0;
        inspectorScroll = 0;
        ClampScrollOffsets();
        Redraw();
    }

    private void RestoreJournalRoster()
    {
        if (system.JournalRoster is not { } saved || saved.Source != sourceEntityId) return;
        rosterSearch.Restore(saved.Search);
        rosterFilter = saved.Filter;
        rosterSort = saved.Sort;
        selectedRosterFoxId = saved.Selected;
        rosterScrollOffset = saved.Scroll;
        restoreRosterOnPacket = true;
    }

    private void RememberJournalRoster() => system.JournalRoster = new(sourceEntityId,
        rosterSearch.Text, rosterFilter, rosterSort, selectedRosterFoxId, rosterScrollOffset);

    private static string RosterFilterLabel(string value) =>
        CompanionLang.Get("roster-filter-" + value.ToLowerInvariant().Replace(' ', '-'));

    private static string OwnerLabel(FoxPackMemberPacket member) => string.IsNullOrWhiteSpace(member.OwnerDisplayName)
        ? CompanionLang.Get(member.OwnedByAnotherPackMember ? "journal-packmate" : "journal-you") : member.OwnerDisplayName;

    private List<FoxPackMemberPacket> JournalRoster(FoxPackStatePacket snapshot)
    {
        string search = rosterSearch.Text.Trim();
        var list = (snapshot?.Members ?? new List<FoxPackMemberPacket>())
            .Where(m => rosterFilter switch
            {
                "Healthy" => IsRosterHealthy(m),
                "Injured" => IsRosterInjured(m),
                "Pregnant" => m.PregnancyActive,
                "Has backpack" => m.BackpackEquipped,
                "Needs points" => m.Points > 0,
                "Has requests" => HasJournalRequest(m),
                "At cart" => m.AtCart,
                _ => true
            })
            .Where(m => search.Length == 0 || m.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || m.SpeciesDisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || OwnerLabel(m).Contains(search, StringComparison.OrdinalIgnoreCase));
        var sorted = rosterSort switch
        {
            1 => list.OrderBy(m => m.SpeciesDisplayName, StringComparer.CurrentCultureIgnoreCase),
            2 => list.OrderBy(m => m.Wellbeing?.HasObservation == true ? m.Wellbeing.Value : float.MaxValue),
            _ => list.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
        };
        return sorted.ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.Number).ToList();
    }

    private static bool HasJournalRequest(FoxPackMemberPacket member) => !string.IsNullOrWhiteSpace(member.ActiveRequest)
        && !member.ActiveRequest.Equals("None", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] JournalSortKeys = { "journal-sort-name", "journal-sort-species", "journal-sort-wellbeing" };

    private void DrawJournalRoster(Context ctx, FoxPackStatePacket snapshot)
    {
        var all = snapshot.Members ?? new List<FoxPackMemberPacket>();
        var visible = VisibleRoster(snapshot);
        var selected = ResolveOverviewSelection(visible, ref selectedRosterFoxId);
        rosterSearch.Draw(ctx, RosterSearchBox, CompanionLang.Get("journal-roster-search"));
        DrawRosterToolbarChoice(ctx, RosterFilterBox, CompanionLang.Get("journal-show", RosterFilterLabel(rosterFilter)));
        DrawRosterToolbarChoice(ctx, RosterSortBox, CompanionLang.Get("journal-sort", CompanionLang.Get(JournalSortKeys[rosterSort])));

        CompanionJournalUi.Text(ctx, CompanionLang.Get("ui-of-shown", visible.Count, all.Count), 23, 229, 143, 15, TextMuted);
        DrawRosterChip(ctx, new JournalRect(171, 205, 78, 33), "All", RosterFilterLabel("All"), "");
        DrawRosterChip(ctx, new JournalRect(257, 205, 156, 33), "Injured",
            CompanionLang.Get("journal-injured-count", all.Count(IsRosterInjured)), "status/injured");
        DrawRosterChip(ctx, new JournalRect(421, 205, 174, 33), "Has requests",
            CompanionLang.Get("journal-request-count", all.Count(HasJournalRequest)), "status/requests");

        CompanionJournalUi.Panel(ctx, RosterList);
        CompanionJournalUi.Panel(ctx, new JournalRect(RosterInspector.X, RosterInspector.Y, RosterInspector.Width, RosterList.Height));
        DrawJournalRosterRows(ctx, visible);
        DrawJournalRosterInspector(ctx, selected);

        // Dropdowns sit on top of the scroll panes and own all clicks until closed.
        if (rosterPicker == "filter")
            DrawRosterPicker(ctx, RosterFilterBox, RosterFilters.Select(RosterFilterLabel).ToArray(), Array.IndexOf(RosterFilters, rosterFilter));
        else if (rosterPicker == "sort")
            DrawRosterPicker(ctx, RosterSortBox, JournalSortKeys.Select(key => CompanionLang.Get(key)).ToArray(), rosterSort);
    }

    private static void DrawRosterToolbarChoice(Context ctx, JournalRect rect, string label)
    {
        CompanionJournalUi.Panel(ctx, rect);
        CompanionJournalUi.Text(ctx, label, rect.X + 10, rect.Y + 25, rect.Width - 42, 15, TextWhite);
        CompanionJournalUi.Text(ctx, "▾", rect.X + rect.Width - 26, rect.Y + 25, 20, 17, TextGold);
    }

    private void DrawRosterChip(Context ctx, JournalRect rect, string filter, string label, string icon) =>
        CompanionJournalUi.Tab(ctx, journalArt, rect, icon, label, filter == rosterFilter);

    private static JournalRect RosterOption(JournalRect toolbar, int option) =>
        new(toolbar.X, toolbar.Y + toolbar.Height + 5 + option * 34, toolbar.Width, 34);

    private static void DrawRosterPicker(Context ctx, JournalRect toolbar, string[] options, int selected)
    {
        for (int i = 0; i < options.Length; i++)
        {
            JournalRect r = RosterOption(toolbar, i);
            DrawRect(ctx, r.X, r.Y, r.Width, r.Height, TextPanel);
            DrawChoiceButton(ctx, options[i], r.X, r.Y, r.Width, r.Height, true, i == selected);
        }
    }

    private void DrawJournalRosterRows(Context ctx, List<FoxPackMemberPacket> members)
    {
        if (members.Count == 0)
        {
            DrawWrapped(ctx, CompanionLang.Get("ui-no-active-companions-match-this-filter"),
                RosterList.X + 16, RosterList.Y + 40, RosterList.Width - 32, 22, TextMuted, 3, 16);
            return;
        }

        var labels = BuildMemberLabels(members);
        double offset = rosterScrollOffset;
        int first = (int)(offset / JournalRosterRow);
        int end = Math.Min(members.Count, first + (int)Math.Ceiling(RosterList.Height / JournalRosterRow) + 1);
        ctx.Save();
        RosterList.Clip(ctx);
        for (int i = first; i < end; i++)
        {
            var m = members[i];
            double y = RosterList.Y + i * JournalRosterRow - offset;
            bool selected = selectedRosterFoxId == m.FoxId;
            CompanionJournalUi.Panel(ctx, new JournalRect(RosterList.X + 5, y + 2, RosterList.Width - 14, 71), selected);
            animalArt.DrawFace(ctx, m.SpeciesId, m.AppearanceCode, RosterList.X + 13, y + 11, 53, m.EntityId, m.FoxId);
            double x = RosterList.X + 78;
            CompanionJournalUi.Text(ctx, labels.GetValueOrDefault(m.FoxId, CompanionDisplayName(m.Name)),
                x, y + 23, RosterList.Width - 112, 18, selected ? TextGold : TextWhite);
            CompanionJournalUi.Text(ctx, $"{m.SpeciesDisplayName} · {OwnerLabel(m)}", x, y + 44, RosterList.Width - 112, 14, TextMuted);
            CompanionJournalUi.Text(ctx, RosterConditionText(m), x, y + 64, RosterList.Width - 132, 14, TextMuted);
            if (IsRosterInjured(m)) journalArt.Draw(ctx, "status/injured", RosterList.X + RosterList.Width - 39, y + 42, 20);
            else if (HasJournalRequest(m)) journalArt.Draw(ctx, "status/requests", RosterList.X + RosterList.Width - 39, y + 42, 20);
        }
        ctx.Restore();
        CompanionJournalUi.Scrollbar(ctx, RosterList, members.Count * JournalRosterRow, offset);
    }

    private static JournalRect InspectorAction(int i) => new(RosterInspector.X + 14 + i * 221, 739, 213, 36);
    private JournalRect InspectorNeeds => new(RosterInspector.X + 26, RosterInspector.Y + 336 - inspectorScroll, 210, 36);
    private static bool CanRestoreFromRoster(FoxPackMemberPacket m) =>
        m.Status.Contains("dead", StringComparison.OrdinalIgnoreCase) || m.ManualRecordRestored && !m.EntityLoaded;

    private void DrawJournalRosterInspector(Context ctx, FoxPackMemberPacket m)
    {
        if (m == null)
        {
            DrawWrapped(ctx, CompanionLang.Get("ui-select-a-companion-to-inspect-their-status"),
                RosterInspector.X + 23, RosterInspector.Y + 45, 635, 23, TextMuted, 3, 16);
            return;
        }
        inspectorHeight = 510;
        ctx.Save();
        RosterInspector.Clip(ctx);
        double x = RosterInspector.X + 26, y = RosterInspector.Y - inspectorScroll;
        animalArt.DrawBody(ctx, m.SpeciesId, m.AppearanceCode, x, y + 24, 106, m.EntityId, m.FoxId);
        CompanionJournalUi.Text(ctx, CompanionDisplayName(m.Name), x + 128, y + 58, 510, 27, TextGold, true);
        CompanionJournalUi.Text(ctx, $"{m.SpeciesDisplayName} · {m.Mood}", x + 128, y + 86, 510, 16, TextWhite);
        CompanionJournalUi.Text(ctx, $"{OwnerLabel(m)} · {FriendlyStatus(m.Status)}", x + 128, y + 112, 510, 14, TextMuted);
        FoxGuiTheme.DrawSectionRule(ctx, x, y + 148, 640);
        var observed = m.Wellbeing?.HasObservation == true;
        string[] labelKeys = { "journal-health", "journal-wellbeing", "journal-food" };
        string[] values = { $"{m.CurrentHealth:0.#} / {m.MaxHealth:0.#}", observed ? $"{m.Wellbeing.Value:0}%" : "—",
            observed ? m.Wellbeing.Food : CompanionLang.Get("journal-unobserved") };
        for (int i = 0; i < values.Length; i++)
        {
            CompanionJournalUi.Text(ctx, CompanionLang.Get(labelKeys[i]), x + i * 207, y + 178, 191, 15, TextMuted);
            CompanionJournalUi.Text(ctx, values[i], x + i * 207, y + 210, 195, 20, TextWhite, true);
        }
        FoxGuiTheme.DrawSectionRule(ctx, x, y + 229, 640);
        CompanionJournalUi.Text(ctx, CompanionLang.Get("ui-needs-attention"), x, y + 261, 630, 20, TextGold, true);
        var issues = CompanionWellbeingPresentation.Problems(m.Wellbeing);
        string issue = !string.IsNullOrWhiteSpace(m.ReturnInfo) ? m.ReturnInfo :
            CanRestoreFromRoster(m) ? m.AnimalRestoreMessage :
            !observed ? CompanionLang.Get("ui-needs-have-not-been-checked-yet") :
            issues.Count == 0 ? CompanionLang.Get("ui-no-problems-in-the-current-checks") : string.Join(" · ", issues);
        DrawWrapped(ctx, issue, x, y + 290, 630, 17, TextWhite, 3, 14);
        JournalRect needs = InspectorNeeds;
        DrawButton(ctx, CompanionLang.Get("ui-mood-details"), needs.X, needs.Y, needs.Width, needs.Height, true);
        if (!m.EntityLoaded)
            CompanionJournalUi.Text(ctx, CompanionLang.Get("ui-saved-observations-companion-unloaded"),
                x, y + 400, 635, 14, TextMuted);
        if (HasJournalRequest(m))
            DrawWrapped(ctx, m.ActiveRequest, x, y + 436, 630, 18, TextWhite, 3, 15);
        ctx.Restore();
        CompanionJournalUi.Scrollbar(ctx, RosterInspector, inspectorHeight, inspectorScroll);

        var buttons = JournalRosterActions(m);
        for (int i = 0; i < buttons.Length; i++)
        {
            JournalRect r = InspectorAction(i);
            DrawButton(ctx, buttons[i].Label, r.X, r.Y, r.Width, r.Height, buttons[i].Enabled);
        }
    }

    private (string Label, bool Enabled, Action Run)[] JournalRosterActions(FoxPackMemberPacket member) =>
    [
        (CanRestoreFromRoster(member)
            ? CompanionLang.Get(member.AnimalRestoreConfirmationPending ? "ui-confirm-animal-restore" : "ui-restore-animal")
            : CompanionLang.Get("journal-open-companion"),
            CanRestoreFromRoster(member) ? member.AnimalRestorePossible : member.EntityLoaded && member.EntityId > 0,
            () =>
            {
                if (CanRestoreFromRoster(member))
                    system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.RestoreArchivedAnimal, member.FoxId);
                else
                {
                    RememberJournalRoster();
                    system.TryOpenFoxSocialGui(member.EntityId);
                }
            }),
        (CompanionLang.Get(CanArchiveMember(member) ? "ui-archive-companion" : member.AtCart ? "ui-already-at-cart" : "journal-call-camp"),
            CanArchiveMember(member) || member.EntityLoaded && !member.AtCart,
            () => system.SendFoxSocialAction(sourceEntityId, CanArchiveMember(member)
                ? FoxSocialRequestAction.ArchivePackFox : FoxSocialRequestAction.CallPackFoxToCart, member.FoxId)),
        (CompanionLang.Get("journal-locate"), member.HasLastKnownPosition,
            () => system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.LocatePackFox, member.FoxId))
    ];

    private void HandleJournalRoster(FoxPackStatePacket snapshot, double x, double y)
    {
        if (rosterPicker.Length > 0)
        {
            bool pickingSort = rosterPicker == "sort";
            int count = pickingSort ? JournalSortKeys.Length : RosterFilters.Length;
            for (int i = 0; i < count; i++)
            {
                if (!RosterOption(pickingSort ? RosterSortBox : RosterFilterBox, i).Contains(x, y)) continue;
                if (pickingSort) rosterSort = i;
                else rosterFilter = RosterFilters[i];
                break;
            }
            rosterPicker = "";
            ResetRosterViewport();
            return;
        }

        if (rosterSearch.Click(RosterSearchBox, x, y))
        {
            ResetRosterViewport();
            return;
        }

        if (RosterFilterBox.Contains(x, y) || RosterSortBox.Contains(x, y))
        {
            rosterPicker = RosterFilterBox.Contains(x, y) ? "filter" : "sort";
            Redraw();
            return;
        }

        string filter = new JournalRect(171, 205, 78, 33).Contains(x, y) ? "All"
            : new JournalRect(257, 205, 156, 33).Contains(x, y) ? "Injured"
            : new JournalRect(421, 205, 174, 33).Contains(x, y) ? "Has requests" : "";
        if (filter.Length > 0)
        {
            rosterFilter = filter;
            FoxGuiTheme.PlayChoice(api);
            ResetRosterViewport();
            return;
        }

        var visible = VisibleRoster(snapshot);
        if (RosterList.Contains(x, y))
        {
            double contentHeight = visible.Count * JournalRosterRow;
            if (x >= RosterList.X + RosterList.Width - 12 && contentHeight > RosterList.Height)
            {
                double thumbHeight = Math.Max(25, RosterList.Height * RosterList.Height / contentHeight);
                rosterScrollOffset = Math.Clamp((y - RosterList.Y - thumbHeight / 2) / (RosterList.Height - thumbHeight), 0, 1)
                    * (contentHeight - RosterList.Height);
                Redraw();
                return;
            }
            int i = (int)((y - RosterList.Y + rosterScrollOffset) / JournalRosterRow);
            if (i >= 0 && i < visible.Count)
            {
                selectedRosterFoxId = visible[i].FoxId;
                inspectorScroll = 0;
                FoxGuiTheme.PlayChoice(api);
                Redraw();
            }
            return;
        }

        var member = ResolveOverviewSelection(visible, ref selectedRosterFoxId);
        if (member == null) return;
        if (RosterInspector.Contains(x, y) && InspectorNeeds.Contains(x, y))
        {
            CloseMoodDetails();
            moodDetails = new GuiDialogFeralKinshipMoodDetails(api, system, member, Redraw);
            moodDetails.TryOpen();
            return;
        }

        var buttons = JournalRosterActions(member);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!InspectorAction(i).Contains(x, y)) continue;
            if (buttons[i].Enabled)
            {
                FoxGuiTheme.PlayAction(api);
                buttons[i].Run();
            }
            else FoxGuiTheme.PlayUnavailable(api);
            return;
        }
        Redraw();
    }

    private bool ScrollJournalRoster(double amount, double x, double y)
    {
        if (rosterPicker.Length > 0) return false;
        if (RosterList.Contains(x, y))
            rosterScrollOffset = Math.Clamp(rosterScrollOffset - amount * 54, 0, Math.Max(0, VisibleRoster(state).Count * JournalRosterRow - RosterList.Height));
        else if (RosterInspector.Contains(x, y))
            inspectorScroll = Math.Clamp(inspectorScroll - amount * 48, 0, Math.Max(0, inspectorHeight - RosterInspector.Height));
        else return false;
        return true;
    }

    private static readonly JournalRect CampRadiusNotices = new(36, 231, 326, 38);
    private static readonly JournalRect CampMerge = new(644, 231, 237, 38);
    private static readonly JournalRect CampLeave = new(892, 231, 244, 38);

    private void DrawJournalCampSettings(Context ctx, FoxPackStatePacket current)
    {
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-camp-settings"), 24, 180, 1020, 27, TextGold, true);
        CompanionJournalUi.Panel(ctx, new JournalRect(18, 199, 574, 164));
        CompanionJournalUi.Panel(ctx, new JournalRect(606, 199, 556, 164));
        DrawButton(ctx, CompanionLang.Get("ui-cart-radius-notices", current.CartRadiusNotificationsEnabled ? "On" : "Off"),
            CampRadiusNotices.X, CampRadiusNotices.Y, CampRadiusNotices.Width, CampRadiusNotices.Height, true);
        DrawWrapped(ctx, CompanionLang.Get("ui-pack-work-cart-enter-leave-only-you"), 36, 300, 520, 22, TextMuted, 2, 15);
        DrawButton(ctx, CompanionLang.Get("ui-merge-packs"), CampMerge.X, CampMerge.Y, CampMerge.Width, CampMerge.Height, true);
        if (system.ClientPackOwnerCount > 1)
            DrawButton(ctx, CompanionLang.Get("ui-leave-shared-pack"), CampLeave.X, CampLeave.Y, CampLeave.Width, CampLeave.Height, true);
        DrawWrapped(ctx, CompanionLang.Get("ui-shared-pack-owner-count", system.ClientPackOwnerCount),
            626, 302, 505, 21, TextMuted, 2, 15);
    }

    private void HandleJournalCampSettings(FoxPackStatePacket current, double x, double y)
    {
        if (CampRadiusNotices.Contains(x, y))
        {
            FoxGuiTheme.PlayChoice(api);
            system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.SetCartRadiusNotifications,
                (!current.CartRadiusNotificationsEnabled).ToString());
        }
        else if (CampMerge.Contains(x, y)) system.ShowMergePackPicker();
        else if (CampLeave.Contains(x, y) && system.ClientPackOwnerCount > 1) system.ShowLeavePackConfirmation();
    }
}
