#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

internal sealed class PackLedgerOverlayRenderer(ICoreClientAPI api) : IRenderer
{
    private const int MaxVisibleLabels = 12;
    private const int SnapshotLifetimeMs = 2250;
    private const int VisibilityLifetimeMs = 125;
    private readonly Dictionary<string, LoadedTexture> labels = new(StringComparer.Ordinal);
    private readonly Dictionary<BlockPos, (long Expires, bool Visible)> visibility = new();
    private readonly List<LabelBounds> drawn = new(MaxVisibleLabels);
    private readonly List<ProjectedMarker> projectedMarkers = new(FeralKinshipCompanionSystem.LedgerOverlayMarkerLimit);
    private IReadOnlyList<LedgerOverlayMarker> markers = Array.Empty<LedgerOverlayMarker>();
    private long receivedAt;
    private int themeRevision = -1;

    public double RenderOrder => 0.56;
    public int RenderRange => FeralKinshipCompanionSystem.LedgerOverlayRange;

    private readonly record struct LabelBounds(float Left, float Top, float Width, float Height)
    {
        internal bool Overlaps(LabelBounds other) => Left < other.Left + other.Width + 3 && Left + Width + 3 > other.Left
            && Top < other.Top + other.Height + 3 && Top + Height + 3 > other.Top;
    }

    private readonly record struct ProjectedMarker(LedgerOverlayMarker Marker, BlockPos Pos, Vec3d Center, Vec3d Screen, double CrosshairDistance);

    internal void Apply(LedgerOverlaySnapshot snapshot)
    {
        markers = snapshot.Markers.Take(FeralKinshipCompanionSystem.LedgerOverlayMarkerLimit).ToArray();
        receivedAt = api.ElapsedMilliseconds;
        visibility.Clear();
        var current = new HashSet<string>(markers.Select(marker => marker.Label), StringComparer.Ordinal);
        foreach (string text in labels.Keys.Where(text => !current.Contains(text)).ToArray())
        {
            labels[text].Dispose();
            labels.Remove(text);
        }
    }

    internal void Clear()
    {
        markers = Array.Empty<LedgerOverlayMarker>();
        visibility.Clear();
        drawn.Clear();
        projectedMarkers.Clear();
        ReleaseLabels();
    }

    public void Dispose() => Clear();

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        var player = api.World.Player;
        long now = api.ElapsedMilliseconds;
        if (stage != EnumRenderStage.Ortho || api.HideGuis || markers.Count == 0 || now - receivedAt > SnapshotLifetimeMs
            || player?.Entity is not { Alive: true } entity || !FeralKinshipCompanionSystem.HoldingPackLedger(player)) return;
        int width = api.Render.FrameWidth, height = api.Render.FrameHeight;
        if (width < 1 || height < 1) return;
        if (themeRevision != FoxGuiTheme.ThemeRevision)
        {
            themeRevision = FoxGuiTheme.ThemeRevision;
            ReleaseLabels();
        }

        drawn.Clear();
        projectedMarkers.Clear();
        Vec3d eyes = entity.Pos.XYZ.Add(entity.LocalEyePos);
        foreach (var marker in markers)
        {
            if (marker.Dimension != entity.Pos.Dimension) continue;
            var pos = marker.Position;
            Vec3d center = pos.ToVec3d().Add(.5, .5, .5);
            if (entity.Pos.SquareDistanceTo(center) > RenderRange * RenderRange) continue;
            var projected = MatrixToolsd.Project(center.AddCopy(0, .59, 0), api.Render.PerspectiveProjectionMat,
                api.Render.PerspectiveViewMat, width, height);
            if (projected.Z < 0 || !(projected.X >= 0 && projected.X <= width && projected.Y >= 0 && projected.Y <= height)
                || api.World.BlockAccessor.GetChunkAtBlockPos(pos) == null
                || api.World.BlockAccessor.GetBlock(pos).Id != marker.BlockId) continue;
            double dx = projected.X - width / 2d, dy = projected.Y - height / 2d;
            projectedMarkers.Add(new ProjectedMarker(marker, pos, center, projected, dx * dx + dy * dy));
        }

        // When labels overlap, looking toward a block makes its label win.
        projectedMarkers.Sort(static (a, b) => a.CrosshairDistance.CompareTo(b.CrosshairDistance));
        foreach (var projected in projectedMarkers)
        {
            if (!CanSeeBlock(projected.Pos, eyes, projected.Center, now)) continue;
            DrawLabel(projected.Marker, projected.Screen, width, height);
            if (drawn.Count >= MaxVisibleLabels) break;
        }
    }

    private bool CanSeeBlock(BlockPos pos, Vec3d eyes, Vec3d center, long now)
    {
        if (visibility.TryGetValue(pos, out var sample) && now < sample.Expires) return sample.Visible;
        BlockSelection? hit = null;
        EntitySelection? ignored = null;
        api.World.RayTraceForSelection(eyes, center, ref hit, ref ignored, efilter: _ => false);
        bool visible = hit?.Position == null || hit.Position.Equals(pos);
        visibility[pos] = (now + VisibilityLifetimeMs, visible);
        return visible;
    }

    private void DrawLabel(LedgerOverlayMarker marker, Vec3d projected, int width, int height)
    {
        LoadedTexture texture = GetLabel(marker.Label);
        var bounds = new LabelBounds((float)projected.X - texture.Width / 2f, height - (float)projected.Y - texture.Height,
            texture.Width, texture.Height);
        if (bounds.Left < 0 || bounds.Top < 0 || bounds.Left + bounds.Width > width
            || drawn.Any(other => bounds.Overlaps(other))) return;
        api.Render.Render2DTexture(texture.TextureId, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 101f);
        drawn.Add(bounds);
    }

    private LoadedTexture GetLabel(string text)
    {
        if (labels.TryGetValue(text, out var label)) return label;
        label = CompanionHudLabel.Create(api, text, 310);
        labels.Add(text, label);
        return label;
    }

    private void ReleaseLabels()
    {
        foreach (var texture in labels.Values) texture.Dispose();
        labels.Clear();
    }
}
