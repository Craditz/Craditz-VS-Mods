#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;

namespace FeralKinshipCompanions;

internal sealed partial class GuiElementFeralKinshipFoxPackSurface
{
    private GuiDialogFeralKinshipMoodDetails moodDetails;
    public void CloseMoodDetails()
    {
        moodDetails?.TryClose();
        moodDetails?.Dispose();
        moodDetails = null;
    }
    private const double OverviewTop = ContentY + 72;
    private const double OverviewListX = 288;
    private const double OverviewListWidth = 548;
    private const double OverviewDetailX = 846;
    private const double OverviewDetailWidth = 316;
    private const double OverviewRowHeight = 91;
    private const double OverviewListHeight = 500;
    private static readonly string[] RosterFilters =
        { "All", "Healthy", "Injured", "Pregnant", "Has backpack", "Needs points", "Has requests", "At cart" };
    private static readonly string[] ArchiveFilters =
        { "All", "Dead", "Missing", "Invalid", "Restorable" };

    private List<FoxPackMemberPacket> VisibleRoster(FoxPackStatePacket current) => JournalRoster(current);

    private static bool HasRosterHealthStatus(FoxPackMemberPacket member) =>
        IsOrdinaryRosterStatus(member.Status)
        || string.Equals(member.Status, "Mortally wounded", StringComparison.OrdinalIgnoreCase)
        || string.Equals(member.Status, "Recovering", StringComparison.OrdinalIgnoreCase)
        || string.Equals(member.Status, "Not currently loaded", StringComparison.OrdinalIgnoreCase);

    private static bool IsRosterHealthy(FoxPackMemberPacket member) => HasRosterHealthStatus(member)
        && member.MaxHealth > 0 && member.CurrentHealth >= member.MaxHealth - 0.01f;

    private static bool IsRosterInjured(FoxPackMemberPacket member) => HasRosterHealthStatus(member)
        && member.MaxHealth > 0 && member.CurrentHealth < member.MaxHealth - 0.01f;

    private static bool CanArchiveMember(FoxPackMemberPacket member) =>
        !member.EntityLoaded && IsArchivableStatus(member.Status);

    private static string RosterConditionText(FoxPackMemberPacket member)
    {
        string condition = !IsOrdinaryRosterStatus(member.Status) ? FriendlyStatus(member.Status)
            : IsRosterInjured(member) ? "Injured" : FriendlyStatus(member.Status);
        return condition + (member.IsJuvenile ? " - child" : string.Empty);
    }

    private static FoxPackMemberPacket ResolveOverviewSelection(List<FoxPackMemberPacket> visible, ref string selectedId)
    {
        string previousId = selectedId;
        FoxPackMemberPacket selected = visible.FirstOrDefault(member => member.FoxId == previousId)
            ?? visible.FirstOrDefault();
        selectedId = selected?.FoxId ?? string.Empty;
        return selected;
    }

    private List<FoxPackMemberPacket> VisibleArchive(FoxPackStatePacket current) =>
        (current?.ArchivedMembers ?? new List<FoxPackMemberPacket>()).Where(member => archivedFilter switch
        {
            "Dead" => member.Status.Contains("dead", StringComparison.OrdinalIgnoreCase),
            "Missing" => member.Status.Contains("missing", StringComparison.OrdinalIgnoreCase)
                || member.Status.Contains("MIA", StringComparison.OrdinalIgnoreCase),
            "Invalid" => !member.EntityLoaded && !member.Status.Contains("dead", StringComparison.OrdinalIgnoreCase),
            "Restorable" => true,
            _ => true
        }).ToList();

    private void DrawRosterOverview(Context ctx, FoxPackStatePacket current, int width)
    {
        DrawJournalRoster(ctx, current);
    }

    private void DrawArchiveOverview(Context ctx, FoxPackStatePacket current, int width)
    {
        List<FoxPackMemberPacket> all = current.ArchivedMembers ?? new List<FoxPackMemberPacket>();
        List<FoxPackMemberPacket> visible = VisibleArchive(current);
        FoxPackMemberPacket selected = ResolveOverviewSelection(visible, ref selectedArchivedFoxId);
        DrawText(ctx, CompanionLang.Get("ui-archived-companions"), 26, ContentY + 22, 29, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-records-of-companions-no-longer-on-the-active-roster"), 26, ContentY + 49, 15, TextMuted);
        DrawRect(ctx, 18, OverviewTop, 260, 556, TextPanel);
        DrawRect(ctx, OverviewListX, OverviewTop, OverviewListWidth, 556, TextPanel);
        DrawRect(ctx, OverviewDetailX, OverviewTop, OverviewDetailWidth, 556, TextPanel);
        DrawText(ctx, CompanionLang.Get("ui-archive-summary"), 30, OverviewTop + 28, 20, TextGold);
        DrawText(ctx, CompanionLang.Get("ui-archived-records-2", all.Count), 30, OverviewTop + 64, 15, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-dead", all.Count(m => m.Status.Contains("dead", StringComparison.OrdinalIgnoreCase))), 30, OverviewTop + 88, 15, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-missing", all.Count(m => m.Status.Contains("missing", StringComparison.OrdinalIgnoreCase) || m.Status.Contains("MIA", StringComparison.OrdinalIgnoreCase))), 30, OverviewTop + 112, 15, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-records-restorable", all.Count), 30, OverviewTop + 136, 15, TextWhite);
        FoxGuiTheme.DrawSectionRule(ctx, 30, OverviewTop + 160, 236);
        DrawText(ctx, CompanionLang.Get("ui-filter-records"), 30, OverviewTop + 188, 18, TextGold);
        for (int i = 0; i < ArchiveFilters.Length; i++)
            DrawChoiceButton(ctx, CompanionLang.Get("roster-filter-" + ArchiveFilters[i].ToLowerInvariant()), 30, OverviewTop + 200 + i * 39, 236, 34,
                true, archivedFilter == ArchiveFilters[i]);
        DrawText(ctx, CompanionLang.Get("ui-archived-records"), OverviewListX + 14, OverviewTop + 28, 20, TextGold);
        DrawText(ctx, CompanionLang.Get("ui-shown", visible.Count), OverviewListX + 435, OverviewTop + 28, 13, TextMuted);
        FoxGuiTheme.DrawSectionRule(ctx, OverviewListX + 14, OverviewTop + 37, OverviewListWidth - 28);
        DrawOverviewRows(ctx, visible, selectedArchivedFoxId, archivedScrollOffset, true);
        DrawText(ctx, CompanionLang.Get("ui-companion-details"), OverviewDetailX + 14, OverviewTop + 28, 20, TextGold);
        FoxGuiTheme.DrawSectionRule(ctx, OverviewDetailX + 14, OverviewTop + 37, OverviewDetailWidth - 28);
        DrawMemberDetails(ctx, selected, true);
    }

    private void DrawOverviewRows(Context ctx, List<FoxPackMemberPacket> members, string selectedId,
        double offset, bool archived)
    {
        if (members.Count == 0)
        {
            DrawWrapped(ctx, archived ? CompanionLang.Get("ui-no-archived-records-match-this-filter") : CompanionLang.Get("ui-no-active-companions-match-this-filter"),
                OverviewListX + 22, OverviewTop + 79, OverviewListWidth - 44, 20, TextMuted, 3, 16);
            return;
        }
        Dictionary<string, string> labels = BuildMemberLabels(members);
        ctx.Save();
        ctx.Rectangle(OverviewListX + 8, OverviewTop + 46, OverviewListWidth - 16, OverviewListHeight);
        ctx.Clip();
        for (int i = 0; i < members.Count; i++)
        {
            FoxPackMemberPacket member = members[i];
            double y = OverviewTop + 50 + i * OverviewRowHeight - offset;
            if (y + OverviewRowHeight < OverviewTop + 46 || y > OverviewTop + 572) continue;
            DrawRect(ctx, OverviewListX + 8, y, OverviewListWidth - 16, OverviewRowHeight - 5,
                member.FoxId == selectedId ? TextSelectedPanel : TextPanel);
            animalArt.DrawFace(ctx, member.SpeciesId, member.AppearanceCode,
                OverviewListX + 14, y + 6, 72, member.EntityId, member.FoxId);
            DrawText(ctx, Trim(labels[member.FoxId], 27), OverviewListX + 96, y + 22, 17, TextWhite);
            DrawText(ctx, Trim(member.SpeciesDisplayName, 28), OverviewListX + 96, y + 42, 13, TextMuted);
            DrawText(ctx, archived ? FriendlyStatus(member.Status)
                    : CompanionLang.Get("ui-health", member.CurrentHealth, member.MaxHealth, Trim(member.Mood, 14)),
                OverviewListX + 96, y + 61, 13, archived ? TextGold : TextWhite);
            DrawText(ctx, archived ? CompanionLang.Get("ui-historical-record") : RosterConditionText(member),
                OverviewListX + 96, y + 78, 12, TextMuted);
        }
        ctx.Restore();
        DrawScrollbar(ctx, OverviewListX + OverviewListWidth - 13, OverviewTop + 47,
            members.Count * OverviewRowHeight, offset, OverviewListHeight);
    }

    private void DrawMemberDetails(Context ctx, FoxPackMemberPacket member, bool archived)
    {
        double x = OverviewDetailX + 15;
        if (member == null)
        {
            DrawWrapped(ctx, archived ? CompanionLang.Get("ui-select-a-record-to-inspect-its-history")
                : CompanionLang.Get("ui-select-a-companion-to-inspect-their-status"), x, OverviewTop + 80,
                OverviewDetailWidth - 30, 18, TextMuted, 3, 15);
            return;
        }
        animalArt.DrawFace(ctx, member.SpeciesId, member.AppearanceCode,
            x, OverviewTop + 52, 90, member.EntityId, member.FoxId);
        DrawText(ctx, Trim(CompanionDisplayName(member.Name), 17), x + 100, OverviewTop + 79, 20, TextWhite);
        DrawText(ctx, Trim(member.SpeciesDisplayName, 23), x + 100, OverviewTop + 101, 13, TextMuted);
        DrawText(ctx, Trim(FriendlyStatus(member.Status), 35), x, OverviewTop + 165, 15, TextGold);
        FoxGuiTheme.DrawSectionRule(ctx, x, OverviewTop + 178, OverviewDetailWidth - 30);
        if (!archived)
            DrawButton(ctx, CompanionLang.Get("ui-mood-details"), x, OverviewTop + 112,
                OverviewDetailWidth - 30, 30, true);
        if (!archived)
        {
            DrawText(ctx, CompanionLang.Get("ui-health-2", member.CurrentHealth, member.MaxHealth),
                x, OverviewTop + 207, 13, TextWhite);
            DrawText(ctx, CompanionLang.Get("ui-mood", member.Mood), x, OverviewTop + 230, 13, TextWhite);
            DrawText(ctx, CompanionLang.Get("ui-needs-attention"), x, OverviewTop + 270, 16, TextGold);
            var issues = CompanionWellbeingPresentation.Problems(member.Wellbeing);
            if(member.Status.Contains("dead",StringComparison.OrdinalIgnoreCase)||member.ManualRecordRestored&&!member.EntityLoaded)
                DrawWrapped(ctx,member.AnimalRestoreMessage,x,OverviewTop+300,OverviewDetailWidth-30,17,TextMuted,5,11);
            else if (member.Wellbeing?.HasObservation != true)
                DrawText(ctx, CompanionLang.Get("ui-needs-have-not-been-checked-yet"), x, OverviewTop + 300, 12, TextMuted);
            else
            {
                for (int i = 0; i < Math.Min(3, issues.Count); i++)
                    DrawText(ctx, Trim(issues[i], 40), x, OverviewTop + 300 + i * 23, 13, TextWhite);
                if (issues.Count == 0)
                    DrawText(ctx, CompanionLang.Get("ui-no-problems-in-the-current-checks"), x, OverviewTop + 300, 12, TextMuted);
                if (!member.EntityLoaded)
                    DrawText(ctx, CompanionLang.Get("ui-saved-observations-companion-unloaded"), x, OverviewTop + 375, 11, TextMuted);
                else
                    DrawText(ctx, CompanionLang.Get("ui-see-mood-details-for-all-needs"), x, OverviewTop + 375, 11, TextMuted);
            }
        }
        else
        {
        string[] lines = archived
            ? new[] {
                $"Status: {FriendlyStatus(member.Status)}",
                $"Last known: {(member.HasLastKnownPosition ? CompanionLocationText.Format(api, member.LastKnownX, member.LastKnownY, member.LastKnownZ) : "Unknown")}",
                "Record: Restore available (including Dead)",
                $"Lifetime points: {member.LifetimePoints}",
                $"Level: {member.Level}" }
            : new[] {
                $"Health: {member.CurrentHealth:0.#}/{member.MaxHealth:0.#}",
                $"Mood: {member.Mood}",
                $"Personality: {member.Personality}",
                $"Pregnant: {(member.PregnancyActive ? "Yes" : "No")}",
                $"Perk points: {member.Points}",
                $"Requests: {member.RequestsCompleted}/{member.RequestsGenerated}",
                $"Backpack: {(member.BackpackEquipped ? member.BackpackName : "None equipped")}",
                $"Lifetime points: {member.LifetimePoints}",
                $"Level: {member.Level} ({member.CurrentLevelExperience}/{member.RequiredLevelExperience} EXP)" };
        for (int i = 0; i < lines.Length; i++)
            DrawText(ctx, Trim(lines[i], 40), x, OverviewTop + 207 + i * 22, 13, TextWhite);
        }
        if(archived){
            DrawWrapped(ctx,member.AnimalRestoreMessage,x,OverviewTop+322,OverviewDetailWidth-30,17,TextMuted,4,11);
            DrawButton(ctx,member.AnimalRestoreConfirmationPending?CompanionLang.Get("ui-confirm-animal-restore"):CompanionLang.Get("ui-restore-animal"),x,OverviewTop+401,OverviewDetailWidth-30,38,member.AnimalRestorePossible);
        }
        if (!archived)
            DrawButton(ctx, CanArchiveMember(member) ? CompanionLang.Get("ui-archive-companion") : member.AtCart ? CompanionLang.Get("ui-already-at-cart") : CompanionLang.Get("ui-call-to-cart"), x,
                OverviewTop + 401, OverviewDetailWidth - 30, 38,
                CanArchiveMember(member) || member.EntityLoaded && !member.AtCart);
        DrawButton(ctx, archived ? CompanionLang.Get("ui-restore-record") : member.Status.Contains("dead",StringComparison.OrdinalIgnoreCase)||member.ManualRecordRestored&&!member.EntityLoaded ? member.AnimalRestoreConfirmationPending?CompanionLang.Get("ui-confirm-animal-restore"):CompanionLang.Get("ui-restore-animal") : CompanionLang.Get("ui-open-full-profile"), x,
            OverviewTop + 446, OverviewDetailWidth - 30, 38,
            archived || (member.Status.Contains("dead",StringComparison.OrdinalIgnoreCase)||member.ManualRecordRestored&&!member.EntityLoaded ? member.AnimalRestorePossible : member.EntityLoaded && member.EntityId > 0));
        DrawButton(ctx, archived ? CompanionLang.Get("ui-locate-record") : CompanionLang.Get("ui-locate-companion"), x,
            OverviewTop + 491, OverviewDetailWidth - 30, 34, member.HasLastKnownPosition);
    }

    private void HandleRosterOverviewClick(FoxPackStatePacket current, double x, double y)
    {
        HandleJournalRoster(current, x, y);
    }

    private void HandleArchiveOverviewClick(FoxPackStatePacket current, double x, double y)
    {
        if (x >= 30 && x <= 266 && y >= OverviewTop + 200 && y < OverviewTop + 200 + ArchiveFilters.Length * 39)
        {
            int index = (int)((y - OverviewTop - 200) / 39);
            archivedFilter = ArchiveFilters[Math.Clamp(index, 0, ArchiveFilters.Length - 1)];
            archivedScrollOffset = 0;
            ResolveOverviewSelection(VisibleArchive(current), ref selectedArchivedFoxId);
            FoxGuiTheme.PlayChoice(api); Redraw(); return;
        }
        List<FoxPackMemberPacket> visible = VisibleArchive(current);
        if (x >= OverviewListX + 8 && x <= OverviewListX + OverviewListWidth - 8
            && y >= OverviewTop + 50 && y < OverviewTop + 50 + OverviewListHeight)
        {
            int index = (int)((y - OverviewTop - 50 + archivedScrollOffset) / OverviewRowHeight);
            if (index >= 0 && index < visible.Count)
            {
                selectedArchivedFoxId = visible[index].FoxId;
                FoxGuiTheme.PlayChoice(api); Redraw();
            }
            return;
        }
        FoxPackMemberPacket member = ResolveOverviewSelection(visible, ref selectedArchivedFoxId);
        if (member == null || x < OverviewDetailX + 15 || x > OverviewDetailX + OverviewDetailWidth - 15) return;
        if(y>=OverviewTop+401 && y<=OverviewTop+439 && member.AnimalRestorePossible){
            FoxGuiTheme.PlayAction(api);system.SendFoxSocialAction(sourceEntityId,FoxSocialRequestAction.RestoreArchivedAnimal,member.FoxId);
        }
        else if (y >= OverviewTop + 446 && y <= OverviewTop + 484)
        {
            FoxGuiTheme.PlayAction(api);
            system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.UnarchivePackFox, member.FoxId);
        }
        else if (y >= OverviewTop + 491 && y <= OverviewTop + 525 && member.HasLastKnownPosition)
        {
            FoxGuiTheme.PlayAction(api);
            system.SendFoxSocialAction(sourceEntityId, FoxSocialRequestAction.LocatePackFox, member.FoxId);
        }
    }
}
