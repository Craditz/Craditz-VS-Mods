#nullable disable
using System;
using Cairo;

namespace FeralKinshipCompanions;

internal sealed partial class GuiElementFeralKinshipFoxPackSurface
{
    private const double ActiveTimerTop = MissionPanelTop + 324;
    private const double ActiveTimerViewportHeight = 222;
    private double ActiveTimerRowHeight => 74 * Math.Max(1, FeralKinshipCompanionUiSettings.TextScale);

    private double GetDisplayedExpeditionElapsedHours(FoxActiveExpeditionPacket expedition)
        => ExpeditionElapsedTime.Hours(expedition.CompletesTotalHours > 0,
            api.World.Calendar.TotalHours, expedition.StartedTotalHours, expedition.ElapsedSeconds,
            Math.Max(0, api.ElapsedMilliseconds - expeditionSnapshotReceivedMs) / 1000d);

    private void DrawActiveExpeditionTimers(Context ctx, FoxPackStatePacket current)
    {
        var parties = GetActiveExpeditions(current);
        double scale = Math.Max(1, FeralKinshipCompanionUiSettings.TextScale);
        DrawText(ctx, CompanionLang.Get("ui-parties-away"), 32, MissionPanelTop + 310, 15, TextGold);
        ctx.Save();
        ctx.Rectangle(32, ActiveTimerTop, 192, ActiveTimerViewportHeight);
        ctx.Clip();
        for (int i = 0; i < parties.Count; i++)
        {
            var party = parties[i];
            double y = ActiveTimerTop + i * ActiveTimerRowHeight - activeExpeditionScrollOffset;
            if (y + ActiveTimerRowHeight < ActiveTimerTop || y > ActiveTimerTop + ActiveTimerViewportHeight) continue;
            DrawText(ctx, CompanionLang.Get("ui-party-timer-title", Trim(ExpeditionName(party.Type), 18), party.SelectedFoxIds.Count),
                32, y + 17 * scale, 12, TextWhite);
            DrawText(ctx, CompanionLang.Get(party.CompletesTotalHours > 0 ? "ui-party-away-game" : "ui-party-away-real",
                ExpeditionElapsedTime.FormatHours(GetDisplayedExpeditionElapsedHours(party))), 32, y + 36 * scale, 11, TextGold);
            DrawText(ctx, party.RunningLate ? CompanionLang.Get("ui-party-running-late")
                : CompanionLang.Get("ui-party-time-remaining", FormatExpeditionHours(GetDisplayedExpeditionRemainingHours(party))),
                32, y + 55 * scale, 11, party.RunningLate ? TextGold : TextMuted);
        }
        ctx.Restore();
        if (parties.Count * ActiveTimerRowHeight > ActiveTimerViewportHeight)
            DrawScrollbar(ctx, 224, ActiveTimerTop, parties.Count * ActiveTimerRowHeight,
                activeExpeditionScrollOffset, ActiveTimerViewportHeight);
    }
}
