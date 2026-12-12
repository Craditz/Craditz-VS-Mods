#nullable enable

using System;
using System.Linq;
using Vintagestory.API.Client;

namespace FeralKinshipCompanions;

internal static class CompanionHudLabel
{
    internal static LoadedTexture Create(ICoreClientAPI api, string text, int lineWidth, double[]? ink = null)
    {
        using var font = CairoFont.WhiteSmallishText().WithColor(ink ?? FoxGuiTheme.Text);
        var background = new TextBackground
        {
            HorPadding = 8, VerPadding = 4, Radius = 4, BorderWidth = 1,
            FillColor = FoxGuiTheme.TooltipBackground, BorderColor = FoxGuiTheme.Accent
        };
        // Wrap the actual lines first. The max-width texture overload uses
        // different widths for measurement and painting, which can clip a word.
        string[] lines = new TextDrawUtil().Lineize(font, text, lineWidth)
            .Select(line => line.Text.TrimEnd()).ToArray();
        double width = lines.Max(line =>
        {
            var extent = font.GetTextExtents(line);
            return Math.Max(extent.XAdvance, extent.XBearing + extent.Width);
        });
        int height = (int)Math.Ceiling(font.GetFontExtents().Height * lines.Length);
        return api.Gui.TextTexture.GenTextTexture(string.Join("\n", lines), font,
            (int)Math.Ceiling(width) + 2 * background.HorPadding + 2,
            height + 2 * background.VerPadding + 2, background);
    }
}
