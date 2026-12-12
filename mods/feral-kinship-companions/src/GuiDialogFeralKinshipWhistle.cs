#nullable disable

using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace FeralKinshipCompanions;

public sealed class GuiDialogFeralKinshipWhistle : GuiDialog
{
    private const double DialogWidth = 700;
    private const double DialogHeight = 760;
    private readonly FeralKinshipCompanionSystem system;
    private GuiElementFeralKinshipWhistleSurface surface;

    public GuiDialogFeralKinshipWhistle(ICoreClientAPI capi, FeralKinshipCompanionSystem system)
        : base(capi)
    {
        this.system = system;
    }

    public override string ToggleKeyCombinationCode => null;

    public override void OnGuiOpened()
    {
        ComposeDialog();
        base.OnGuiOpened();
    }

    private void ComposeDialog()
    {
        ElementBounds contentBounds = ElementBounds.Fixed(0, 0, DialogWidth, DialogHeight)
            .WithFixedPadding(0);
        contentBounds.BothSizing = ElementSizing.Fixed;
        ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        GuiComposer composer = capi.Gui
            .CreateCompo("feralkinship-whistle", dialogBounds)
            .AddCompanionDialogBG(contentBounds)
            .AddDialogTitleBar(CompanionLang.Get("ui-companion-whistle"), () => TryClose())
            .BeginChildElements(contentBounds);

        surface = new GuiElementFeralKinshipWhistleSurface(
            capi,
            ElementBounds.Fixed(0, 0, DialogWidth, DialogHeight),
            system
        );
        composer.AddInteractiveElement(surface, "whistle-surface");
        SingleComposer = composer.Compose();
    }
}

internal sealed class GuiElementFeralKinshipWhistleSurface : GuiElementFeralKinshipScaledSurface
{
    protected override double DesignWidth => 700;
    protected override double DesignHeight => 760;
    private static double[] TextWhite => FoxGuiTheme.Text;
    private static double[] TextMuted => FoxGuiTheme.Muted;
    private static double[] TextGold => FoxGuiTheme.Accent;
    private static double[] TextButton => FoxGuiTheme.ButtonColor;

    private readonly FeralKinshipCompanionSystem system;
    private int textureId;
    private string hoveredCommand = string.Empty;
    private string activeTab = "commands";
    private int dutyMask = CompanionDuty.AllExceptSnowballsMask;
    private bool dutyMaskInitialized;

    public GuiElementFeralKinshipWhistleSurface(
        ICoreClientAPI capi,
        ElementBounds bounds,
        FeralKinshipCompanionSystem system)
        : base(capi, bounds)
    {
        this.system = system;
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
    {
        Bounds.CalcWorldBounds();
        Redraw();
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        double x = CanvasMouseX(api.Input.MouseX);
        double y = CanvasMouseY(api.Input.MouseY);
        string command = activeTab == "commands" ? FindCommand(x, y) : string.Empty;
        if (!string.Equals(command, hoveredCommand, StringComparison.Ordinal))
        {
            hoveredCommand = command;
            Redraw();
        }

        if (textureId > 0)
        {
            Render2DTexture(textureId, Bounds);
        }
    }

    public override void Dispose()
    {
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
        if (args.Button != EnumMouseButton.Left) return;

        double x = CanvasMouseX(args.X);
        double y = CanvasMouseY(args.Y);
        if (HandleFontScaleClick(x, y))
        {
            Redraw();
            return;
        }

        if (y >= 140 && y <= 174)
        {
            if (x >= 18 && x < 341) activeTab = "commands";
            else if (x >= 359 && x < 682) activeTab = "duties";
            Redraw();
            return;
        }

        if (activeTab == "duties")
        {
            if (y >= 476 && y <= 514 && x >= 18 && x <= 173)
            {
                dutyMask = CompanionDuty.WhistleRoutineMask;
                Redraw();
                return;
            }
            if (y >= 476 && y <= 514 && x >= 187 && x <= 342)
            {
                dutyMask = 0;
                Redraw();
                return;
            }

            int bit = FindDutyOption(x, y);
            if (bit != 0)
            {
                dutyMask ^= bit;
                Redraw();
                return;
            }

            if (y >= 690 && y <= 728 && x >= 18 && x <= 340)
            {
                system.SelectWhistleCommand($"duty:custom2-{dutyMask}");
                system.CloseWhistleGui();
                return;
            }
            if (y >= 690 && y <= 728 && x >= 360 && x <= 560)
            {
                system.ClearWhistleCommand();
                system.CloseWhistleGui();
                return;
            }
            return;
        }

        string command = FindCommand(x, y);
        if (CompanionWhistleCommand.IsValid(command))
        {
            system.SelectWhistleCommand(command);
            system.CloseWhistleGui();
        }
        else if (y >= 690 && y <= 728 && x >= 18 && x <= 220)
        {
            system.ClearWhistleCommand();
            system.CloseWhistleGui();
        }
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
        FoxGuiTheme.DrawJournal(ctx, width, height, FoxGuiSurfaceKind.Whistle);
        DrawText(ctx, CompanionLang.Get("ui-companion-whistle"), 24, 34, 25, TextWhite);
        DrawText(ctx, CompanionLang.Get("ui-choose-a-command-then-blow-the-whistle-to-apply-it-nearby"), 24, 58, 15, TextMuted);

        string selected = system.GetClientWhistleCommand();
        FoxGuiTheme.DrawPanel(ctx, 18, 72, width - 36, 66, !string.IsNullOrWhiteSpace(selected));
        DrawText(ctx,
            CompanionWhistleCommand.IsValid(selected)
                ? CompanionLang.Get("ui-selected-command", CompanionWhistleCommand.DisplayName(selected))
                : CompanionLang.Get("ui-no-companions-command-selected"),
            32,
            99,
            17,
            CompanionWhistleCommand.IsValid(selected) ? TextGold : TextWhite);
        CompanionGuiParagraph.Draw(ctx, "Owned PetAI pets receive the closest matching command; risk settings only affect Companions.", 32, 107, width - 64, 29, 12, TextMuted);

        DrawChoiceButton(ctx, CompanionLang.Get("ui-usual-commands"), 18, 140, 323, 34, activeTab == "commands");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-duties"), 359, 140, 323, 34, activeTab == "duties");
        if (activeTab == "duties") DrawDuties(ctx, width);
        else DrawUsualCommands(ctx, width, selected);
    }

    private void DrawUsualCommands(Context ctx, int width, string selected)
    {
        DrawText(ctx, CompanionLang.Get("tutorial-activity-heading"), 24, 198, 16, TextGold);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-follow"), 18, 210, 157, 34, selected == "activity:follow" || hoveredCommand == "activity:follow");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-at-ease"), 187, 210, 157, 34, selected == "activity:atease" || hoveredCommand == "activity:atease");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-rest"), 356, 210, 157, 34, selected == "activity:rest" || hoveredCommand == "activity:rest");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-return-home"), 525, 210, 157, 34, selected == "activity:returnhome" || hoveredCommand == "activity:returnhome");
        DrawText(ctx, CompanionLang.Get("ui-combat-style"), 24, 270, 16, TextGold);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-passive"), 18, 282, 210, 34, selected == "combat:passive" || hoveredCommand == "combat:passive");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-defensive"), 245, 282, 210, 34, selected == "combat:defensive" || hoveredCommand == "combat:defensive");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-protect"), 472, 282, 210, 34, selected == "combat:protect" || hoveredCommand == "combat:protect");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-assist"), 18, 322, 210, 34, selected == "combat:assist" || hoveredCommand == "combat:assist");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-aggressive"), 245, 322, 210, 34, selected == "combat:aggressive" || hoveredCommand == "combat:aggressive");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-flee"), 472, 322, 210, 34, selected == "combat:flee" || hoveredCommand == "combat:flee");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-attack-target"), 18, 362, 210, 34, selected == "target:attack" || hoveredCommand == "target:attack");
        DrawText(ctx, CompanionLang.Get("ui-risk-tolerance-2"), 24, 420, 16, TextGold);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-cautious"), 18, 432, 210, 34, selected == "risk:cautious" || hoveredCommand == "risk:cautious");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-steady"), 245, 432, 210, 34, selected == "risk:steady" || hoveredCommand == "risk:steady");
        DrawChoiceButton(ctx, CompanionLang.Get("ui-fearless"), 472, 432, 210, 34, selected == "risk:fearless" || hoveredCommand == "risk:fearless");
        DrawText(ctx, CompanionLang.Get("ui-utility"), 24, 500, 16, TextGold);
        DrawChoiceButton(ctx, CompanionLang.Get("ui-drop-held-items"), 18, 512, 210, 34, selected == "utility:drop-held-items" || hoveredCommand == "utility:drop-held-items");
        DrawChoiceButton(ctx, CompanionLang.Get(system.GetClientGiveRoomEnabled() ? "ui-give-me-room-on" : "ui-give-me-room-off"),
            245, 512, 210, 34, selected == "utility:give-me-room" || hoveredCommand == "utility:give-me-room");
        FoxGuiTheme.DrawPanel(ctx, 18, 556, width - 36, 104, false);
        DrawWrapped(ctx, CompanionLang.Get("ui-nearby-commands-reach-owned-companions-within-15-blocks-ho"), 32, 580, width - 64, 17, TextMuted, 2);
        string hoverDetails = string.IsNullOrWhiteSpace(hoveredCommand) ? "Hover over a command to see what it does." : GetCommandDescription(hoveredCommand);
        DrawWrapped(ctx, hoverDetails, 32, 620, width - 64, 17, TextGold, 2);
        DrawText(ctx, CompanionLang.Get("ui-select-a-command-to-close-this-menu-then-right-click-the-w"), 32, 676, 13, TextWhite);
        DrawButton(ctx, CompanionLang.Get("ui-clear-selection"), 18, 690, 202, 38, string.IsNullOrWhiteSpace(selected));
        CompanionGuiParagraph.Draw(ctx, "Clearing returns the whistle to PetAI's normal command behavior.", 236, 690, width - 254, 38, 13, TextMuted);
    }

    private void DrawDuties(Context ctx, int width)
    {
        if (!dutyMaskInitialized)
        {
            string selected = system.GetClientWhistleCommand();
            dutyMask = CompanionWhistleCommand.TryGetDutyMask(selected, out int selectedMask)
                ? selectedMask
                : CompanionDuty.AllExceptSnowballsMask;
            dutyMaskInitialized = true;
        }

        DrawText(ctx, CompanionLang.Get("ui-select-duties-to-apply-to-nearby-companions"), 24, 198, 16, TextGold);
        for (int i = 0; i < DutyOptions.Length; i++)
        {
            var option = DutyOptions[i];
            string label = option.Label.StartsWith("=") ? option.Label[1..] : CompanionLang.Get(option.Label);
            DrawCheckbox(ctx, label, 32 + i / 8 * 208, 216 + i % 8 * 30, CompanionDuty.IsSet(dutyMask, option.Bit));
        }
        DrawButton(ctx, "Enable routine", 18, 476, 155, 38, false);
        DrawButton(ctx, CompanionLang.Get("ui-disable-all"), 187, 476, 155, 38, false);
        FoxGuiTheme.DrawPanel(ctx, 18, 536, width - 36, 120, false);
        DrawWrapped(ctx, "Routine selects normal gathering, storage, knapping, resin, eggs and scavenging. Reseeding, snowballs and tasks that use stored supplies stay optional.", 32, 562, width - 64, 18, TextMuted, 3);
        DrawWrapped(ctx, "Apply to nearby adult Companions. Their usual wellbeing, range and storage requirements still apply.", 32, 622, width - 64, 17, TextGold, 2);
        DrawButton(ctx, CompanionLang.Get("ui-apply-selected-duties"), 18, 690, 322, 38, false);
        DrawButton(ctx, CompanionLang.Get("ui-clear-selection"), 360, 690, 202, 38, false);
    }

    private static void DrawCheckbox(Context ctx, string label, double x, double y, bool checkedValue)
    {
        FoxGuiTheme.DrawChoiceSurface(ctx, x, y, 22, 22, checkedValue);
        if (checkedValue)
        {
            ctx.SetSourceRGBA(TextGold[0], TextGold[1], TextGold[2], TextGold[3]);
            ctx.Rectangle(x + 5, y + 5, 12, 12);
            ctx.Fill();
        }
        DrawText(ctx, label, x + 30, y + 17, 14, checkedValue ? TextWhite : TextMuted, 160);
    }

    private static readonly (string Label, int Bit)[] DutyOptions =
    {
        ("ui-dropped-items", CompanionDuty.GroundDroppedItemsBit), ("ui-cattails", CompanionDuty.GroundCattailsBit),
        ("ui-flint", CompanionDuty.GroundFlintBit), ("ui-sticks", CompanionDuty.GroundSticksBit),
        ("ui-boulders", CompanionDuty.GroundBouldersBit), ("ui-rocks", CompanionDuty.GroundRocksBit),
        ("ui-mow-grass", CompanionDuty.MowLawnBit), ("ui-sort-storage", CompanionDuty.StorageSortingBit),
        ("ui-crops", CompanionDuty.FinishedCropsBit), ("ui-berries", CompanionDuty.FinishedBerriesBit),
        ("ui-mushrooms", CompanionDuty.FinishedMushroomsBit), ("ui-flowers", CompanionDuty.FlowerRemovalBit),
        ("ui-snow", CompanionDuty.SnowShovelingBit), ("ui-charcoal", CompanionDuty.CharcoalShovelingBit),
        ("ui-collect-snowballs", CompanionDuty.SnowballCollectionBit), ("=Reseed crops", CompanionDuty.ReseedingBit),
        ("=Fertilize crops", CompanionDuty.FertilizerBit), ("=Refill troughs", CompanionDuty.TroughRefillBit),
        ("=Assist knapping", CompanionDuty.KnappingBit), ("=Assist clay forming", CompanionDuty.ClayFormingBit),
        ("=Collect resin", CompanionDuty.ResinBit), ("=Prep pit kilns", CompanionDuty.PitKilnPrepBit),
        ("=Collect eggs", CompanionDuty.EggCollectionBit), ("=Scavenge rare finds", CompanionDuty.ScavengingBit)
    };
    private static int FindDutyOption(double x, double y)
    {
        for (int i = 0; i < DutyOptions.Length; i++)
        {
            double left = 32 + i / 8 * 208, top = 216 + i % 8 * 30;
            if (x >= left && x <= left + 190 && y >= top && y <= top + 24) return DutyOptions[i].Bit;
        }
        return 0;
    }

    private static string GetCommandDescription(string command)
    {
        return command switch
        {
            "activity:follow" => "Stay close and keep pace with you.",
            "activity:atease" => "Wander, socialize, play, and rest normally.",
            "activity:rest" => "Return home and recover until fully healed.",
            "activity:returnhome" => "Return home; the companion knows the way regardless of distance.",
            "combat:passive" => "Never starts fights.",
            "combat:defensive" => "Fights only after this companion is attacked.",
            "combat:protect" => "Defends you when you are attacked.",
            "combat:assist" => "Helps fight what you attack.",
            "combat:aggressive" => "Looks for known hostile creatures nearby.",
            "combat:flee" => "Avoids threats and flees from danger.",
            "target:attack" => "Orders nearby Companions to attack the creature you are looking at.",
            "risk:cautious" => "Retreats home below 40% health.",
            "risk:steady" => "Retreats home below 20% health.",
            "risk:fearless" => "Never retreats automatically.",
            "utility:drop-held-items" => "Drops each nearby Companion's carried cargo and holds them still for 10 seconds.",
            "utility:give-me-room" => CompanionLang.Get("ui-give-me-room-description"),
            "duty:cleanup" => "Enable Ground Cleanup and disable the other background duties.",
            "duty:mow" => "Enable Mow the Lawn and disable the other background duties.",
            "duty:finished" => "Enable Gather Finished Products and disable the other background duties.",
            "duty:flowers" => "Enable Flower Removal and disable the other background duties.",
            "duty:snow" => "Enable Snow Shoveling and disable the other background duties.",
            "duty:charcoal" => "Enable Charcoal Shoveling and disable the other background duties.",
            "duty:all" => "Enable all normal duties, including storage sorting; snowball collection remains optional.",
            "duty:none" => "Disable all background duties.",
            var custom when CompanionWhistleCommand.IsValid(custom)
                && CompanionWhistleCommand.IsDuty(custom) => "Apply the selected duty checkboxes to nearby adult Companions.",
            _ => string.Empty
        };
    }

    private static string FindCommand(double x, double y)
    {
        if (y >= 210 && y < 244)
        {
            if (x >= 18 && x < 175) return "activity:follow";
            if (x >= 187 && x < 344) return "activity:atease";
            if (x >= 356 && x < 513) return "activity:rest";
            if (x >= 525 && x < 682) return "activity:returnhome";
        }
        else if (y >= 282 && y < 316)
        {
            if (x >= 18 && x < 228) return "combat:passive";
            if (x >= 245 && x < 455) return "combat:defensive";
            if (x >= 472 && x < 682) return "combat:protect";
        }
        else if (y >= 322 && y < 356)
        {
            if (x >= 18 && x < 228) return "combat:assist";
            if (x >= 245 && x < 455) return "combat:aggressive";
            if (x >= 472 && x < 682) return "combat:flee";
        }
        else if (y >= 362 && y < 396)
        {
            if (x >= 18 && x < 228) return "target:attack";
        }
        else if (y >= 432 && y < 466)
        {
            if (x >= 18 && x < 228) return "risk:cautious";
            if (x >= 245 && x < 455) return "risk:steady";
            if (x >= 472 && x < 682) return "risk:fearless";
        }
        else if (y >= 512 && y < 546)
        {
            if (x >= 18 && x < 228) return "utility:drop-held-items";
            if (x >= 245 && x < 455) return "utility:give-me-room";
        }
        return string.Empty;
    }

    private static void DrawChoiceButton(Context ctx, string label, double x, double y, double width, double height, bool selected)
    {
        FoxGuiTheme.DrawChoiceSurface(ctx, x, y, width, height, selected);
        if (selected)
        {
            ctx.SetSourceRGBA(TextGold[0], TextGold[1], TextGold[2], TextGold[3]);
            ctx.Rectangle(x, y, 4, height);
            ctx.Fill();
        }
        DrawText(ctx, label, x + 12, y + height / 2 + 6, 15, selected ? TextGold : TextWhite, width - 24);
    }

    private static void DrawButton(Context ctx, string label, double x, double y, double width, double height, bool disabled)
    {
        FoxGuiTheme.DrawButtonSurface(ctx, x, y, width, height, !disabled);
        DrawText(ctx, label, x + 12, y + height / 2 + 6, 15, disabled ? TextMuted : TextWhite, width - 24);
    }

    private static void DrawWrapped(Context ctx, string text, double x, double baseline, double maxWidth, double lineHeight, double[] color, int maxLines)
    {
        CompanionGuiParagraph.Draw(ctx, text, x, baseline - 14, maxWidth, lineHeight * maxLines, 14, color);
    }

    private static void DrawText(Context ctx, string text, double x, double baseline, double size, double[] color, double maxWidth = double.NaN)
    {
        GuiElementCompanionMoodDetails.Text(ctx, text ?? string.Empty, x, baseline, size, color,
            double.IsNaN(maxWidth) ? Math.Max(1, 682 - x) : maxWidth);
    }
}
