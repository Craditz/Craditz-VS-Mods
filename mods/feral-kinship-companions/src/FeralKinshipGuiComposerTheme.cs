#nullable enable
using System;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

internal static class FeralKinshipGuiComposerTheme
{
    // Native input/confirmation dialogs share the same saved journal palette as
    // the large hand-drawn screens. Keep native widgets and their keyboard behavior.
    internal static GuiComposer AddCompanionDialogBG(this GuiComposer composer, ElementBounds bounds,
        bool withTitleBar = true, double strokeWidth = 5, float alpha = 0.75f)
    {
        return composer.AddStaticCustomDraw(bounds, (ctx, surface, current) =>
        {
            FeralKinshipCompanionUiSettings.EnsureLoaded(composer.Api);
            double scale = Math.Max(0.01, RuntimeEnv.GUIScale);
            ctx.Save();
            ctx.Translate(current.bgDrawX, current.bgDrawY);
            ctx.Scale(scale, scale);
            FoxGuiTheme.DrawJournal(ctx, current.OuterWidth / scale, current.OuterHeight / scale);
            ctx.Restore();
        });
    }
}
