#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

internal sealed partial class GuiElementFeralKinshipFoxSocialSurface
{
    private readonly CompanionJournalSearch dutySearch = new();
    private string dutyGroup = "enabled";
    private string openDutyHelp = "";
    private double dutyScroll;
    private double dutyContent;
    private static readonly JournalRect DutyView = new(218, 257, 784, 474);
    private static readonly JournalRect DutySearch = new(218, 177, 784, 39);
    internal static readonly JournalRect BackToPack = new(842, 49, 160, 31);
    private static readonly JournalRect NeedsButton = new(788, 166, 202, 37);
    private static readonly JournalRect RequestButton = new(31, 350, 196, 36);
    private static readonly JournalRect DutyButton = new(531, 350, 196, 36);
    private static readonly JournalRect CargoButton = new(788, 570, 202, 34);
    private static readonly JournalRect PortraitButton = new(30, 663, 188, 35);
    private static readonly JournalRect RenameButton = new(229, 663, 188, 35);
    private static readonly JournalRect SurveyButton = new(428, 663, 204, 35);
    private static readonly JournalRect MountButton = new(888, 758, 114, 40);
    private static readonly JournalRect FamilyRefreshButton = new(642, 159, 134, 36);
    private static readonly JournalRect FamilyBreedingButton = new(788, 159, 200, 36);
    private static readonly JournalRect FamilyTransferButton = new(32, 492, 216, 35);

    private static JournalRect DutyGroupBox(int i) => new(18, 155 + i * 45, 186, 37);
    private static readonly string[] DutyGroups = { "gathering", "camp-care", "livestock", "workshop", "storage", "follow", "enabled" };

    private sealed record DutyRow(string Id, string Group, string Label, string Help, bool Checked, bool ParentOn,
        int Action, string Value, string Range = "");

    public override bool Focusable => true;
    public override void OnFocusLost() { dutySearch.Blur(); base.OnFocusLost(); }

    public override void OnKeyDown(ICoreClientAPI capi, KeyEvent args)
    {
        if (activeTab != "duties" || !dutySearch.KeyDown(capi, args)) return;
        dutyScroll = 0;
        Redraw();
    }

    public override void OnKeyPress(ICoreClientAPI capi, KeyEvent args)
    {
        if (activeTab != "duties" || !dutySearch.KeyPress(args)) return;
        dutyScroll = 0;
        Redraw();
    }

    private void DrawJournalHeader(Context ctx, FoxSocialStatePacket current)
    {
        animalArt.DrawFace(ctx, current.SpeciesId, current.AppearanceCode, 18, 13, 60, targetEntityId, current.FoxId);
        string owner = string.IsNullOrWhiteSpace(current.OwnerDisplayName) ? "" : $" · {current.OwnerDisplayName}";
        CompanionJournalUi.Text(ctx, current.SpeciesDisplayName + owner, 92, 26, 664, 15, TextMuted);
        CompanionJournalUi.Text(ctx, string.IsNullOrWhiteSpace(current.Name) ? CompanionLang.Get("journal-unnamed") : current.Name,
            92, 53, 708, 25, TextWhite, true);
        string order = CompanionActivityMode.DisplayName(current.ActivityMode);
        string stage = current.IsJuvenile ? CompanionLang.Get("journal-juvenile")
            : current.PregnancyActive ? CompanionLang.Get("pregnancy-stage") : CompanionLang.Get("journal-level-progress", current.Level, current.CurrentLevelExperience, current.RequiredLevelExperience);
        CompanionJournalUi.Text(ctx, $"{order} · {stage}", 92, 76, 712, 15, TextGold);
        DrawJournalButton(ctx, BackToPack, "journal-back-pack");
    }

    private static void DrawJournalButton(Context ctx, JournalRect r, string key, bool enabled = true) =>
        DrawButton(ctx, CompanionLang.Get(key), r.X, r.Y, r.Width, r.Height, enabled);

    private void DrawJournalOverview(Context ctx, FoxSocialStatePacket current,
        bool hasRequest, float requestCooldown, float cancelCooldown)
    {
        var status = new JournalRect(18, 141, 984, 96);
        CompanionJournalUi.Panel(ctx, status);
        var wellbeing = current.Wellbeing;
        string[] keys = { "journal-health", "journal-wellbeing", "journal-food" };
        string[] values = { $"{current.CurrentHealth:0.#} / {current.MaxHealth:0.#}",
            wellbeing?.HasObservation == true ? $"{wellbeing.Value:0}%" : "—",
            string.IsNullOrWhiteSpace(current.FoodState) ? CompanionLang.Get("journal-unobserved") : current.FoodState };
        for (int i = 0; i < keys.Length; i++)
        {
            double x = 31 + i * 237;
            CompanionJournalUi.Text(ctx, CompanionLang.Get(keys[i]), x, 173, 219, 15, TextMuted);
            CompanionJournalUi.Text(ctx, values[i], x, 210, 218, 23, TextWhite, true);
        }
        DrawJournalButton(ctx, NeedsButton, "ui-mood-details", !string.IsNullOrWhiteSpace(current.FoxId));

        CompanionJournalUi.Panel(ctx, new JournalRect(18, 251, 486, 153), hasRequest);
        CompanionJournalUi.Text(ctx, CompanionLang.Get("ui-current-request"), 31, 282, 451, 20, TextGold, true);
        DrawWrapped(ctx, hasRequest ? current.ActiveRequest : CompanionLang.Get("ui-no-current-request"),
            31, 311, 450, 18, TextWhite, 2);
        DrawJournalButton(ctx, RequestButton, hasRequest ? "ui-cancel-request" : "ui-check-in",
            hasRequest ? cancelCooldown <= .01f : requestCooldown <= .01f);
        string progress = hasRequest ? FormatProgress(current, Math.Max(0, (api.World.ElapsedMilliseconds - stateReceivedAtMs) / 1000f))
            : requestCooldown > .01f ? FormatCooldown(requestCooldown) : "";
        CompanionJournalUi.Text(ctx, progress, 242, 373, 246, 13, TextMuted);

        CompanionJournalUi.Panel(ctx, new JournalRect(516, 251, 486, 153));
        CompanionJournalUi.Text(ctx, CompanionLang.Get(current.IsJuvenile ? "journal-family" : "journal-daily-duties"),
            531, 282, 448, 20, TextGold, true);
        string work = current.IsJuvenile
            ? CompanionLang.Get("child-banked-points", current.BankedTalentPoints)
            : CompanionLang.Get("journal-duty-count", JournalDutyRows(current).Count(row => row.Checked && row.Group != "follow"));
        DrawWrapped(ctx, work, 531, 311, 444, 18, TextWhite, 2);
        DrawJournalButton(ctx, DutyButton, current.IsJuvenile ? "journal-family" : "journal-choose-duties");

        CompanionJournalUi.Panel(ctx, new JournalRect(18, 417, 984, 123));
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-personality-care"), 31, 447, 938, 20, TextGold, true);
        DrawWrapped(ctx, $"{current.Personality} · {current.Mood}   {current.PersonalitySummary}",
            31, 476, 937, 18, TextWhite, 2);
        DrawWrapped(ctx, current.CurrentThought, 31, 516, 937, 17, TextMuted, 1);

        CompanionJournalUi.Panel(ctx, new JournalRect(18, 551, 984, 69));
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-held-item"), 31, 577, 726, 18, TextGold, true);
        CompanionJournalUi.Text(ctx, string.IsNullOrWhiteSpace(current.CarriedItem)
            ? CompanionLang.Get("ui-not-carrying-collection-cargo") : current.CarriedItem, 31, 604, 726, 15, TextWhite);
        if (!string.IsNullOrWhiteSpace(current.CarriedItem)) DrawJournalButton(ctx, CargoButton, "ui-retrieve-held-item");

        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-other-actions"), 31, 650, 948, 17, TextGold, true);
        DrawJournalButton(ctx, PortraitButton, "ui-portrait");
        DrawJournalButton(ctx, RenameButton, "ui-rename", !current.OwnedByAnotherPackMember);
        if (current.HasThreatSurvey) DrawJournalButton(ctx, SurveyButton, "ui-threat-survey");
    }

    private bool HandleJournalOverview(FoxSocialStatePacket current, double x, double y,
        bool hasRequest, float requestCooldown, float cancelCooldown)
    {
        if (NeedsButton.Contains(x, y))
        {
            if (!string.IsNullOrWhiteSpace(current.FoxId))
            {
                CloseMoodDetails();
                moodDetails = new GuiDialogFeralKinshipMoodDetails(api, system,
                    new FoxPackMemberPacket { FoxId = current.FoxId, Name = current.Name, Wellbeing = current.Wellbeing }, Redraw);
                moodDetails.TryOpen();
            }
            return true;
        }
        if (RequestButton.Contains(x, y))
        {
            if (hasRequest ? cancelCooldown <= .01f : requestCooldown <= .01f)
                system.SendFoxSocialAction(targetEntityId, hasRequest ? FoxSocialRequestAction.Cancel : FoxSocialRequestAction.Generate);
            else FoxGuiTheme.PlayUnavailable(api);
            return true;
        }
        if (DutyButton.Contains(x, y))
        {
            activeTab = current.IsJuvenile ? "social" : "duties";
            FoxGuiTheme.PlayNavigation(api);
            Redraw();
            return true;
        }
        if (CargoButton.Contains(x, y) && !string.IsNullOrWhiteSpace(current.CarriedItem))
            system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.RetrieveHeldItem);
        else if (RenameButton.Contains(x, y) && !current.OwnedByAnotherPackMember)
        {
            string name = api.World.GetEntityById(targetEntityId)?.WatchedAttributes
                .GetTreeAttribute("nametag")?.GetString("name") ?? string.Empty;
            system.TryOpenFoxRenameGui(targetEntityId, name);
        }
        else if (SurveyButton.Contains(x, y) && current.HasThreatSurvey)
            system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.ThreatSurvey);
        else if (PortraitButton.Contains(x, y))
        {
            portraitFiles = animalArt.ListCustomImages();
            portraitPage = 0;
            portraitMessage = string.Empty;
            portraitPickerOpen = true;
            Redraw();
        }
        else return false;
        return true;
    }

    private void DrawJournalFamily(Context ctx, FoxSocialStatePacket current)
    {
        CompanionJournalUi.Panel(ctx, new JournalRect(18, 141, 984, 285));
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-family"), 32, 181, 580, 24, TextGold, true);
        string gender = current.GenderId is "male" or "female" ? CompanionLang.Get("gender-" + current.GenderId) : CompanionLang.Get("child-parent-unknown");
        CompanionJournalUi.Text(ctx, $"{CompanionSpeciesPresentation.SocialLabel(current)} · {gender}", 32, 218, 938, 16, TextWhite);
        if (current.IsJuvenile || !string.IsNullOrWhiteSpace(current.MotherName) || !string.IsNullOrWhiteSpace(current.FatherName))
            DrawWrapped(ctx, CompanionLang.Get("child-parents", ParentLabel(current.MotherName), ParentLabel(current.FatherName)),
                32, 252, 936, 20, TextWhite, 2);

        if (current.IsJuvenile)
        {
            DrawWrapped(ctx, CompanionLang.Get("child-social-text"), 32, 304, 936, 20, TextMuted, 3);
            return;
        }
        if (!current.BreedingSupported)
        {
            DrawWrapped(ctx, CompanionLang.Get("breeding-unsupported"), 32, 304, 936, 20, TextMuted, 3);
        }
        else
        {
            DrawJournalButton(ctx, FamilyRefreshButton, "breeding-current-refresh");
            DrawJournalButton(ctx, FamilyBreedingButton, current.BreedingEnabled ? "breeding-disable-button" : "breeding-enable-button",
                !current.OwnedByAnotherPackMember);
            string family = current.PregnancyActive
                ? CompanionLang.Get("pregnancy-visible", current.PregnancyRemainingHours, (int)(current.ExpeditionStrengthFactor * 100f))
                : CompanionLang.Get(current.BreedingEnabled ? "breeding-opted-in" : "breeding-opted-out");
            if (!string.IsNullOrWhiteSpace(current.BreedingPartnerName))
                family = $"{family} {CompanionLang.Get("breeding-bonded", current.BreedingPartnerName)}";
            DrawWrapped(ctx, family, 32, 290, 936, 20, TextWhite, 2);
            DrawWrapped(ctx, current.BreedingEligibility, 32, 347, 936, 19, TextMuted, 2);
            DrawWrapped(ctx, current.BreedingFeedback, 32, 396, 936, 18, TextMuted, 1);
        }
        CompanionJournalUi.Panel(ctx, new JournalRect(18, 441, 984, 104));
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-ownership"), 32, 475, 936, 20, TextGold, true);
        DrawJournalButton(ctx, FamilyTransferButton, "journal-give-companion", !current.OwnedByAnotherPackMember);
    }

    private bool HandleJournalFamily(FoxSocialStatePacket current, double x, double y)
    {
        if (current.IsJuvenile) return false;
        if (current.BreedingSupported && FamilyRefreshButton.Contains(x, y))
            system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.RefreshBreedingStatus);
        else if (current.BreedingSupported && !current.OwnedByAnotherPackMember && FamilyBreedingButton.Contains(x, y))
            system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.ToggleBreeding);
        else if (!current.OwnedByAnotherPackMember && FamilyTransferButton.Contains(x, y))
            system.ShowCompanionGiftPicker(targetEntityId);
        else return false;
        return true;
    }

    internal static readonly (string Activity, string Label, string Icon)[] QuickOrders =
    {
        (CompanionActivityMode.Follow, "ui-follow", "follow"),
        (CompanionActivityMode.AtEase, "ui-at-ease", "at-ease"),
        (CompanionActivityMode.Rest, "ui-rest", "rest"),
        (CompanionActivityMode.ReturnHome, "ui-return-home", "go-home"),
        ("", "ui-backpack", "backpack")
    };

    internal static JournalRect QuickOrderBox(int i) => new(18 + 174 * i, 758, 165, 40);

    private void DrawJournalOrders(Context ctx, FoxSocialStatePacket current)
    {
        FoxGuiTheme.DrawSectionRule(ctx, 18, 745, 984);
        for (int i = 0; i < QuickOrders.Length; i++)
        {
            if (i == 4 && current.IsJuvenile) continue;
            var order = QuickOrders[i];
            CompanionJournalUi.Tab(ctx, journalArt, QuickOrderBox(i), "commands/" + order.Icon,
                CompanionLang.Get(order.Label), order.Activity == current.ActivityMode);
        }
        if (!current.IsJuvenile && system.ShowsJournalMount(targetEntityId))
            DrawJournalButton(ctx, MountButton, "journal-mount", system.HasJournalMountSaddle(targetEntityId));
    }

    private bool HandleJournalOrders(FoxSocialStatePacket current, double x, double y)
    {
        if (!current.IsJuvenile && MountButton.Contains(x, y) && system.ShowsJournalMount(targetEntityId))
        {
            system.RequestJournalMount(targetEntityId);
            return true;
        }
        for (int i = 0; i < QuickOrders.Length; i++)
        {
            if (!QuickOrderBox(i).Contains(x, y) || (i == 4 && current.IsJuvenile)) continue;
            if (i == 4) system.RequestOpenCompanionBackpack(targetEntityId);
            else SendChoice(FoxSocialRequestAction.SetActivity, QuickOrders[i].Activity);
            return true;
        }
        return false;
    }

    private static List<DutyRow> JournalDutyRows(FoxSocialStatePacket m)
    {
        var rows = new List<DutyRow>();
        const string gathering = "gathering", care = "camp-care", livestock = "livestock", workshop = "workshop", storage = "storage";
        string En(string key) => key.Length == 0 ? "" : CompanionLang.Get(key);
        void Duty(string group, string label, int action, bool enabled, string help = "", bool parent = true) =>
            rows.Add(new DutyRow(label, group, En(label), En(help), enabled, parent, action, enabled ? "off" : "on"));
        void Sub(string group, string label, string id, bool enabled, string help = "", bool parent = true, string observations = "") =>
            rows.Add(new DutyRow(id, group, En(label), string.Join(" ", new[] { En(help), observations }.Where(x => !string.IsNullOrWhiteSpace(x))),
                enabled, parent, FoxSocialRequestAction.SetDutySubtask, id + (enabled ? ":off" : ":on")));

        Duty(gathering,"ui-enable-ground-cleanup", FoxSocialRequestAction.SetGroundCleanup,m.GroundCleanupEnabled,"journal-ground-rules");
        Sub(gathering,"ui-dropped-items",CompanionDuty.GroundDroppedItems,m.GroundDroppedItemsEnabled,parent:m.GroundCleanupEnabled);
        Sub(gathering,"ui-cattails",CompanionDuty.GroundCattails,m.GroundCattailsEnabled,parent:m.GroundCleanupEnabled);
        Sub(gathering,"ui-flint",CompanionDuty.GroundFlint,m.GroundFlintEnabled,parent:m.GroundCleanupEnabled);
        Sub(gathering,"ui-sticks",CompanionDuty.GroundSticks,m.GroundSticksEnabled,parent:m.GroundCleanupEnabled);
        Sub(gathering,"ui-boulders",CompanionDuty.GroundBoulders,m.GroundBouldersEnabled,parent:m.GroundCleanupEnabled);
        Sub(gathering,"ui-rocks",CompanionDuty.GroundRocks,m.GroundRocksEnabled,parent:m.GroundCleanupEnabled);
        Duty(gathering,"ui-enable-finished-product-gathering",FoxSocialRequestAction.SetFinishedProducts,m.FinishedProductsEnabled,"journal-harvest-rules");
        Sub(gathering,"ui-crops",CompanionDuty.FinishedCrops,m.FinishedCropsEnabled,parent:m.FinishedProductsEnabled);
        Sub(gathering,"ui-berries",CompanionDuty.FinishedBerries,m.FinishedBerriesEnabled,parent:m.FinishedProductsEnabled);
        Sub(gathering,"ui-mushrooms",CompanionDuty.FinishedMushrooms,m.FinishedMushroomsEnabled,parent:m.FinishedProductsEnabled);
        Sub(gathering,"ui-reseed-harvested-crops-uses-a-harvested-seed",CompanionDuty.Reseeding,m.ReseedingEnabled,
            parent:m.FinishedProductsEnabled && m.FinishedCropsEnabled,observations:m.ReseedingThresholds+" "+m.ReseedingRequirement);
        Sub(gathering,"ui-fertilize-growing-crops-fetches-one-real-dose",CompanionDuty.Fertilizer,m.FertilizerEnabled,observations:m.FertilizerPolicy);
        Duty(care,"ui-flower-removal-2",FoxSocialRequestAction.SetFlowerRemoval,m.FlowerRemovalEnabled,"journal-flowers-rules");
        Duty(care,"ui-snow-shoveling-2",FoxSocialRequestAction.SetSnowShoveling,m.SnowShovelingEnabled,"journal-snow-rules");
        Duty(care,"ui-collect-snowballs",FoxSocialRequestAction.SetSnowballCollection,m.SnowballCollectionEnabled,parent:m.SnowShovelingEnabled);
        Duty(care,"ui-enable-mow-the-lawn",FoxSocialRequestAction.SetMowLawn,m.MowLawnEnabled,"journal-mow-rules");
        Duty(care,"ui-enable-charcoal-shoveling",FoxSocialRequestAction.SetCharcoalShoveling,m.CharcoalShovelingEnabled,"journal-charcoal-rules");
        Sub(livestock,"ui-refill-remembered-troughs",CompanionDuty.TroughRefill,m.TroughRefillEnabled,
            observations:CompanionTroughLayout.Intro+" "+m.TroughRefillRequirement+" "+CompanionTroughLayout.Note);
        Sub(livestock,"ui-collect-eggs",CompanionDuty.EggCollection,m.EggCollectionEnabled,"ui-egg-collection-help");
        Sub(workshop,"ui-assist-knapping",CompanionDuty.Knapping,m.KnappingEnabled,"ui-knapping-duty-help");
        Sub(workshop,"ui-assist-clay-forming",CompanionDuty.ClayForming,m.ClayFormingEnabled,"ui-clay-forming-duty-help");
        Sub(workshop,"ui-collect-resin",CompanionDuty.Resin,m.ResinEnabled,"ui-resin-duty-help");
        Sub(workshop,"ui-prep-pit-kilns",CompanionDuty.PitKilnPrep,m.PitKilnPrepEnabled,"ui-pit-kiln-duty-help");
        Duty(storage,"ui-enable-sort-storage",FoxSocialRequestAction.SetGeneralStorageSorting,m.GeneralStorageSortingEnabled,"journal-sort-rules");
        Sub(storage,"ui-scavenge-finds",CompanionDuty.Scavenging,m.ScavengingEnabled,"ui-scavenging-help");

        for (int i = 0; i < FollowJobs.Options.Length; i++)
        {
            var job = (FollowJob)i;
            string key = FollowJobs.Options[i].Key;
            bool enabled = FollowJobs.Enabled(m.FollowJobsMask, job);
            int blocks = (int)Math.Round(FollowJobs.Radius(m.FollowJobsMask | (1 << i), job, m.FollowJobsRangeRank), MidpointRounding.AwayFromZero);
            rows.Add(new DutyRow("follow-"+key, "follow", En("ui-follow-job-"+key), En("ui-follow-jobs-help"), enabled, true,
                FoxSocialRequestAction.SetFollowJob, key + (enabled ? ":off" : ":on"), CompanionLang.Get("ui-follow-job-range", blocks)));
        }
        return rows;
    }

    private List<DutyRow> VisibleJournalDuties(FoxSocialStatePacket current)
    {
        var rows = JournalDutyRows(current);
        string term = dutySearch.Text.Trim();
        return rows.Where(row => term.Length != 0 ? row.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Help.Contains(term, StringComparison.OrdinalIgnoreCase)
                : dutyGroup == "enabled" ? row.Checked : row.Group == dutyGroup).ToList();
    }

    private double DutyRowHeight(DutyRow row) => row.Id == openDutyHelp && row.Help.Length != 0 ? 182 : 72;

    private void DrawJournalDuties(Context ctx, FoxSocialStatePacket current)
    {
        for (int i = 0; i < DutyGroups.Length; i++)
        {
            JournalRect g = DutyGroupBox(i);
            CompanionJournalUi.Tab(ctx, journalArt, g, "", CompanionLang.Get("journal-duty-"+DutyGroups[i]), DutyGroups[i] == dutyGroup);
        }
        CompanionJournalUi.Text(ctx, CompanionLang.Get(dutySearch.Text.Length > 0 ? "journal-duty-results" : "journal-duty-"+dutyGroup),
            220, 164, 762, 22, TextGold, true);
        dutySearch.Draw(ctx, DutySearch, CompanionLang.Get("journal-duty-search"));
        CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-duty-help"), 220, 241, 779, 15, TextMuted);
        var rows = VisibleJournalDuties(current);
        dutyContent = rows.Sum(DutyRowHeight);
        dutyScroll = Math.Clamp(dutyScroll, 0, Math.Max(0, dutyContent - DutyView.Height));
        CompanionJournalUi.Panel(ctx, DutyView);
        if (rows.Count == 0)
            CompanionJournalUi.Text(ctx, CompanionLang.Get("journal-no-duties"), 237, 295, 738, 17, TextMuted);
        double y = DutyView.Y - dutyScroll;
        ctx.Save();
        DutyView.Clip(ctx);
        foreach (var row in rows)
        {
            double height = DutyRowHeight(row);
            if (y + height >= DutyView.Y && y <= DutyView.Y + DutyView.Height)
            {
                FoxGuiTheme.DrawPanel(ctx, 225, y + 3, 766, height - 7, row.Checked);
                DrawCheckbox(ctx, "", 236, y + 14, row.Checked, TextGold);
                CompanionJournalUi.Text(ctx, row.Label, 269, y + 29, 582, 17, TextWhite);
                string status = !row.Checked ? "journal-duty-off"
                    : !row.ParentOn ? "journal-duty-parent-off"
                    : row.Group == "follow" ? (current.ActivityMode == CompanionActivityMode.Follow ? "journal-duty-permitted" : "journal-duty-when-following")
                    : current.ActivityMode == CompanionActivityMode.AtEase ? "journal-duty-permitted" : "journal-duty-when-at-ease";
                string display = CompanionLang.Get(status) + (row.Range.Length == 0 ? "" : $" · {row.Range}");
                CompanionJournalUi.Text(ctx, display, 269, y + 55, 672, 14, TextMuted);
                if (row.Help.Length > 0)
                    DrawJournalButton(ctx, new JournalRect(872, y + 10, 101, 27), "journal-duty-rules");
                if (row.Id == openDutyHelp)
                    DrawWrapped(ctx, row.Help, 269, y + 84, 688, 18, TextWhite, 6);
            }
            y += height;
        }
        ctx.Restore();
        CompanionJournalUi.Scrollbar(ctx, DutyView, dutyContent, dutyScroll);
    }

    private void HandleJournalDuties(FoxSocialStatePacket current, double x, double y)
    {
        if (dutySearch.Click(DutySearch, x, y)) { dutyScroll = 0; Redraw(); return; }
        for (int i = 0; i < DutyGroups.Length; i++)
        {
            if (!DutyGroupBox(i).Contains(x, y)) continue;
            dutyGroup = DutyGroups[i];
            dutySearch.Restore("");
            dutyScroll = 0;
            openDutyHelp = "";
            FoxGuiTheme.PlayNavigation(api); Redraw(); return;
        }
        if (!DutyView.Contains(x, y)) return;
        double top = DutyView.Y - dutyScroll;
        foreach (var row in VisibleJournalDuties(current))
        {
            double height = DutyRowHeight(row);
            if (y >= top + 3 && y < top + Math.Min(height - 3, 68))
            {
                if (x >= 872 && x < 973 && y < top + 37 && row.Help.Length > 0)
                {
                    openDutyHelp = row.Id == openDutyHelp ? "" : row.Id;
                    Redraw();
                }
                else SendChoice(row.Action, row.Value);
                return;
            }
            top += height;
        }
        Redraw();
    }
}
