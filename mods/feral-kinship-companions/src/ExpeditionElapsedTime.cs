#nullable enable
using System;
using System.Globalization;

namespace FeralKinshipCompanions;

internal static class ExpeditionElapsedTime
{
    internal static double LegacySeconds(long startedUtcMs, long nowUtcMs) => startedUtcMs <= 0
        ? 0 : Math.Max(0, nowUtcMs / 1000d - startedUtcMs / 1000d);

    internal static double Hours(bool calendarTimed, double nowTotalHours, double startedTotalHours,
        double snapshotSeconds, double sinceSnapshotSeconds)
        => calendarTimed
            ? NonNegative(nowTotalHours - startedTotalHours)
            : NonNegative(NonNegative(snapshotSeconds) + NonNegative(sinceSnapshotSeconds)) / 3600d;

    private static double NonNegative(double value) => double.IsFinite(value) ? Math.Max(0, value) : 0;

    internal static string FormatHours(double hours)
    {
        // Elapsed time floors to completed minutes, including 0m at departure.
        long minutes = (long)Math.Floor(Math.Min(NonNegative(hours), 1e9) * 60 + 1e-7);
        long wholeHours = minutes / 60;
        return wholeHours == 0 ? minutes.ToString(CultureInfo.InvariantCulture) + "m"
            : wholeHours.ToString(CultureInfo.InvariantCulture) + "h"
                + (minutes % 60 == 0 ? "" : " " + (minutes % 60).ToString(CultureInfo.InvariantCulture) + "m");
    }
}
