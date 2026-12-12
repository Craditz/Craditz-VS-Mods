#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace FeralKinshipCompanions;

public sealed class GuiDialogFeralKinshipGuide : GuiDialog
{
    private const double DialogWidth = 820;
    private const double DialogHeight = 720;

    public GuiDialogFeralKinshipGuide(
        ICoreClientAPI capi,
        FeralKinshipCompanionSystem system,
        BrambleStatePacket state) : base(capi)
    {
        Surface = new GuiElementFeralKinshipGuideSurface(
            capi,
            ElementBounds.Fixed(0, 0, DialogWidth, DialogHeight),
            system,
            state,
            () => TryClose());
    }

    private GuiElementFeralKinshipGuideSurface Surface { get; }
    public override string ToggleKeyCombinationCode => null;

    public override void OnGuiOpened()
    {
        ElementBounds contentBounds = ElementBounds.Fixed(0, 0, DialogWidth, DialogHeight).WithFixedPadding(0);
        contentBounds.BothSizing = ElementSizing.Fixed;
        ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        SingleComposer = capi.Gui.CreateCompo("feralkinship-bramble", dialogBounds)
            .AddCompanionDialogBG(contentBounds)
            .AddDialogTitleBar(CompanionLang.Get("ui-bramble"), () => TryClose())
            .BeginChildElements(contentBounds)
            .AddInteractiveElement(Surface, "bramble-surface")
            .EndChildElements()
            .Compose();
        base.OnGuiOpened();
    }

    public override void OnGuiClosed()
    {
        Surface.ResolveClosedOffer();
        base.OnGuiClosed();
    }
}

internal sealed class GuiElementFeralKinshipGuideSurface : GuiElementFeralKinshipScaledSurface
{
    private enum GuidePage { Offer, Species, Home, Next, Taming, Topics, Topic, About, Hints, Treatment, Dismissal }

    private static readonly (string Id, string LabelKey)[] GuideTopics =
    {
        ("interaction", "ui-interaction"), ("follow", "ui-follow"), ("at_ease", "ui-at-ease"),
        ("rest", "ui-rest"), ("return_home", "ui-return-home"), ("combat_style", "ui-combat-and-risk"),
        ("requests", "ui-requests"), ("hunger", "ui-hunger"), ("juveniles", "ui-juveniles"),
        ("talents", "ui-talents-2"), ("camps_dens", "ui-camps-and-dens"), ("pack", "ui-pack-status"),
        ("duties", "ui-duties"), ("work_carts", "ui-work-carts"), ("expeditions", "ui-expeditions"),
        ("wounded", "ui-wounded"), ("mortal", "ui-mortally-wounded"), ("bramble_difference", "ui-how-bramble-differs")
    };

    protected override double DesignWidth => 820;
    protected override double DesignHeight => 720;
    private static double[] TextWhite => FoxGuiTheme.Text;
    private static double[] TextMuted => FoxGuiTheme.Muted;
    private static double[] TextGold => FoxGuiTheme.Accent;

    private readonly FeralKinshipCompanionSystem system;
    private readonly Action close;
    private readonly BrambleStatePacket state;
    private GuidePage page;
    private string selectedTopic = string.Empty;
    private int tamingPage;
    private int textureId;
    private FeralKinshipCompanionSystem.GuideAdviceClient currentAdvice;
    private bool offerResolved;

    public GuiElementFeralKinshipGuideSurface(
        ICoreClientAPI capi,
        ElementBounds bounds,
        FeralKinshipCompanionSystem system,
        BrambleStatePacket state,
        Action close) : base(capi, bounds)
    {
        this.system = system;
        this.state = state;
        this.close = close;
        page = state.ShowOnboarding
            ? GuidePage.Offer
            : state.DismissalPending
                ? GuidePage.Dismissal
            : state.OnboardingState == BrambleOnboardingState.Accepted && !state.SpeciesChosen
                ? GuidePage.Species
                : GuidePage.Home;
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
    {
        Bounds.CalcWorldBounds();
        Redraw();
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (textureId > 0) Render2DTexture(textureId, Bounds);
    }

    public override void Dispose()
    {
        if (textureId > 0) api.Render.GLDeleteTexture(textureId);
        textureId = 0;
        base.Dispose();
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        args.Handled = true;
        if (args.Button != EnumMouseButton.Left) return;
        double x = CanvasMouseX(args.X);
        double y = CanvasMouseY(args.Y);
        if (HandleFontScaleClick(x, y)) { Redraw(); return; }
        HandleClick(x, y);
    }

    public void ResolveClosedOffer()
    {
        if (page == GuidePage.Offer && !offerResolved)
        {
            offerResolved = true;
            system.SendBrambleChoice(BrambleRequestPacket.OnboardingChoice, "dismiss");
        }
    }

    private void Redraw()
    {
        Bounds.CalcWorldBounds();
        ImageSurface image = new(Format.Argb32, Math.Max(1, Bounds.OuterWidthInt), Math.Max(1, Bounds.OuterHeightInt));
        Context ctx = new(image);
        try
        {
            ScaleCanvas(ctx);
            Draw(ctx, (int)CanvasWidth, (int)CanvasHeight);
            generateTexture(image, ref textureId);
        }
        finally { ctx.Dispose(); image.Dispose(); }
    }

    private void Draw(Context ctx, int width, int height)
    {
        FoxGuiTheme.DrawJournal(ctx, width, height, FoxGuiSurfaceKind.Companion);
        FoxGuiTheme.DrawWindowControls(ctx, api, width);
        string status = CompanionLang.Get(state.Follow ? "ui-following" : "ui-staying");
        double headerRight = FoxGuiTheme.ThemeButtonX(width) - 12;
        double statusWidth = Math.Min(150, FeralKinshipCompanionUiSettings.GetTextWidth(status, 15));
        string title = FeralKinshipCompanionUiSettings.TrimTextToWidth(
            CompanionLang.Get("ui-bramble"), headerRight - 28 - 16 - statusWidth, 27);
        double statusX = Math.Max(148, 28 + FeralKinshipCompanionUiSettings.GetTextWidth(title, 27) + 16);
        DrawText(ctx, title, 28, 42, 27, TextWhite);
        DrawText(ctx, FeralKinshipCompanionUiSettings.TrimTextToWidth(status, statusWidth + 1, 15), statusX, 42, 15, TextMuted);
        switch (page)
        {
            case GuidePage.Offer: DrawOffer(ctx, width, height); break;
            case GuidePage.Species: DrawSpecies(ctx, width, height); break;
            case GuidePage.Next: DrawNext(ctx, width, height); break;
            case GuidePage.Taming: DrawTaming(ctx, width, height); break;
            case GuidePage.Topics: DrawTopics(ctx, width, height); break;
            case GuidePage.Topic: DrawTopic(ctx, width, height); break;
            case GuidePage.About: DrawAbout(ctx, width, height); break;
            case GuidePage.Hints: DrawHints(ctx, width, height); break;
            case GuidePage.Treatment: DrawTreatment(ctx, width, height); break;
            case GuidePage.Dismissal: DrawDismissal(ctx, width, height); break;
            default: DrawHome(ctx, width, height); break;
        }
    }

    private void DrawOffer(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-something-at-the-firelight"), 30, 92, 22, TextGold);
        DrawWrapped(ctx, system.BrambleLine("bramble.onboarding.first_offer.01"), 30, 140, width - 60, 22, TextWhite, 6);
        DrawWrapped(ctx, system.BrambleLine("bramble.onboarding.first_offer.02"), 30, 285, width - 60, 22, TextGold, 3);
        DrawButton(ctx, CompanionLang.Get("ui-accept-help"), 30, 400, 230, 46, true);
        DrawButton(ctx, CompanionLang.Get("ui-not-right-now"), 295, 400, 230, 46, true);
        DrawButton(ctx, CompanionLang.Get("ui-ask-later"), 560, 400, 230, 46, true);
        DrawWrapped(ctx, CompanionLang.Get("ui-your-answer-is-saved-for-this-player-in-this-world-bramble"), 30, 505, width - 60, 18, TextMuted, 3);
    }

    private void DrawSpecies(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-choose-the-first-animal-to-learn"), 30, 84, 22, TextGold);
        DrawWrapped(ctx, string.IsNullOrWhiteSpace(state.ResponseLine) ? system.BrambleLine("bramble.onboarding.accept.01") : state.ResponseLine,
            30, 122, width - 60, 19, TextWhite, 3);
        for (int i = 0; i < FeralKinshipCompanionSystem.BrambleTutorialSpeciesIds.Length; i++)
        {
            int col = i % 3;
            int row = i / 3;
            string id = FeralKinshipCompanionSystem.BrambleTutorialSpeciesIds[i];
            DrawButton(ctx, FeralKinshipCompanionSystem.GetBrambleSpeciesDisplayName(id), 30 + col * 260, 210 + row * 66, 230, 42, true);
        }
        DrawWrapped(ctx, CompanionLang.Get("ui-this-changes-bramble-s-visible-form-not-his-name-ownership"), 30, 520, width - 60, 18, TextMuted, 3);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawHome(Context ctx, int width, int height)
    {
        DrawWrapped(ctx,
            string.IsNullOrWhiteSpace(state.ResponseLine)
                ? CompanionLang.Get("ui-i-am-here-to-help-you-understand-the-others-ask-what-to-do")
                : state.ResponseLine,
            30, 92, width - 60, 20, TextWhite, 4);
        DrawButton(ctx, CompanionLang.Get("ui-what-should-i-do-next"), 30, 205, 360, 44, true);
        DrawButton(ctx, state.FirstTamingChapter ? CompanionLang.Get("ui-first-taming-guide") : CompanionLang.Get("ui-companion-guide"), 430, 205, 360, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-about-bramble"), 30, 270, 360, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-hint-preferences"), 430, 270, 360, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-choose-bramble-s-form"), 30, 335, 360, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-refresh-recommendation"), 430, 335, 360, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-let-bramble-move-on"), 30, 400, 360, 44, true);
        DrawWrapped(ctx, system.BrambleLine("bramble.guide.bramble_difference.01"), 30, 490, width - 60, 19, TextGold, 3);
        DrawWrapped(ctx, CompanionLang.Get("ui-right-click-bramble-with-an-empty-hand-for-help-sneak-and"), 30, 580, width - 60, 18, TextMuted, 3);
        DrawFooter(ctx, width, height, true);
    }

    private void DrawDismissal(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-a-gentle-farewell"), 30, 92, 22, TextGold);
        DrawWrapped(ctx,
            string.IsNullOrWhiteSpace(state.ResponseLine)
                ? CompanionLang.Get("ui-i-think-i-can-manage-from-here-bramble-will-move-on-and-wi")
                : state.ResponseLine,
            30, 140, width - 60, 21, TextWhite, 5);
        DrawWrapped(ctx, CompanionLang.Get("ui-this-is-permanent-you-can-keep-bramble-here-or-let-him-go"), 30, 290, width - 60, 18, TextMuted, 3);
        DrawButton(ctx, CompanionLang.Get("ui-keep-bramble"), 30, 390, 360, 46, true);
        DrawButton(ctx, CompanionLang.Get("ui-let-bramble-move-on"), 430, 390, 360, 46, true);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawNext(Context ctx, int width, int height)
    {
        currentAdvice = system.GetGuideAdviceClient();
        DrawText(ctx, currentAdvice.Heading, 30, 88, 22, TextGold);
        DrawWrapped(ctx, currentAdvice.Body, 30, 128, width - 60, 20, TextWhite, 5);
        for (int i = 0; i < Math.Min(3, currentAdvice.Steps.Length); i++) DrawStep(ctx, (i + 1).ToString(), currentAdvice.Steps[i], 30, 260 + i * 65);
        if (state.NearbyWildTarget && currentAdvice.Id is "no_companion" or "nearby_target")
            DrawWrapped(ctx, system.BrambleLine("bramble.next.nearby_target.01").Replace("{species}", FeralKinshipCompanionSystem.GetBrambleSpeciesDisplayName(state.SpeciesId)), 30, 480, width - 60, 18, TextGold, 3);
        if (currentAdvice.HasAction) DrawButton(ctx, currentAdvice.ActionLabel, 30, 565, 260, 38, true);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawTaming(Context ctx, int width, int height)
    {
        if (!state.FirstTamingChapter)
        {
            page = GuidePage.Topics;
            DrawTopics(ctx, width, height);
            return;
        }
        string species = FeralKinshipCompanionSystem.GetBrambleSpeciesDisplayName(state.SpeciesId);
        DrawText(ctx, CompanionLang.Get("ui-first-taming", species), 30, 84, 22, TextGold);
        if (tamingPage == 0)
        {
            string[] ids = { "bramble.taming.common.start.01", "bramble.taming.common.food.01", "bramble.taming.common.patience.01", "bramble.taming.common.after.01" };
            double y = 126;
            foreach (string id in ids) { DrawWrapped(ctx, system.BrambleLine(id), 30, y, width - 60, 18, TextWhite, 3); y += 82; }
            string relationId = state.PlayerSpeciesRelationship switch
            {
                "same" => "bramble.taming.same_species.01", "different" => "bramble.taming.different_species.01", _ => "bramble.taming.unknown_species.01"
            };
            DrawWrapped(ctx, system.BrambleLine(relationId), 30, 480, width - 60, 18, TextGold, 3);
            DrawButton(ctx, CompanionLang.Get("ui-species-details"), 30, 590, 230, 36, true);
        }
        else
        {
            IReadOnlyList<BrambleDialogueEntry> lines = system.BrambleLines("bramble.taming." + state.SpeciesId + ".");
            if (state.SpeciesId == "wolf")
            {
                lines = lines.Where(entry => entry.Id.EndsWith(".03", StringComparison.Ordinal)
                    || state.PlayerSpeciesRelationship == "same" && entry.Id.EndsWith(".01", StringComparison.Ordinal)
                    || state.PlayerSpeciesRelationship == "different" && entry.Id.EndsWith(".02", StringComparison.Ordinal)).ToList();
            }
            double y = 128;
            foreach (BrambleDialogueEntry entry in lines) { DrawWrapped(ctx, system.BrambleLine(entry.Id, entry.Line), 30, y, width - 60, 19, TextWhite, 4); y += 100; }
            DrawText(ctx, CompanionLang.Get("ui-accepted-taming-foods-live-rules"), 30, 450, 17, TextGold);
            DrawWrapped(ctx, state.AcceptedFoods.Count == 0 ? CompanionLang.Get("ui-no-accepted-food-data-is-currently-loaded") : string.Join("  •  ", state.AcceptedFoods), 30, 482, width - 60, 18, TextMuted, 5);
            if (state.NearbyWildTarget) DrawWrapped(ctx, system.BrambleLine("bramble.next.nearby_target.01").Replace("{species}", species), 30, 580, width - 60, 18, TextGold, 2);
            DrawButton(ctx, CompanionLang.Get("ui-common-approach"), 560, 620, 230, 34, true);
        }
        DrawFooter(ctx, width, height, false);
    }

    private void DrawTopics(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-companion-guide"), 30, 84, 22, TextGold);
        DrawWrapped(ctx, CompanionLang.Get("ui-the-first-taming-chapter-retires-after-your-first-ordinary"), 30, 118, width - 60, 18, TextMuted, 3);
        for (int i = 0; i < GuideTopics.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            DrawButton(ctx, CompanionLang.Get(GuideTopics[i].LabelKey), 30 + col * 395, 182 + row * 47, 365, 34, true);
        }
        DrawFooter(ctx, width, height, false);
    }

    private void DrawTopic(Context ctx, int width, int height)
    {
        var topic = GuideTopics.FirstOrDefault(item => item.Id == selectedTopic);
        DrawText(ctx, string.IsNullOrWhiteSpace(topic.LabelKey) ? CompanionLang.Get("ui-companion-guide") : CompanionLang.Get(topic.LabelKey), 30, 90, 23, TextGold);
        DrawWrapped(ctx, CompanionLang.Get("ui-right-click-an-ordinary-companion-with-an-empty-hand-to-op"), 30, 122, width - 60, 18, TextMuted, 4);
        DrawWrapped(ctx, system.BrambleLine("bramble.guide." + selectedTopic + ".01"), 30, 180, width - 60, 23, TextWhite, 8);
        if (selectedTopic == "wounded" || selectedTopic == "mortal") DrawButton(ctx, CompanionLang.Get("ui-treatment-help"), 30, 520, 240, 40, true);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawAbout(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-about-bramble"), 30, 84, 22, TextGold);
        DrawText(ctx, CompanionLang.Get("ui-what-i-am"), 30, 126, 16, TextGold);
        DrawWrapped(ctx,
            system.BrambleLine("bramble.self.what_are_you.01") + " " + system.BrambleLine("bramble.self.what_are_you.02"),
            30, 150, width - 60, 18, TextWhite, 2);

        DrawText(ctx, CompanionLang.Get("ui-my-job"), 30, 212, 16, TextGold);
        DrawWrapped(ctx,
            CompanionLang.Get("ui-i-explain-the-companion-systems-i-do-not-perform-their-dut", system.BrambleLine("bramble.self.why_no_work.01"), system.BrambleLine("bramble.self.why_no_work.02")),
            30, 236, width - 60, 18, TextWhite, 3);

        DrawText(ctx, CompanionLang.Get("ui-what-i-do-not-do"), 30, 316, 16, TextGold);
        DrawWrapped(ctx, system.BrambleLine("bramble.self.why_no_fight.01"), 30, 340, width - 60, 18, TextWhite, 3);

        DrawText(ctx, CompanionLang.Get("ui-a-few-boundaries"), 30, 410, 16, TextGold);
        DrawWrapped(ctx,
            CompanionLang.Get("ui-rename-bramble", system.BrambleLine("bramble.self.why_no_pack.01"), system.BrambleLine("bramble.self.why_no_pack.02"), system.BrambleLine("bramble.self.rename.01")),
            30, 434, width - 60, 18, TextWhite, 3);

        DrawText(ctx, CompanionLang.Get("ui-follow-or-stay"), 30, 510, 16, TextGold);
        DrawWrapped(ctx,
            CompanionLang.Get("ui-stay-follow-again", system.BrambleLine("bramble.ambient.stay.01"), system.BrambleLine("bramble.ambient.resume.01")),
            30, 534, width - 60, 18, TextWhite, 2);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawHints(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-unsolicited-hints"), 30, 84, 22, TextGold);
        DrawWrapped(ctx, CompanionLang.Get("ui-bramble-is-quiet-by-default-occasional-is-the-recommended"), 30, 125, width - 60, 20, TextWhite, 4);
        DrawButton(ctx, CompanionLang.Get("ui-quiet", (state.HintMode == "quiet" ? "  • selected" : "")), 30, 240, 230, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-occasional-recommended", (state.HintMode == "occasional" ? "  • selected" : "")), 295, 240, 230, 44, true);
        DrawButton(ctx, CompanionLang.Get("ui-frequent", (state.HintMode == "frequent" ? "  • selected" : "")), 560, 240, 230, 44, true);
        DrawWrapped(ctx, system.BrambleLine("bramble.hints.quiet.01"), 30, 345, width - 60, 18, TextMuted, 3);
        DrawWrapped(ctx, system.BrambleLine("bramble.hints.occasional.01"), 30, 420, width - 60, 18, TextGold, 3);
        DrawWrapped(ctx, system.BrambleLine("bramble.hints.frequent.01"), 30, 495, width - 60, 18, TextMuted, 3);
        DrawFooter(ctx, width, height, false);
    }

    private void DrawTreatment(Context ctx, int width, int height)
    {
        DrawText(ctx, CompanionLang.Get("ui-treatment-help"), 30, 84, 22, TextGold);
        DrawWrapped(ctx, system.BrambleLine("bramble.guide.mortal.01"), 30, 130, width - 60, 21, TextGold, 3);
        DrawWrapped(ctx, system.BrambleLine("bramble.guide.wounded.01"), 30, 205, width - 60, 20, TextWhite, 3);
        DrawStep(ctx, "1", CompanionLang.Get("ui-hold-a-valid-vanilla-healing-item-such-as-the-appropriate"), 30, 300);
        DrawStep(ctx, "2", CompanionLang.Get("ui-hold-the-healing-item-then-ctrl-right-click-the-wounded-co"), 30, 370);
        DrawStep(ctx, "3", CompanionLang.Get("ui-keep-the-companion-safe-until-the-recovering-state-finishe"), 30, 440);
        DrawWrapped(ctx, CompanionLang.Get("ui-wounded-interaction-deliberately-does-not-open-the-ordinar"), 30, 545, width - 60, 18, TextMuted, 4);
        DrawFooter(ctx, width, height, false);
    }

    private void HandleClick(double x, double y)
    {
        if (page == GuidePage.Offer)
        {
            if (y is >= 400 and <= 446)
            {
                offerResolved = true;
                string choice = x < 275 ? "accept" : x < 545 ? "not-now" : "ask-later";
                system.SendBrambleChoice(BrambleRequestPacket.OnboardingChoice, choice);
            }
            return;
        }
        if (page == GuidePage.Species)
        {
            if (y >= 210 && y <= 450)
            {
                int col = (int)((x - 30) / 260);
                int row = (int)((y - 210) / 66);
                int index = row * 3 + col;
                if (col is >= 0 and < 3 && index >= 0 && index < FeralKinshipCompanionSystem.BrambleTutorialSpeciesIds.Length)
                    system.SendBrambleChoice(BrambleRequestPacket.SelectSpecies, FeralKinshipCompanionSystem.BrambleTutorialSpeciesIds[index]);
            }
            else HandleFooter(x, y);
            return;
        }
        if (HandleFooter(x, y)) return;

        if (page == GuidePage.Dismissal)
        {
            if (y is >= 390 and <= 436)
            {
                if (x < 410) system.SendBrambleChoice(BrambleRequestPacket.CancelDismissal);
                else system.SendBrambleChoice(BrambleRequestPacket.ConfirmDismissal, "confirm");
            }
            return;
        }

        if (page == GuidePage.Home)
        {
            if (y is >= 205 and <= 249) page = x < 410 ? GuidePage.Next : state.FirstTamingChapter ? GuidePage.Taming : GuidePage.Topics;
            else if (y is >= 270 and <= 314) page = x < 410 ? GuidePage.About : GuidePage.Hints;
            else if (y is >= 335 and <= 379)
            {
                if (x < 410) page = GuidePage.Species;
                else { system.SendBrambleChoice(BrambleRequestPacket.Refresh); return; }
            }
            else if (y is >= 400 and <= 444)
            {
                system.SendBrambleChoice(BrambleRequestPacket.BeginDismissal);
                return;
            }
        }
        else if (page == GuidePage.Next && currentAdvice != null && currentAdvice.HasAction && y is >= 565 and <= 603)
        {
            if (currentAdvice.Action == FeralKinshipCompanionSystem.GuideAdviceAction.TreatmentHelp) page = GuidePage.Treatment;
            else if (currentAdvice.Action == FeralKinshipCompanionSystem.GuideAdviceAction.OpenTamingGuide) page = GuidePage.Taming;
            else system.TryFollowGuideAdvice(currentAdvice);
        }
        else if (page == GuidePage.Taming)
        {
            if (tamingPage == 0 && y is >= 590 and <= 626) tamingPage = 1;
            else if (tamingPage == 1 && x >= 560 && y is >= 620 and <= 654) tamingPage = 0;
        }
        else if (page == GuidePage.Topics && y >= 182 && y <= 605)
        {
            int col = x < 410 ? 0 : 1;
            int row = (int)((y - 182) / 47);
            int index = row * 2 + col;
            if (index >= 0 && index < GuideTopics.Length) { selectedTopic = GuideTopics[index].Id; page = GuidePage.Topic; }
        }
        else if (page == GuidePage.Topic && (selectedTopic == "wounded" || selectedTopic == "mortal") && y is >= 520 and <= 560)
            page = GuidePage.Treatment;
        else if (page == GuidePage.Hints && y is >= 240 and <= 284)
        {
            string mode = x < 275 ? "quiet" : x < 545 ? "occasional" : "frequent";
            system.SendBrambleChoice(BrambleRequestPacket.SetHintMode, mode);
            return;
        }
        FoxGuiTheme.PlayNavigation(api);
        Redraw();
    }

    private bool HandleFooter(double x, double y)
    {
        if (y < CanvasHeight - 48 || y > CanvasHeight - 18) return false;
        if (x <= 180)
        {
            page = page == GuidePage.Topic ? GuidePage.Topics : GuidePage.Home;
            FoxGuiTheme.PlayNavigation(api);
            Redraw();
        }
        else if (x >= CanvasWidth - 160) close();
        return true;
    }

    private void DrawFooter(Context ctx, int width, int height, bool home)
    {
        if (!home) DrawButton(ctx, CompanionLang.Get("ui-back"), 30, height - 48, 120, 30, true);
        DrawButton(ctx, CompanionLang.Get("ui-close"), width - 150, height - 48, 120, 30, true);
    }

    private static void DrawStep(Context ctx, string number, string text, double x, double y)
    {
        FoxGuiTheme.DrawPanel(ctx, x, y, 44, 44, true);
        DrawText(ctx, number, x + 16, y + 29, 17, TextGold);
        DrawWrapped(ctx, text, x + 62, y + 27, 680, 18, TextWhite, 2);
    }

    private static void DrawButton(Context ctx, string label, double x, double y, double width, double height, bool enabled)
    {
        FoxGuiTheme.DrawButtonSurface(ctx, x, y, width, height, enabled);
        DrawText(ctx, label, x + 14, y + height / 2 + 6, 15, enabled ? TextWhite : TextMuted);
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

    private static void DrawWrapped(Context ctx, string text, double x, double baseline, double maxWidth, double lineHeight, double[] color, int maxLines)
    {
        string[] words = (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string line = string.Empty;
        int drawn = 0;
        foreach (string word in words)
        {
            if (drawn >= maxLines) break;
            string candidate = string.IsNullOrEmpty(line) ? word : line + " " + word;
            if (FeralKinshipCompanionUiSettings.GetTextWidth(candidate, 14) <= maxWidth) { line = candidate; continue; }
            if (!string.IsNullOrEmpty(line))
            {
                DrawText(ctx, line, x, baseline + drawn * lineHeight * FeralKinshipCompanionUiSettings.TextScale, 14, color);
                drawn++;
            }
            line = word;
        }
        if (drawn < maxLines && !string.IsNullOrEmpty(line)) DrawText(ctx, line, x, baseline + drawn * lineHeight * FeralKinshipCompanionUiSettings.TextScale, 14, color);
    }
}
