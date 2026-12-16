#nullable disable

using System;
using System.Collections.Generic;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

public sealed class GuiDialogFeralKinshipFoxPerks : GuiDialog
{
    private const double DialogWidth = 1020;
    private const double DialogHeight = 820;
    private const double Padding = 0;

    private readonly FeralKinshipCompanionSystem system;
    private readonly long targetEntityId;
    private GuiElementFeralKinshipFoxPerksSurface surface;
    private FoxPerkStatePacket state;

    public GuiDialogFeralKinshipFoxPerks(ICoreClientAPI capi, FeralKinshipCompanionSystem system, long targetEntityId)
        : base(capi)
    {
        this.system = system;
        this.targetEntityId = targetEntityId;
    }

    public override string ToggleKeyCombinationCode => null;
    public override bool PrefersUngrabbedMouse => true;
    internal long TargetEntityId => targetEntityId;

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
        surface?.NotifyGuideClosed();
        system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.ClosePerks);
        base.OnGuiClosed();
    }

    public void ApplyState(FoxPerkStatePacket packet)
    {
        if (packet == null || packet.TargetEntityId != targetEntityId)
        {
            return;
        }

        state = packet;
        surface?.ApplyState(packet);
    }

    internal void ApplyActivity(FoxSocialStatePacket packet)
    {
        if (state == null || packet.TargetEntityId != targetEntityId) return;
        state.ActivityMode = packet.ActivityMode;
        state.CombatStyle = packet.CombatStyle;
        state.Message = packet.Message;
        surface?.ApplyState(state);
    }

    private void ComposeDialog()
    {
        var frame = CompanionJournalUi.Fit(capi, DialogWidth, DialogHeight);
        ElementBounds contentBounds = ElementBounds.Fixed(0, 0, frame.Width, frame.Height)
            .WithFixedPadding(Padding);
        contentBounds.BothSizing = ElementSizing.Fixed;
        ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        GuiComposer composer = capi.Gui
            .CreateCompo("feralkinship-fox-perks", dialogBounds)
            .AddCompanionDialogBG(contentBounds)
            .AddDialogTitleBar(CompanionLang.Get("ui-feral-kinship-companion-talents"), () => TryClose())
            .BeginChildElements(contentBounds);

        surface = new GuiElementFeralKinshipFoxPerksSurface(
            capi,
            ElementBounds.Fixed(0, 0, frame.Width, frame.Height),
            system,
            targetEntityId
        );
        composer.AddInteractiveElement(surface, "fox-perks-surface");
        SingleComposer = composer.Compose();
    }
}

internal sealed class GuiElementFeralKinshipFoxPerksSurface : GuiElementFeralKinshipScaledSurface
{
    protected override double DesignWidth => 1020;
    protected override double DesignHeight => 820;
    private static double[] TextWhite => FoxGuiTheme.Text;
    private static double[] TextMuted => FoxGuiTheme.Muted;
    private static double[] TextGold => FoxGuiTheme.Accent;
    private static double[] TextLocked => FoxGuiTheme.LockedPanel;
    private static readonly (string Page, string Label, string Icon)[] Tabs =
    {
        ("overview", "journal-overview", "overview"),
        ("commands", "journal-orders", "orders"),
        ("duties", "journal-duties", "duties"),
        ("talents", "journal-talents", "companion-talents"),
        ("social", "journal-family", "family")
    };

    private readonly FeralKinshipCompanionSystem system;
    private readonly long targetEntityId;
    private readonly CompanionAnimalArt animalArt;
    private readonly CompanionJournalArt journalArt;
    private readonly CompanionTalentJournal talentJournal;
    private FoxPerkStatePacket state;
    private bool guideOpen;
    private bool guideDismissalNotified;
    private bool helpOpen;
    private bool helpHovered;
    private int textureId;

    public GuiElementFeralKinshipFoxPerksSurface(ICoreClientAPI capi, ElementBounds bounds,
        FeralKinshipCompanionSystem system, long targetEntityId) : base(capi, bounds)
    {
        this.system = system;
        this.targetEntityId = targetEntityId;
        animalArt = new(capi);
        journalArt = new(capi);
        talentJournal = new(capi, journalArt);
        guideOpen = system.ShouldShowCompanionTalentGuide();
    }

    public void NotifyGuideClosed()
    {
        if (guideOpen) DismissGuide();
    }

    public void ApplyState(FoxPerkStatePacket packet)
    {
        state = packet;
        Redraw();
    }

    public override bool Focusable => true;
    public override void OnFocusLost() { talentJournal.BlurSearch(); base.OnFocusLost(); }

    public override void OnKeyDown(ICoreClientAPI capi, KeyEvent args)
    {
        if (!guideOpen && !helpOpen && talentJournal.KeyDown(capi, args)) Redraw();
    }

    public override void OnKeyPress(ICoreClientAPI capi, KeyEvent args)
    {
        if (!guideOpen && !helpOpen && talentJournal.KeyPress(args)) Redraw();
    }

    public override void OnMouseWheel(ICoreClientAPI capi, MouseWheelEventArgs args)
    {
        if (guideOpen || helpOpen || state == null) return;
        double amount = args.deltaPrecise != 0f ? args.deltaPrecise : args.delta;
        if (!talentJournal.Scroll(CanvasMouseX(capi.Input.MouseX), CanvasMouseY(capi.Input.MouseY), amount)) return;
        Redraw();
        args.SetHandled();
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
    {
        Bounds.CalcWorldBounds();
        Redraw();
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        bool hovered = FoxGuiTheme.IsHelpHovered(CanvasMouseX(api.Input.MouseX), CanvasMouseY(api.Input.MouseY), CanvasWidth);
        if (hovered != helpHovered)
        {
            helpHovered = hovered;
            Redraw();
        }
        if (textureId > 0) Render2DTexture(textureId, Bounds);
    }

    public override void Dispose()
    {
        if (textureId > 0)
        {
            api.Render.GLDeleteTexture(textureId);
            textureId = 0;
        }
        animalArt.Dispose();
        journalArt.Dispose();
        base.Dispose();
    }

    public override void OnMouseDownOnElement(ICoreClientAPI capi, MouseEvent args)
    {
        args.Handled = true;
        if (args.Button != EnumMouseButton.Left) return;
        double x = CanvasMouseX(args.X);
        double y = CanvasMouseY(args.Y);
        if (HandleFontScaleClick(x, y)) { Redraw(); return; }
        HandleClick(x, y);
    }

    private static JournalRect TabBox(int i) => new(18 + i * 157, 88, 149, 36);

    private void HandleClick(double x, double y)
    {
        if (FoxGuiTheme.IsHelpHovered(x, y, CanvasWidth))
        {
            talentJournal.BlurSearch();
            if (guideOpen) DismissGuide();
            helpOpen = !helpOpen;
            FoxGuiTheme.PlayNavigation(api);
            Redraw();
            return;
        }
        if (guideOpen || helpOpen)
        {
            if (new JournalRect(CanvasWidth - 150, CanvasHeight - 52, 120, 30).Contains(x, y))
            {
                if (guideOpen) DismissGuide();
                helpOpen = false;
                Redraw();
            }
            else if (helpOpen && new JournalRect(CanvasWidth - 310, CanvasHeight - 52, 150, 30).Contains(x, y))
            {
                helpOpen = false;
                guideOpen = true;
                guideDismissalNotified = true;
                Redraw();
            }
            return;
        }
        if (state == null) return;
        if (GuiElementFeralKinshipFoxSocialSurface.BackToPack.Contains(x, y))
        {
            system.ReturnToJournalPack(targetEntityId);
            return;
        }

        for (int i = 0; i < Tabs.Length; i++)
        {
            if (!TabBox(i).Contains(x, y)) continue;
            if (Tabs[i].Page != "talents") system.TryOpenFoxSocialGui(targetEntityId, Tabs[i].Page);
            return;
        }

        var orders = GuiElementFeralKinshipFoxSocialSurface.QuickOrders;
        for (int i = 0; i < orders.Length; i++)
        {
            if (!GuiElementFeralKinshipFoxSocialSurface.QuickOrderBox(i).Contains(x, y)) continue;
            if (orders[i].Activity.Length == 0) system.RequestOpenCompanionBackpack(targetEntityId);
            else system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.SetActivity, orders[i].Activity);
            return;
        }

        if (talentJournal.Click(x, y)) Redraw();
    }

    private void Redraw()
    {
        Bounds.CalcWorldBounds();
        using ImageSurface image = new(Format.Argb32, Math.Max(1, Bounds.OuterWidthInt), Math.Max(1, Bounds.OuterHeightInt));
        using Context ctx = new(image);
        ScaleCanvas(ctx);
        Draw(ctx);
        generateTexture(image, ref textureId);
    }

    private void Draw(Context ctx)
    {
        int width = (int)CanvasWidth;
        int height = (int)CanvasHeight;
        FoxGuiTheme.DrawJournal(ctx, width, height, FoxGuiSurfaceKind.Companion);
        if (guideOpen) DrawGuideOverlay(ctx, width, height);
        else if (helpOpen) DrawHelpOverlay(ctx, width, height);
        else if (state == null)
            CompanionJournalUi.Text(ctx, CompanionLang.Get("ui-waiting-for-companion-data"), 32, 56, 830, 24, TextWhite);
        else DrawProfile(ctx);

        FoxGuiTheme.DrawWindowControls(ctx, api, width);
        FoxGuiTheme.DrawHelpGlyph(ctx, width, helpHovered);
    }

    private void DrawProfile(Context ctx)
    {
        var current = state;
        animalArt.DrawFace(ctx, current.SpeciesId, current.AppearanceCode, 18, 13, 60, targetEntityId, current.FoxId);
        CompanionJournalUi.Text(ctx, current.SpeciesDisplayName, 92, 26, 664, 15, TextMuted);
        CompanionJournalUi.Text(ctx, current.Name, 92, 53, 708, 25, TextWhite, true);
        CompanionJournalUi.Text(ctx, $"{CompanionActivityMode.DisplayName(current.ActivityMode)} · {CompanionLang.Get("journal-level-progress", current.Level, current.CurrentLevelExperience, current.RequiredLevelExperience)}",
            92, 76, 710, 15, TextGold);
        JournalRect back = GuiElementFeralKinshipFoxSocialSurface.BackToPack;
        DrawButton(ctx, CompanionLang.Get("journal-back-pack"), back.X, back.Y, back.Width, back.Height, true);

        for (int i = 0; i < Tabs.Length; i++)
        {
            var tab = Tabs[i];
            CompanionJournalUi.Tab(ctx, journalArt, TabBox(i), "tabs/" + tab.Icon, CompanionLang.Get(tab.Label), tab.Page == "talents");
        }

        JournalTalent[] personal = JournalTalentPresentation.Personal(current);
        JournalTalent[] pack = JournalTalentPresentation.Pack(current.PackTalents, current.PermanentRangeRank,
            current.PermanentExpeditionCapacityRank, 0);
        CompanionSpeciesTrait innate = CompanionSpeciesTraits.Get(current.SpeciesBonusKey);
        string innateEffects = innate == null ? "" : $"{innate.Name} · {string.Join(" ", CompanionSpeciesTraits.InnateDetails(innate.Species, current.SpeciesTraining))}";
        talentJournal.Draw(ctx, new JournalRect(18, 132, 984, 584), CompanionLang.Get("journal-companion-talents"),
            current.AvailablePoints, personal, pack, true,
            id => system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.BuyPerk, id),
            current.SpentPoints <= 0 ? null : () => system.SendFoxSocialAction(targetEntityId, FoxSocialRequestAction.ResetPerks),
            innateEffects);

        if (!string.IsNullOrWhiteSpace(current.Message))
            CompanionJournalUi.Text(ctx, current.Message, 22, 737, 974, 15, TextGold);
        FoxGuiTheme.DrawSectionRule(ctx, 18, 745, 984);
        var orders = GuiElementFeralKinshipFoxSocialSurface.QuickOrders;
        for (int i = 0; i < orders.Length; i++)
        {
            var order = orders[i];
            CompanionJournalUi.Tab(ctx, journalArt, GuiElementFeralKinshipFoxSocialSurface.QuickOrderBox(i),
                "commands/" + order.Icon, CompanionLang.Get(order.Label), order.Activity == current.ActivityMode);
        }
    }

    private void DrawHelpOverlay(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawOverlay(ctx, width, height, TextLocked);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:help-talent-title"), 30, 45, 23, TextWhite);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-talent-points-text"), 30, 78, width - 60, 17, TextWhite, 2, 14);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-talent-branches-text"), 30, 116, width - 60, 17, TextMuted, 4, 14);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-talent-rank-text"), 30, 184, width - 60, 17, TextMuted, 3, 14);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-talent-respec-text"), 30, 235, width - 60, 17, TextMuted, 2, 14);
        DrawWrapped(ctx, CompanionLang.Get("journal-help-talent-select"), 30, 286, width - 60, 17, TextMuted, 4, 14);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:help-talent-saved-text"), 30, 354, width - 60, 17, TextMuted, 3, 14);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:tutorial-bram-notes"), width - 310, height - 52, 150, 30, true);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:help-close"), width - 150, height - 52, 120, 30, true);
    }

    private void DrawGuideOverlay(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawOverlay(ctx, width, height, TextLocked);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:guide-talent-title"), 30, 45, 23, TextWhite);
        DrawText(ctx, Lang.Get("feralkinshipcompanions:guide-talent-byline"), 30, 73, 15, TextGold);
        DrawWrapped(ctx, CompanionLang.Get("journal-guide-talents"), 30, 110, width - 60, 18, TextWhite, 6, 15);
        FoxGuiTheme.DrawPanel(ctx, 30, height - 142, width - 60, 62, true);
        DrawWrapped(ctx, Lang.Get("feralkinshipcompanions:guide-open-handbook"), 44, height - 112, width - 88, 18, TextGold, 2, 14);
        DrawButton(ctx, Lang.Get("feralkinshipcompanions:guide-continue"), width - 150, height - 52, 120, 30, true);
    }

    private void DismissGuide()
    {
        if (!guideOpen)
        {
            return;
        }

        guideOpen = false;
        if (!guideDismissalNotified)
        {
            guideDismissalNotified = true;
            system.MarkCompanionTalentGuideSeen();
        }
    }

    private static void DrawWrapped(Context ctx, string text, double x, double baseline, double maxWidth, double lineHeight, double[] color, int maxLines, double fontSize = 12)
    {
        string[] words = (text ?? string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<string> lines = new();
        string line = string.Empty;
        foreach (string word in words)
        {
            string next = string.IsNullOrEmpty(line) ? word : line + " " + word;
            if (FeralKinshipCompanionUiSettings.GetTextWidth(next, fontSize) > maxWidth
                && line.Length > 0)
            {
                lines.Add(line);
                line = word;
            }
            else line = next;
        }
        if (line.Length > 0)
        {
            lines.Add(line);
        }
        for (int index = 0; index < Math.Min(maxLines, lines.Count); index++)
        {
            string rendered = lines[index];
            if (index == maxLines - 1 && lines.Count > maxLines)
            {
                rendered = FeralKinshipCompanionUiSettings.TrimTextToWidth(rendered + "…", maxWidth, fontSize);
            }
            DrawText(ctx, rendered, x, baseline + index * lineHeight * FeralKinshipCompanionUiSettings.TextScale, fontSize, color);
        }
    }

    private static void DrawButton(Context ctx, string label, double x, double y, double width, double height, bool active, double[] accent = null)
    {
        FoxGuiTheme.DrawButtonSurface(ctx, x, y, width, height, active);
        DrawText(ctx, label, x + 10, y + height / 2 + 6, 15, active ? accent ?? TextWhite : TextMuted);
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
