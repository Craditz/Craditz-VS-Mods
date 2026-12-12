#nullable disable

using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

public sealed class GuiDialogFeralKinshipFoxSocial : GuiDialog
{
    private const double DialogWidth = 1020;
    private const double DialogHeight = 820;
    private const double Padding = 0;

    private readonly FeralKinshipCompanionSystem system;
    private readonly long targetEntityId;
    private GuiElementFeralKinshipFoxSocialSurface surface;
    private FoxSocialStatePacket state;

    private readonly string initialTab;
    internal long TargetEntityId => targetEntityId;

    public GuiDialogFeralKinshipFoxSocial(ICoreClientAPI capi, FeralKinshipCompanionSystem system, long targetEntityId, string initialTab = "overview")
        : base(capi)
    {
        this.system = system;
        this.targetEntityId = targetEntityId;
        this.initialTab = initialTab;
    }

    public override string ToggleKeyCombinationCode => null;
    public override bool PrefersUngrabbedMouse => true;

    public override bool ShouldReceiveMouseEvents() =>
        !system.CompanionNamingDialogOpen && base.ShouldReceiveMouseEvents();

    public override bool ShouldReceiveKeyboardEvents() =>
        !system.CompanionNamingDialogOpen && base.ShouldReceiveKeyboardEvents();

    public override void OnMouseDown(MouseEvent args)
    {
        // A server-opened replacement can outlive its old dialog's focus change.
        if (!args.Handled && !Focused && IsOpened() && surface?.Bounds.PointInside(args.X, args.Y) == true)
            capi.Gui.RequestFocus(this);
        base.OnMouseDown(args);
    }

    public override void OnKeyDown(KeyEvent args)
    {
        if (Focused && surface != null) surface.OnKeyDown(capi, args);
        if (!args.Handled) base.OnKeyDown(args);
    }

    public override void OnKeyPress(KeyEvent args)
    {
        if (Focused && surface != null) surface.OnKeyPress(capi, args);
        if (!args.Handled) base.OnKeyPress(args);
    }

    public override void OnMouseWheel(MouseWheelEventArgs args)
    {
        if (Focused && surface != null) surface.OnMouseWheel(capi, args);
        if (!args.IsHandled) base.OnMouseWheel(args);
    }


    public override void OnGuiOpened()
    {
        ComposeDialog();
        base.OnGuiOpened();
        capi.Gui.RequestFocus(this);
        surface?.ApplyState(state);
    }

    public override void OnGuiClosed()
    {
        surface?.NotifyDialogClosed();
        system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.CloseView);
        base.OnGuiClosed();
    }

    public void ApplyState(FoxSocialStatePacket packet)
    {
        if (packet == null || packet.TargetEntityId != targetEntityId)
        {
            return;
        }

        state = packet;
        surface?.ApplyState(packet);
    }

    private void ComposeDialog()
    {
        var frame = CompanionJournalUi.Fit(capi, DialogWidth, DialogHeight);
        ElementBounds contentBounds = ElementBounds.Fixed(0, 0, frame.Width, frame.Height)
            .WithFixedPadding(Padding);
        contentBounds.BothSizing = ElementSizing.Fixed;
        ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        GuiComposer composer = capi.Gui
            .CreateCompo("feralkinship-fox-social", dialogBounds)
            .AddCompanionDialogBG(contentBounds)
            .AddDialogTitleBar(CompanionLang.Get("ui-feral-kinship-companion"), () => TryClose())
            .BeginChildElements(contentBounds);

        surface = new GuiElementFeralKinshipFoxSocialSurface(
            capi,
            ElementBounds.Fixed(0, 0, frame.Width, frame.Height),
            system,
            targetEntityId,
            initialTab
        );
        composer.AddInteractiveElement(surface, "fox-social-surface");
        SingleComposer = composer.Compose();
    }
}

internal sealed partial class GuiElementFeralKinshipFoxSocialSurface : GuiElementFeralKinshipScaledSurface
{
    protected override double DesignWidth => 1020;
    protected override double DesignHeight => 820;
    private const double TabY = 88;
    private const double TabHeight = 36;
    private const double ButtonY = 762;
    private const double ButtonHeight = 34;
    private const double TextSize = 15;
    private static double[] TextWhite => FoxGuiTheme.Text;
    private static double[] TextMuted => FoxGuiTheme.Muted;
    private static double[] TextGold => FoxGuiTheme.Accent;
    private static double[] TextPanel => FoxGuiTheme.PanelColor;
    private static double[] TextButton => FoxGuiTheme.ButtonColor;
    private static double[] TextButtonDisabled => FoxGuiTheme.ButtonDisabledColor;
    private static double[] TextOverviewAccent => FoxGuiTheme.OverviewAccent;
    private static double[] TextCommandsAccent => FoxGuiTheme.CommandsAccent;
    private static double[] TextSocialAccent => FoxGuiTheme.SocialAccent;
    private static double[] TextTalentsAccent => FoxGuiTheme.TalentsAccent;

    private readonly FeralKinshipCompanionSystem system;
    private readonly long targetEntityId;
    private FoxSocialStatePacket state;
    private readonly CompanionAnimalArt animalArt;
    private readonly CompanionJournalArt journalArt;
    private long stateReceivedAtMs;
    private long lastLocalRedrawAtMs;
    private bool helpOpen;
    private bool helpHovered;
    private bool tabHovered;
    private string activeTab = "overview";
    private string hoveredTabId = string.Empty;
    private string hoveredCommandId = string.Empty;
    private bool tutorialOpen;
    private bool tutorialDismissalNotified;
    private double bonusesScroll;
    private double bonusesMaxScroll;
    private bool portraitPickerOpen;
    private string[] portraitFiles = Array.Empty<string>();
    private int portraitPage;
    private string portraitMessage = string.Empty;
    private GuiDialogFeralKinshipMoodDetails moodDetails;
    private int textureId;

    public GuiElementFeralKinshipFoxSocialSurface(
        ICoreClientAPI capi,
        ElementBounds bounds,
        FeralKinshipCompanionSystem system,
        long targetEntityId,
        string initialTab = "overview")
        : base(capi, bounds)
    {
        this.system = system;
        this.targetEntityId = targetEntityId;
        animalArt = new CompanionAnimalArt(capi);
        journalArt = new CompanionJournalArt(capi);
        activeTab = initialTab is "commands" or "duties" or "social" or "bonuses" ? initialTab : "overview";
        tutorialOpen = system.ShouldShowCompanionTutorial();
    }

    public void ApplyState(FoxSocialStatePacket packet)
    {
        state = packet;
        stateReceivedAtMs = api.World.ElapsedMilliseconds;
        Redraw();
    }

    public void NotifyDialogClosed()
    {
        CloseMoodDetails();
        if (tutorialOpen)
        {
            DismissTutorial();
        }
    }

    private void CloseMoodDetails()
    {
        moodDetails?.TryClose();
        moodDetails?.Dispose();
        moodDetails = null;
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
    {
        Bounds.CalcWorldBounds();
        Redraw();
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        double mouseX = CanvasMouseX(api.Input.MouseX);
        double mouseY = CanvasMouseY(api.Input.MouseY);
        bool hovered = FoxGuiTheme.IsHelpHovered(
            mouseX,
            mouseY,
            CanvasWidth);
        string tab = FindHoveredTab(mouseX, mouseY, state?.IsJuvenile == true);
        string command = FindHoveredCommand(mouseX, mouseY);
        bool needsRedraw = false;
        if (hovered != helpHovered)
        {
            helpHovered = hovered;
            needsRedraw = true;
        }
        if (!string.Equals(tab, hoveredTabId, StringComparison.Ordinal))
        {
            hoveredTabId = tab;
            tabHovered = !string.IsNullOrEmpty(tab);
            needsRedraw = true;
        }
        if (!string.Equals(command, hoveredCommandId, StringComparison.Ordinal))
        {
            hoveredCommandId = command;
            needsRedraw = true;
        }
        if (needsRedraw)
        {
            Redraw();
        }

        long now = api.World.ElapsedMilliseconds;
        if (state != null && now - lastLocalRedrawAtMs >= 500)
        {
            lastLocalRedrawAtMs = now;
            Redraw();
        }

        if (textureId > 0)
        {
            Render2DTexture(textureId, Bounds);
        }
    }

    public override void Dispose()
    {
        CloseMoodDetails();
        journalArt.Dispose();
        animalArt.Dispose();
        if (textureId > 0)
        {
            api.Render.GLDeleteTexture(textureId);
            textureId = 0;
        }
        base.Dispose();
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        args.Handled = true;
        if (args.Button != EnumMouseButton.Left)
        {
            return;
        }

        double x = CanvasMouseX(args.X);
        double y = CanvasMouseY(args.Y);
        if (HandleFontScaleClick(x, y))
        {
            Redraw();
            return;
        }

        HandleClick(x, y);
    }

    public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
    {
        if (portraitPickerOpen)
        {
            double pageDelta = args.deltaPrecise != 0f ? args.deltaPrecise : args.delta;
            int maxPage = Math.Max(0, (portraitFiles.Length - 1) / 8);
            portraitPage = Math.Clamp(portraitPage + (pageDelta < 0 ? 1 : -1), 0, maxPage);
            args.SetHandled();
            Redraw();
            return;
        }
        if (helpOpen || tutorialOpen) return;
        if (activeTab == "duties" && DutyView.Contains(CanvasMouseX(api.Input.MouseX), CanvasMouseY(api.Input.MouseY)))
        {
            double delta = args.deltaPrecise != 0f ? args.deltaPrecise : args.delta;
            dutyScroll = Math.Clamp(dutyScroll - delta * 49, 0, Math.Max(0, dutyContent - DutyView.Height));
            args.SetHandled();
            Redraw();
            return;
        }
        if (activeTab != "bonuses") return;
        double x = CanvasMouseX(api.Input.MouseX);
        double y = CanvasMouseY(api.Input.MouseY);
        if (x < 18 || x > CanvasWidth - 18 || y < 136 || y > 732) return;
        double amount = args.deltaPrecise != 0f ? args.deltaPrecise : args.delta;
        bonusesScroll = Math.Clamp(bonusesScroll - amount * 45, 0, bonusesMaxScroll);
        args.SetHandled();
        Redraw();
    }

    private void Redraw()
    {
        Bounds.CalcWorldBounds();
        int width = Math.Max(1, Bounds.OuterWidthInt);
        int height = Math.Max(1, Bounds.OuterHeightInt);
        ImageSurface image = new ImageSurface(Format.Argb32, width, height);
        Context ctx = new Context(image);
        try
        {
            ScaleCanvas(ctx);
            Draw(ctx, (int)CanvasWidth, (int)CanvasHeight);
            generateTexture(image, ref textureId);
        }
        finally
        {
            ctx.Dispose();
            image.Dispose();
        }
    }

    private void Draw(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawJournal(ctx, width, height, FoxGuiSurfaceKind.Companion);
        if (portraitPickerOpen)
        {
            DrawPortraitPicker(ctx, width);
            FoxGuiTheme.DrawWindowControls(ctx, api, width);
            return;
        }
        if (tutorialOpen)
        {
            DrawTutorialOverlay(ctx, width, height);
            FoxGuiTheme.DrawWindowControls(ctx, api, width);
            FoxGuiTheme.DrawHelpGlyph(ctx, width, helpHovered);
            return;
        }
        if (helpOpen)
        {
            DrawHelpOverlay(ctx, width, height);
            FoxGuiTheme.DrawWindowControls(ctx, api, width);
            FoxGuiTheme.DrawHelpGlyph(ctx, width, helpHovered);
            return;
        }

        FoxSocialStatePacket current = state;
        if (current == null)
        {
            FoxGuiTheme.DrawPanel(ctx, 18, 18, width - 36, 82, false);
            DrawText(ctx, CompanionLang.Get("ui-waiting-for-companion-data"), 32, 51, 20, TextWhite);
            DrawWrapped(ctx,
                CompanionLang.Get("ui-the-companion-may-be-outside-interaction-range-or-still-an"),
                32,
                77,
                width - 64,
                15,
                TextMuted,
                2);
            FoxGuiTheme.DrawWindowControls(ctx, api, width);
            FoxGuiTheme.DrawHelpGlyph(ctx, width, helpHovered);
            return;
        }

        float elapsed = Math.Max(0f, (api.World.ElapsedMilliseconds - stateReceivedAtMs) / 1000f);
        float requestCooldown = Math.Max(0f, current.RequestCooldownSeconds - elapsed);
        float cancelCooldown = Math.Max(0f, current.CancelCooldownSeconds - elapsed);
        bool active = !string.IsNullOrWhiteSpace(current.ActiveRequest)
            && !string.Equals(current.ActiveRequest, "None", StringComparison.OrdinalIgnoreCase);

        DrawJournalHeader(ctx, current);

        if (current.IsJuvenile && string.Equals(activeTab, "duties", StringComparison.Ordinal))
        {
            activeTab = "overview";
        }
        DrawTabs(ctx, width, current.IsJuvenile);
        double[] accent = GetTabAccent(activeTab);
        if (string.Equals(activeTab, "commands", StringComparison.Ordinal))
        {
            DrawCommands(ctx, width, current, accent);
        }
        else if (string.Equals(activeTab, "duties", StringComparison.Ordinal))
        {
            DrawJournalDuties(ctx, current);
        }
        else if (string.Equals(activeTab, "social", StringComparison.Ordinal))
        {
            DrawJournalFamily(ctx, current);
        }
        else if (activeTab == "bonuses")
        {
            DrawBonuses(ctx, width, current, accent);
        }
        else
        {
            DrawJournalOverview(ctx, current, active, requestCooldown, cancelCooldown);
        }

        DrawJournalOrders(ctx, current);

        FoxGuiTheme.DrawWindowControls(ctx, api, width);
        FoxGuiTheme.DrawHelpGlyph(ctx, width, helpHovered);
    }

    private void DrawPortraitPicker(Context ctx, int width)
    {
        DrawText(ctx, CompanionLang.Get("ui-choose-a-portrait"), 24, 39, 26, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-png-files-in-this-client-s-portrait-folder-choose-one-for"), 24, 67, 14, TextMuted);
        DrawWrapped(ctx, animalArt.PortraitFolder, 24, 91, width - 48, 17, TextGold, 2);
        string assigned = animalArt.AssignedImage(state?.FoxId) ?? "Built-in portrait";
        DrawText(ctx, CompanionLang.Get("ui-current", Trim(assigned, 80)), 24, 131, 14, TextGold);
        if (!string.IsNullOrEmpty(portraitMessage))
            DrawText(ctx, Trim(portraitMessage, 90), 24, 153, 13, TextMuted);

        if (portraitFiles.Length == 0)
        {
            FoxGuiTheme.DrawPanel(ctx, 24, 176, width - 48, 476, false);
            DrawWrapped(ctx, CompanionLang.Get("ui-no-png-files-found-copy-pngs-into-the-folder-above-then-pr"),
                46, 214, width - 92, 24, TextWhite, 3);
        }
        else
        {
            int first = portraitPage * 8;
            for (int slot = 0; slot < 8 && first + slot < portraitFiles.Length; slot++)
            {
                string name = portraitFiles[first + slot];
                double x = slot % 2 == 0 ? 24 : 516;
                double y = 176 + slot / 2 * 124;
                bool selected = string.Equals(assigned, name, StringComparison.OrdinalIgnoreCase);
                FoxGuiTheme.DrawPanel(ctx, x, y, 480, 116, selected);
                animalArt.DrawCustomPreview(ctx, name, x + 8, y + 8, 100);
                DrawWrapped(ctx, name, x + 122, y + 33, 342, 20,
                    selected ? TextGold : TextWhite, 2);
                DrawText(ctx, selected ? CompanionLang.Get("ui-selected") : CompanionLang.Get("ui-click-to-use"), x + 122, y + 95, 12,
                    selected ? TextGold : TextMuted);
            }
        }
        int maxPage = Math.Max(0, (portraitFiles.Length - 1) / 8);
        DrawText(ctx, CompanionLang.Get("ui-page-pngs", portraitPage + 1, maxPage + 1, portraitFiles.Length), 24, 696, 13, TextMuted);
        DrawButton(ctx, CompanionLang.Get("ui-built-in-art"), 24, 724, 196, 36, true);
        DrawButton(ctx, CompanionLang.Get("breeding-current-refresh"), 232, 724, 154, 36, true);
        DrawButton(ctx, CompanionLang.Get("ui-previous"), 398, 724, 154, 36, portraitPage > 0);
        DrawButton(ctx, CompanionLang.Get("ui-next"), 564, 724, 154, 36, portraitPage < maxPage);
        DrawButton(ctx, CompanionLang.Get("ui-back"), 730, 724, 274, 36, true);
    }

    private void HandlePortraitPickerClick(double x, double y)
    {
        if (y >= 724 && y <= 760)
        {
            if (x >= 24 && x <= 220)
            {
                portraitMessage = animalArt.ChooseImage(state?.FoxId, null) ? "Built-in art selected." : "Could not save the choice.";
            }
            else if (x >= 232 && x <= 386)
            {
                animalArt.RefreshCustomImages();
                portraitFiles = animalArt.ListCustomImages();
                portraitPage = Math.Clamp(portraitPage, 0, Math.Max(0, (portraitFiles.Length - 1) / 8));
                portraitMessage = "Folder refreshed.";
            }
            else if (x >= 398 && x <= 552) portraitPage = Math.Max(0, portraitPage - 1);
            else if (x >= 564 && x <= 718) portraitPage = Math.Min(Math.Max(0, (portraitFiles.Length - 1) / 8), portraitPage + 1);
            else if (x >= 730 && x <= 1004) portraitPickerOpen = false;
            else return;
            FoxGuiTheme.PlayNavigation(api);
            Redraw();
            return;
        }
        for (int slot = 0; slot < 8; slot++)
        {
            int index = portraitPage * 8 + slot;
            if (index >= portraitFiles.Length) break;
            double left = slot % 2 == 0 ? 24 : 516;
            double top = 176 + slot / 2 * 124;
            if (x < left || x > left + 480 || y < top || y > top + 116) continue;
            portraitMessage = animalArt.ChooseImage(state?.FoxId, portraitFiles[index])
                ? "Portrait selected for this companion." : "Could not load or save that PNG. Check the game log.";
            FoxGuiTheme.PlayChoice(api);
            Redraw();
            return;
        }
    }

    private void DrawTabs(Context ctx, int width, bool juvenile)
    {
        string[] ids = ProfileTabs(juvenile);
        for (int i = 0; i < ids.Length; i++)
        {
            string tab = ids[i];
            var rect = ProfileTab(i);
            string icon = tab switch { "commands" => "orders", "social" => "family", "talents" => "companion-talents", _ => tab };
            string label = CompanionLang.Get(tab switch { "commands" => "journal-orders", "social" => "journal-family",
                "talents" => "journal-talents", _ => "profile-tab-" + tab });
            CompanionJournalUi.Tab(ctx, journalArt, rect, "tabs/" + icon, label, activeTab == tab || tab == "talents" && activeTab == "bonuses",
                hoveredTabId == tab);
        }
    }

    private static JournalRect ProfileTab(int i) => new(18 + i * 157, TabY, 149, TabHeight);
    internal static string[] ProfileTabs(bool juvenile) => juvenile
        ? new[] { "overview", "commands", "talents", "social" }
        : new[] { "overview", "commands", "duties", "talents", "social" };

    private void DrawBonuses(Context ctx, int width, FoxSocialStatePacket current, double[] accent)
    {
        FoxGuiTheme.DrawPanel(ctx, 18, 136, width - 36, 596, false);
        double scale = FeralKinshipCompanionUiSettings.TextScale;
        double y = 152 + TextSize * scale - bonusesScroll;
        ctx.Save();
        ctx.Rectangle(30, 148, width - 60, 572);
        ctx.Clip();
        void Paragraph(string text, double[] color)
        {
            int lines = DrawWrapped(ctx, text, 32, y, width - 80, 21, color, int.MaxValue);
            y += lines * 21 * scale + 12;
        }
        var trait = CompanionSpeciesTraits.Get(FotsaSpeciesBonusCatalog.Resolve(current.SpeciesId, current.AppearanceCode));
        if (trait == null)
        {
            Paragraph("Innate expedition bonuses", accent);
            Paragraph("This species has no innate expedition bonus or species party synergy in this preview.", TextWhite);
        }
        else
        {
            int training = Math.Clamp(current.SpeciesTraining, 0, 2);
            Paragraph($"{current.SpeciesDisplayName} innate: {trait.Name}", accent);
            Paragraph("Free from the start. Applies to expeditions. " + (current.IsJuvenile || FotsaSpeciesBonusCatalog.IsJuvenile(current.AppearanceCode)
                ? "Available when this companion reaches adulthood."
                : "No talent purchase is needed to use the base bonus."), TextMuted);
            Paragraph($"Base: 15% | Training: 20% | Mastery: 25%. Current: {(int)Math.Round(CompanionSpeciesTraits.Affinity(training) * 100f)}% ({(training == 2 ? "Mastery" : training == 1 ? "Training" : "untrained")}).", TextGold);
            foreach (string effect in CompanionSpeciesTraits.InnateDetails(trait.Species, training))
                Paragraph(effect, TextWhite);
            if (trait.Species != "wolf")
                Paragraph("Shared effects: add the relevant animals' percentages, then divide by EVERY companion in the party. One untrained animal in a party of two contributes 7.5%; two contribute 15%.", TextMuted);
            Paragraph($"Party synergy: {trait.Synergy}", accent);
            if (current.SpeciesId == "tamables-fotsa")
                Paragraph($"Uses the {trait.Species} expedition bonus. For synergy, only this exact FOTSA species counts together; sex, pigment and domestication variants count as the same species.", TextMuted);
            Paragraph($"Requires this species to make up more than half the party. No synergy for a solo companion or a tie. {trait.SynergyDescription}", TextWhite);
            Paragraph("This is a separate party bonus. It needs no talent points and applies once per expedition on a matching route or encounter.", TextMuted);
        }
        ctx.Restore();
        bonusesMaxScroll = Math.Max(0, y + bonusesScroll - 720);
        bonusesScroll = Math.Min(bonusesScroll, bonusesMaxScroll);
        if (bonusesMaxScroll > 0)
            GuiElementCompanionMoodDetails.Text(ctx, "Scroll here to read all bonuses", 32, 749, 11, TextMuted, width - 64);
    }

    private void DrawCommands(Context ctx, int width, FoxSocialStatePacket current, double[] accent)
    {
        FoxGuiTheme.DrawPanel(ctx, 12, 124, width - 24, 154, false);
        DrawText(ctx, CompanionLang.Get("tutorial-activity-heading"), 30, 146, 16, accent);
        CompanionJournalUi.Text(ctx, CompanionActivityMode.DisplayName(current.ActivityMode),
            30, 181, 770, 23, TextWhite, true);

        bool following = Is(current.ActivityMode, CompanionActivityMode.Follow);
        string previewActivity = hoveredCommandId.StartsWith("activity:", StringComparison.Ordinal)
            ? hoveredCommandId.Substring("activity:".Length)
            : current.ActivityMode;
        bool showFollowControls = following
            && string.Equals(previewActivity, current.ActivityMode, StringComparison.Ordinal);
        DrawText(ctx, showFollowControls ? CompanionLang.Get("ui-follow-range") : CompanionLang.Get("ui-mode-details"), 18, 244, 15, showFollowControls ? TextWhite : TextMuted);
        if (showFollowControls)
        {
            DrawChoiceButton(ctx, CompanionLang.Get("ui-close"), 170, 222, 200, 32, Is(current.FollowDistance, CompanionFollowDistance.Close), accent);
            DrawChoiceButton(ctx, CompanionLang.Get("ui-normal"), 380, 222, 200, 32, Is(current.FollowDistance, CompanionFollowDistance.Normal), accent);
            DrawChoiceButton(ctx, CompanionLang.Get("ui-hang-back"), 590, 222, 218, 32, Is(current.FollowDistance, CompanionFollowDistance.Back), accent);
        }
        else
        {
            DrawWrapped(ctx, GetActivitySummary(previewActivity), 170, 244, 630, 14, TextMuted, 2);
        }

        if (current.IsJuvenile)
        {
            FoxGuiTheme.DrawPanel(ctx, 18, 290, width - 36, 220, false);
            DrawText(ctx, Lang.Get("feralkinshipcompanions:child-command-heading"), 30, 318, 16, accent);
            DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:child-command-text"), 30, 350, width - 60, 18, TextWhite, 5);
            DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:child-source-ai-note"), 30, 462, width - 60, 13, TextMuted, 2);
            return;
        }

        FoxGuiTheme.DrawPanel(ctx, 12, 290, width - 24, 220, false);
        DrawText(ctx, CompanionLang.Get("ui-combat-style"), 30, 314, 16, accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-passive"), 18, 328, 260, 32, Is(current.CombatStyle, CompanionCombatStyle.Passive), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-defensive"), 292, 328, 260, 32, Is(current.CombatStyle, CompanionCombatStyle.Defensive), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-protect"), 566, 328, 242, 32, Is(current.CombatStyle, CompanionCombatStyle.Protect), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-assist"), 18, 370, 260, 32, Is(current.CombatStyle, CompanionCombatStyle.Assist), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-aggressive"), 292, 370, 260, 32, Is(current.CombatStyle, CompanionCombatStyle.Aggressive), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-flee"), 566, 370, 242, 32, Is(current.CombatStyle, CompanionCombatStyle.Flee), accent);
        DrawWrapped(ctx, GetCombatStyleSummary(hoveredCommandId.StartsWith("combat:", StringComparison.Ordinal)
            ? hoveredCommandId.Substring("combat:".Length)
            : current.CombatStyle), 30, 422, 774, 12, TextMuted, 2);

        DrawText(ctx, CompanionLang.Get("ui-risk-tolerance-2"), 30, 454, 15, TextWhite);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-cautious"), 170, 462, 200, 32, Is(current.RiskTolerance, CompanionRiskTolerance.Cautious), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-steady"), 380, 462, 200, 32, Is(current.RiskTolerance, CompanionRiskTolerance.Steady), accent);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-fearless"), 590, 462, 218, 32, Is(current.RiskTolerance, CompanionRiskTolerance.Fearless), accent);
        DrawWrapped(ctx, GetRiskToleranceSummary(hoveredCommandId.StartsWith("risk:", StringComparison.Ordinal)
            ? hoveredCommandId.Substring("risk:".Length)
            : current.RiskTolerance), 30, 506, 774, 12, TextMuted, 2);

        FoxGuiTheme.DrawPanel(ctx, 18, 530, width - 36, 104, false);
        DrawText(ctx, CompanionLang.Get("ui-commands-change-behavior-immediately-and-remain-saved-with"), 30, 558, 14, TextWhite);
        DrawWrapped(ctx, CompanionLang.Get("ui-follow-range-affects-how-closely-this-companion-travels-co"), 30, 586, 774, 16, TextMuted, 3);
        FoxGuiTheme.DrawPanel(ctx, 822, 124, 180, 510, false);
        animalArt.DrawBody(ctx, current.SpeciesId, current.AppearanceCode, 834, 137, 156, targetEntityId, current.FoxId);
        DrawText(ctx, CompanionLang.Get("ui-current-orders"), 834, 326, 15, accent);
        DrawWrapped(ctx, CompanionActivityMode.DisplayName(current.ActivityMode),
            834, 354, 156, 17, TextWhite, 2);
        DrawText(ctx, CompanionLang.Get("tutorial-combat-heading"), 834, 410, 15, accent);
        DrawWrapped(ctx, CompanionCombatStyle.DisplayName(current.CombatStyle),
            834, 438, 156, 17, TextWhite, 2);
        DrawText(ctx, CompanionLang.Get("ui-risk-2"), 834, 494, 15, accent);
        DrawWrapped(ctx, CompanionRiskTolerance.DisplayName(current.RiskTolerance),
            834, 522, 156, 17, TextWhite, 2);
    }

    private static void DrawCheckbox(Context ctx, string label, double x, double y, bool checkedValue, double[] accent)
    {
        FoxGuiTheme.DrawChoiceSurface(ctx, x, y, 24, 24, checkedValue);
        if (checkedValue)
        {
            DrawRect(ctx, x + 5, y + 5, 14, 14, accent);
        }
        DrawText(ctx, label, x + 36, y + 18, 15, checkedValue ? TextWhite : TextMuted);
    }

    private static string ParentLabel(string name) => string.IsNullOrWhiteSpace(name)
        ? Lang.Get("feralkinshipcompanions:child-parent-unknown")
        : name.Trim();

    private void HandleClick(double x, double y)
    {
        if (portraitPickerOpen)
        {
            HandlePortraitPickerClick(x, y);
            return;
        }
        double helpX = FoxGuiTheme.HelpButtonX(CanvasWidth);
        if (x >= helpX && x <= helpX + 34 && y >= 8 && y <= 38)
        {
            FoxGuiTheme.PlayNavigation(api);
            if (tutorialOpen)
            {
                DismissTutorial();
                helpOpen = true;
            }
            else
            {
                helpOpen = !helpOpen;
            }
            Redraw();
            return;
        }

        if (tutorialOpen)
        {
            if (y >= CanvasHeight - 52 && y <= CanvasHeight - 22)
            {
                if (x >= CanvasWidth - 292 && x < CanvasWidth - 142)
                {
                    FoxGuiTheme.PlayNavigation(api);
                    DismissTutorial();
                    helpOpen = true;
                    Redraw();
                }
                else if (x >= CanvasWidth - 142 && x <= CanvasWidth - 22)
                {
                    FoxGuiTheme.PlayAction(api);
                    DismissTutorial();
                    Redraw();
                }
            }
            return;
        }

        if (helpOpen)
        {
            if (x >= CanvasWidth - 310
                && x <= CanvasWidth - 160
                && y >= CanvasHeight - 52
                && y <= CanvasHeight - 22)
            {
                FoxGuiTheme.PlayNavigation(api);
                helpOpen = false;
                tutorialOpen = true;
                tutorialDismissalNotified = true;
                Redraw();
            }
            else if (x >= CanvasWidth - 150
                && x <= CanvasWidth - 30
                && y >= CanvasHeight - 52
                && y <= CanvasHeight - 22)
            {
                FoxGuiTheme.PlayNavigation(api);
                helpOpen = false;
                Redraw();
            }
            return;
        }

        if (state == null) return;
        if (BackToPack.Contains(x, y))
        {
            system.ReturnToJournalPack(targetEntityId);
            return;
        }
        string clickedTab = FindHoveredTab(x, y, state.IsJuvenile);
        if (clickedTab.Length > 0)
        {
            dutySearch.Blur();
            FoxGuiTheme.PlayNavigation(api);
            if (clickedTab == "talents" && !state.IsJuvenile && !state.OwnedByAnotherPackMember
                && system.TryOpenFoxPerksGui(targetEntityId)) return;
            activeTab = clickedTab == "talents" ? "bonuses" : clickedTab;
            Redraw();
            return;
        }
        if (HandleJournalOrders(state, x, y)) return;
        if (!state.IsJuvenile && activeTab == "duties")
        {
            HandleJournalDuties(state, x, y);
            return;
        }
        if (activeTab == "social" && HandleJournalFamily(state, x, y)) return;
        if (activeTab == "overview")
        {
            float elapsed = Math.Max(0f, (api.World.ElapsedMilliseconds - stateReceivedAtMs) / 1000f);
            HandleJournalOverview(state, x, y, !string.Equals(state.ActiveRequest, "None", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(state.ActiveRequest),
                Math.Max(0f, state.RequestCooldownSeconds - elapsed), Math.Max(0f, state.CancelCooldownSeconds - elapsed));
            return;
        }

        if (string.Equals(activeTab, "commands", StringComparison.Ordinal)
            && Is(state.ActivityMode, CompanionActivityMode.Follow) && y >= 222 && y <= 254)
        {
            if (x >= 170 && x < 370) SendChoice(FoxSocialRequestAction.SetFollowDistance, CompanionFollowDistance.Close);
            else if (x >= 380 && x < 580) SendChoice(FoxSocialRequestAction.SetFollowDistance, CompanionFollowDistance.Normal);
            else if (x >= 590 && x < 808) SendChoice(FoxSocialRequestAction.SetFollowDistance, CompanionFollowDistance.Back);
            return;
        }

        if (!state.IsJuvenile && string.Equals(activeTab, "commands", StringComparison.Ordinal)
            && y >= 328 && y <= 360)
        {
            if (x >= 18 && x < 278) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Passive);
            else if (x >= 292 && x < 552) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Defensive);
            else if (x >= 566 && x < 808) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Protect);
            return;
        }
        if (!state.IsJuvenile && string.Equals(activeTab, "commands", StringComparison.Ordinal)
            && y >= 370 && y <= 402)
        {
            if (x >= 18 && x < 278) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Assist);
            else if (x >= 292 && x < 552) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Aggressive);
            else if (x >= 566 && x < 808) SendChoice(FoxSocialRequestAction.SetCombatStyle, CompanionCombatStyle.Flee);
            return;
        }

        if (!state.IsJuvenile && string.Equals(activeTab, "commands", StringComparison.Ordinal)
            && y >= 462 && y <= 494)
        {
            if (x >= 170 && x < 370) SendChoice(FoxSocialRequestAction.SetRiskTolerance, CompanionRiskTolerance.Cautious);
            else if (x >= 380 && x < 580) SendChoice(FoxSocialRequestAction.SetRiskTolerance, CompanionRiskTolerance.Steady);
            else if (x >= 590 && x < 808) SendChoice(FoxSocialRequestAction.SetRiskTolerance, CompanionRiskTolerance.Fearless);
            return;
        }

    }

    private void SendChoice(int action, string value)
    {
        FoxGuiTheme.PlayChoice(api);
        system.SendFoxSocialAction(targetEntityId, action, value);
    }

    private static string FindHoveredCommand(double x, double y)
    {
        if (y >= 328 && y <= 360)
        {
            if (x >= 18 && x < 278) return "combat:" + CompanionCombatStyle.Passive;
            if (x >= 292 && x < 552) return "combat:" + CompanionCombatStyle.Defensive;
            if (x >= 566 && x < 808) return "combat:" + CompanionCombatStyle.Protect;
        }
        else if (y >= 370 && y <= 402)
        {
            if (x >= 18 && x < 278) return "combat:" + CompanionCombatStyle.Assist;
            if (x >= 292 && x < 552) return "combat:" + CompanionCombatStyle.Aggressive;
            if (x >= 566 && x < 808) return "combat:" + CompanionCombatStyle.Flee;
        }
        else if (y >= 462 && y <= 494)
        {
            if (x >= 170 && x < 370) return "risk:" + CompanionRiskTolerance.Cautious;
            if (x >= 380 && x < 580) return "risk:" + CompanionRiskTolerance.Steady;
            if (x >= 590 && x < 808) return "risk:" + CompanionRiskTolerance.Fearless;
        }

        return string.Empty;
    }

    private string FindHoveredTab(double x, double y, bool juvenile)
    {
        string[] tabs = ProfileTabs(juvenile);
        for (int i = 0; i < tabs.Length; i++)
            if (ProfileTab(i).Contains(x, y)) return tabs[i];
        return "";
    }

    private static double[] GetTabAccent(string tab)
    {
        return tab switch
        {
            "commands" => TextCommandsAccent,
            "duties" => TextCommandsAccent,
            "social" => TextSocialAccent,
            "talents" => TextTalentsAccent,
            _ => TextOverviewAccent
        };
    }

    private void DrawHelpOverlay(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawOverlay(ctx, width, height, TextButtonDisabled);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-title"), 30, 45, 23, TextWhite);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-start-heading"), 30, 80, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-start-text"), 30, 103, width - 60, 17, TextWhite, 3);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-requests-heading"), 30, 160, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-requests-text"), 30, 183, width - 60, 17, TextMuted, 5);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-activity-heading"), 30, 275, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-activity-text"), 30, 298, width - 60, 17, TextMuted, 5);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-combat-heading"), 30, 390, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-combat-text"), 30, 413, width - 60, 17, TextMuted, 4);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-wounded-text"), 30, 482, width - 60, 17, TextMuted, 3);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-companion-pack-heading"), 30, 545, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-pack-text"), 30, 568, width - 60, 17, TextMuted, 4);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-companion-personality-text"), 30, 637, width - 60, 17, TextMuted, 2);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:tutorial-bram-notes"), width - 310, height - 52, 150, 30, true);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:help-close"), width - 150, height - 52, 120, 30, true);
    }

    private void DrawTutorialOverlay(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawOverlay(ctx, width, height, TextButtonDisabled);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-packkeeper-title"), 30, 45, 23, TextWhite);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-packkeeper-byline"), 30, 73, 15, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-packkeeper-intro"), 30, 105, width - 60, 17, TextWhite, 3);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-start-heading"), 30, 167, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-start-text"), 30, 190, width - 60, 17, TextMuted, 3);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-activity-heading"), 30, 255, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-activity-text"), 30, 278, width - 60, 17, TextMuted, 3);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-combat-heading"), 30, 343, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-combat-text"), 30, 366, width - 60, 17, TextMuted, 4);

        DrawText(ctx, Lang.Get("feralkinshipcompanions:tutorial-progress-heading"), 30, 431, 16, TextGold);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-progress-text"), 30, 454, width - 60, 17, TextMuted, 3);

        FoxGuiTheme.DrawPanel(ctx, 30, 530, width - 60, 88, true);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-packkeeper-last-word"), 44, 556, width - 88, 17, TextWhite, 3);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:tutorial-packkeeper-reminder"), 44, 598, width - 88, 17, TextGold, 2);

        DrawButton(ctx, Lang.Get("feralkinshipcompanions:tutorial-open-help"), width - 292, height - 52, 150, 30, true);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:tutorial-continue"), width - 142, height - 52, 120, 30, true);
    }

    private void DismissTutorial()
    {
        if (!tutorialOpen)
        {
            return;
        }

        tutorialOpen = false;
        if (!tutorialDismissalNotified)
        {
            tutorialDismissalNotified = true;
            system.MarkCompanionTutorialSeen();
            api.ShowChatMessage(Lang.Get("feralkinshipcompanions:tutorial-packkeeper-reminder"));
        }
    }

    private static string GetActivitySummary(string activityMode)
    {
        return activityMode switch
        {
            CompanionActivityMode.Follow => "Follow keeps this companion near you and uses the selected follow range.",
            CompanionActivityMode.AtEase => "At Ease allows wandering, socializing, play, and ordinary rest.",
            CompanionActivityMode.Rest => "Rest sends this companion to its assigned den without an immediate teleport.",
            CompanionActivityMode.ReturnHome => "Return Home knows the way home regardless of distance and safely teleports only as a fallback.",
            _ => "Choose Follow to set how closely this companion travels."
        };
    }

    private static string GetRiskToleranceSummary(string riskTolerance)
    {
        return riskTolerance switch
        {
            CompanionRiskTolerance.Cautious => "Retreats home below 40% health.",
            CompanionRiskTolerance.Steady => "Retreats home below 20% health.",
            CompanionRiskTolerance.Fearless => "Never retreats automatically.",
            _ => "Choose when this companion retreats."
        };
    }

    private static string GetCombatStyleSummary(string combatStyle)
    {
        return combatStyle switch
        {
            CompanionCombatStyle.Passive => "Passive: never fights, even when threatened.",
            CompanionCombatStyle.Defensive => "Defensive: fights only after this companion is attacked.",
            CompanionCombatStyle.Protect => "Protect: defends you and nearby owned companions.",
            CompanionCombatStyle.Assist => "Assist: joins fights you begin.",
            CompanionCombatStyle.Aggressive => "Aggressive: seeks known hostile creatures within its permitted combat range.",
            CompanionCombatStyle.Flee => "Flee: avoids nearby creatures that could attack it.",
            _ => "Choose when this companion should enter combat."
        };
    }

    private static string FormatCooldown(float seconds)
    {
        if (seconds <= 0.01f) return "Ready";
        int total = Math.Max(1, (int)Math.Ceiling(seconds));
        return $"{total / 60}:{total % 60:00}";
    }

    private static string FormatProgress(FoxSocialStatePacket current, float elapsed)
    {
        if (current.DurationSeconds <= 0f)
        {
            return "Progress: completes when the condition is met";
        }

        float progress = Math.Clamp(current.ProgressSeconds + elapsed, 0f, current.DurationSeconds);
        return $"Progress: {progress:0} / {current.DurationSeconds:0} seconds";
    }

    private static int DrawWrapped(Context ctx, string text, double x, double baseline, double maxWidth, double lineHeight, double[] color, int maxLines, bool appendEllipsis = true)
    {
        string[] words = (text ?? string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        System.Collections.Generic.List<string> lines = new();
        string line = string.Empty;
        foreach (string word in words)
        {
            string next = string.IsNullOrEmpty(line) ? word : line + " " + word;
            if (FeralKinshipCompanionUiSettings.GetTextWidth(next, TextSize) > maxWidth
                && !string.IsNullOrEmpty(line))
            {
                lines.Add(line);
                line = word;
            }
            else line = next;
        }
        if (!string.IsNullOrEmpty(line))
        {
            lines.Add(line);
        }
        for (int index = 0; index < Math.Min(maxLines, lines.Count); index++)
        {
            string rendered = lines[index];
            if (appendEllipsis && index == maxLines - 1 && lines.Count > maxLines)
            {
                rendered = FeralKinshipCompanionUiSettings.TrimTextToWidth(rendered + "…", maxWidth, TextSize);
            }
            DrawText(ctx, rendered, x, baseline + index * lineHeight * FeralKinshipCompanionUiSettings.TextScale, TextSize, color);
        }
        return Math.Min(maxLines, lines.Count);
    }

    private static void DrawButton(Context ctx, string label, double x, double y, double width, double height, bool enabled)
    {
        FoxGuiTheme.DrawButtonSurface(ctx, x, y, width, height, enabled);
        DrawText(ctx, label, x + 12, y + height / 2 + 6, 15, enabled ? TextWhite : TextMuted);
    }

    private static void DrawChoiceButton(Context ctx, string label, double x, double y, double width, double height, bool selected, double[] accent = null)
    {
        FoxGuiTheme.DrawChoiceSurface(ctx, x, y, width, height, selected);
        if (selected)
        {
            DrawRect(ctx, x, y, 4, height, accent ?? TextGold);
        }
        DrawText(ctx, label, x + 12, y + height / 2 + 6, 15, selected ? accent ?? TextGold : TextWhite);
    }

    private static bool Is(string value, string expected) => string.Equals(value, expected, StringComparison.Ordinal);

    private static void DrawRect(Context ctx, double x, double y, double width, double height, double[] color)
    {
        ctx.SetSourceRGBA(color[0], color[1], color[2], color[3]);
        ctx.Rectangle(x, y, width, height);
        ctx.Fill();
    }

    private static void DrawText(Context ctx, string text, double x, double baseline, double size, double[] color)
    {
        CairoFont font = CairoFont.WhiteSmallText().WithFontSize((float)FeralKinshipCompanionUiSettings.ScaleFont(size));
        font.Color = color;
        font.SetupContext(ctx);
        ctx.MoveTo(x, baseline);
        ctx.ShowText(text ?? string.Empty);
        font.Dispose();
    }

    private static string Trim(string value, int maxLength)
    {
        value ??= string.Empty;
        return value.Length <= maxLength ? value : value.Substring(0, Math.Max(0, maxLength - 1)) + "…";
    }
}
