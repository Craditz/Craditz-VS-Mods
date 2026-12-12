#nullable enable

using System;
using System.Collections.Generic;
using Cairo;
using SkiaSharp;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace FeralKinshipCompanions;

internal readonly record struct JournalRect(double X, double Y, double Width, double Height)
{
    internal bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
    internal void Clip(Context ctx)
    {
        ctx.Rectangle(X, Y, Width, Height);
        ctx.Clip();
    }
}

internal sealed class CompanionJournalArt(ICoreClientAPI api) : IDisposable
{
    private readonly Dictionary<string, ImageSurface?> images = new(StringComparer.Ordinal);
    internal bool Draw(Context context, string name, double x, double y, double size)
    {
        if (!images.TryGetValue(name, out var image))
        {
            var asset = api.Assets.TryGet(new AssetLocation("feralkinshipcompanions", $"textures/gui/journal/{name}.png"));
            image = asset == null ? null : LoadSurface(asset.Data);
            images[name] = image;
        }
        if (image == null) return false;
        context.Save();
        context.Translate(x, y);
        context.Scale(size / Math.Max(1, image.Width), size / Math.Max(1, image.Height));
        context.SetSourceSurface(image, 0, 0);
        context.Paint();
        context.Restore();
        return true;
    }

    private static ImageSurface? LoadSurface(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        using var pixels = bitmap?.PeekPixels();
        if (pixels == null) return null;

        var surface = new ImageSurface(Format.Argb32, pixels.Width, pixels.Height);
        // Cairo composites premultiplied colors. A straight-alpha bitmap can
        // carry white RGB in fully transparent pixels, which shows as a matte.
        var info = new SKImageInfo(pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        if (!pixels.ReadPixels(info, surface.DataPtr, surface.Stride))
        {
            surface.Dispose();
            return null;
        }

        surface.MarkDirty();
        return surface;
    }

    public void Dispose()
    {
        foreach (var image in images.Values) image?.Dispose();
        images.Clear();
    }
}

internal static class CompanionJournalUi
{
    // The journal is a centered window. At smaller sizes the visual canvas and
    // its mouse coordinates scale together, with space for the native title bar.
    internal static (double Width, double Height) Fit(ICoreClientAPI api, double width, double height)
    {
        double gui = Math.Max(.25, RuntimeEnv.GUIScale);
        double frameWidth = api.Render.FrameWidth, frameHeight = api.Render.FrameHeight;
        if (frameWidth < 1 || frameHeight < 1) return (width, height);
        double factor = Math.Min(1, Math.Min((Math.Min(frameWidth, 1178) - 38) / (width * gui),
            (Math.Min(frameHeight, 1018) - 64) / (height * gui)));
        return (width * Math.Max(.1, factor), height * Math.Max(.1, factor));
    }

    internal static void Text(Context ctx, string text, double x, double y, double width,
        double size, double[] color, bool title = false)
    {
        if (string.IsNullOrWhiteSpace(text) || width <= 0) return;
        ctx.Save();
        ctx.SelectFontFace(title ? "serif" : "sans-serif", FontSlant.Normal, title ? FontWeight.Bold : FontWeight.Normal);
        ctx.SetFontSize(size * FeralKinshipCompanionUiSettings.TextScale);
        text = text.Replace('\r', ' ').Replace('\n', ' ');
        if (ctx.TextExtents(text).XAdvance > width)
        {
            int end = text.Length;
            while (end > 0 && ctx.TextExtents(text[..end] + "…").XAdvance > width) end--;
            text = end == 0 ? "" : text[..end].TrimEnd() + "…";
        }
        ctx.SetSourceRGBA(color[0], color[1], color[2], color[3]);
        ctx.MoveTo(x, y);
        ctx.ShowText(text);
        ctx.Restore();
    }

    internal static void Tab(Context ctx, CompanionJournalArt art, JournalRect bounds,
        string icon, string label, bool selected, bool hovered = false)
    {
        FoxGuiTheme.DrawTabSurface(ctx, bounds.X, bounds.Y, bounds.Width, bounds.Height, selected, hovered, FoxGuiTheme.Accent);
        bool hasIcon = art.Draw(ctx, icon, bounds.X + 9, bounds.Y + (bounds.Height - 23) / 2, 23);
        double padding = hasIcon ? 39 : 11;
        Text(ctx, label, bounds.X + padding, bounds.Y + bounds.Height / 2 + 5, bounds.Width - padding - 7,
            16, selected ? FoxGuiTheme.Accent : FoxGuiTheme.Text);
    }

    internal static void Panel(Context ctx, JournalRect box, bool selected = false) =>
        FoxGuiTheme.DrawPanel(ctx, box.X, box.Y, box.Width, box.Height, selected);

    internal static void Scrollbar(Context ctx, JournalRect view, double content, double offset)
    {
        if (content <= view.Height || view.Height <= 0) return;
        double height = Math.Max(25, view.Height * view.Height / content);
        double y = view.Y + Math.Clamp(offset / (content - view.Height), 0, 1) * (view.Height - height);
        void Fill(double top, double h, double[] color)
        {
            ctx.SetSourceRGBA(color[0], color[1], color[2], color[3]);
            ctx.Rectangle(view.X + view.Width - 6, top, 5, h);
            ctx.Fill();
        }
        Fill(view.Y, view.Height, FoxGuiTheme.ScrollTrack);
        Fill(y, height, FoxGuiTheme.ScrollThumb);
    }
}

internal sealed class CompanionJournalSearch
{
    private const int MaxLength = 80;
    internal string Text { get; private set; } = string.Empty;
    internal bool Editing { get; private set; }
    private int cursor;
    private bool allSelected;

    internal void Restore(string? value)
    {
        Text = value ?? string.Empty;
        cursor = Text.Length;
        Editing = false;
        allSelected = false;
    }

    private static JournalRect ClearButton(JournalRect bounds) => new(bounds.X + bounds.Width - 35, bounds.Y + 5, 29, bounds.Height - 10);

    internal bool Click(JournalRect bounds, double x, double y)
    {
        Editing = bounds.Contains(x, y);
        allSelected = false;
        if (Editing)
        {
            if (Text.Length > 0 && ClearButton(bounds).Contains(x, y)) RestoreSelected(string.Empty);
            else cursor = Text.Length;
        }
        return Editing;
    }

    internal void Blur()
    {
        Editing = false;
        allSelected = false;
    }

    internal bool KeyDown(ICoreClientAPI api, KeyEvent e)
    {
        if (!Editing) return false;
        switch ((GlKeys)e.KeyCode)
        {
            case GlKeys.Escape:
            case GlKeys.Enter:
            case GlKeys.Tab:
                Blur();
                break;
            case GlKeys.Left:
                cursor = Math.Max(0, cursor - 1);
                allSelected = false;
                break;
            case GlKeys.Right:
                cursor = Math.Min(Text.Length, cursor + 1);
                allSelected = false;
                break;
            case GlKeys.Home:
                cursor = 0;
                allSelected = false;
                break;
            case GlKeys.End:
                cursor = Text.Length;
                allSelected = false;
                break;
            case GlKeys.BackSpace:
                if (allSelected) RestoreSelected(string.Empty);
                else if (cursor > 0) Text = Text.Remove(--cursor, 1);
                break;
            case GlKeys.Delete:
                if (allSelected) RestoreSelected(string.Empty);
                else if (cursor < Text.Length) Text = Text.Remove(cursor, 1);
                break;
            case GlKeys.A when e.CtrlPressed:
                allSelected = true;
                break;
            case GlKeys.V when e.CtrlPressed:
                Insert(api.Forms.GetClipboardText() ?? string.Empty);
                break;
            case GlKeys.C when e.CtrlPressed:
                api.Forms.SetClipboardText(Text);
                break;
            case GlKeys.X when e.CtrlPressed:
                api.Forms.SetClipboardText(Text);
                RestoreSelected(string.Empty);
                break;
            default:
                // Text arrives through KeyPress. Stop the matching keydown
                // from opening Inventory or changing the active hotbar slot.
                GlKeys key = (GlKeys)e.KeyCode;
                if (!e.CtrlPressed && !e.AltPressed &&
                    (key is >= GlKeys.A and <= GlKeys.Z or >= GlKeys.Number0 and <= GlKeys.Number9
                        or GlKeys.Space or GlKeys.Period or GlKeys.Comma or GlKeys.Minus))
                    e.Handled = true;
                return false;
        }
        e.Handled = true;
        return true;
    }

    internal bool KeyPress(KeyEvent e)
    {
        if (!Editing || e.CtrlPressed || e.AltPressed || char.IsControl(e.KeyChar) || char.IsSurrogate(e.KeyChar)) return false;
        Insert(e.KeyChar.ToString());
        e.Handled = true;
        return true;
    }

    private void RestoreSelected(string value)
    {
        Text = value;
        cursor = value.Length;
        allSelected = false;
    }

    private void Insert(string value)
    {
        if (allSelected) RestoreSelected(string.Empty);
        foreach (char c in value)
        {
            if (Text.Length >= MaxLength) break;
            if (!char.IsControl(c) && !char.IsSurrogate(c)) Text = Text.Insert(cursor++, c.ToString());
        }
    }

    internal void Draw(Context ctx, JournalRect r, string placeholder)
    {
        CompanionJournalUi.Panel(ctx, r, Editing);
        string text = !Editing && Text.Length == 0 ? placeholder :
            Editing && !allSelected ? Text.Insert(cursor, "▏") : Text;
        ctx.Save();
        r.Clip(ctx);
        CompanionJournalUi.Text(ctx, text, r.X + 12, r.Y + r.Height / 2 + 5,
            r.Width - (Text.Length > 0 ? 54 : 22), 15, Text.Length != 0 || Editing ? FoxGuiTheme.Text : FoxGuiTheme.Muted);
        if (Text.Length > 0)
        {
            JournalRect clear = ClearButton(r);
            FoxGuiTheme.DrawButtonSurface(ctx, clear.X, clear.Y, clear.Width, clear.Height, true);
            CompanionJournalUi.Text(ctx, "×", clear.X + 8, clear.Y + clear.Height / 2 + 6, 18, 17, FoxGuiTheme.Text);
        }
        ctx.Restore();
    }
}
