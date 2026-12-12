#nullable enable
using System;

namespace FeralKinshipCompanions;

internal static class CompanionExpeditionStatus
{
    // Accept text saved by the former UTF-8/Windows-1252 corrupted producer.
    // Checkpoint byte arrays/hashes are intentionally never rewritten.
    internal static string Normalize(string? value) => (value ?? string.Empty)
        .Replace("Away \u00e2\u20ac\u201d", "Away \u2014", StringComparison.Ordinal)
        .Replace("Leaving \u00e2\u20ac\u201d", "Leaving \u2014", StringComparison.Ordinal);

    internal static void NormalizeRecord(FoxPackRecordV2 record)
    {
        record.Status = Normalize(record.Status);
        record.PendingDepartureStatus = Normalize(record.PendingDepartureStatus);
        record.PendingReturnStatus = Normalize(record.PendingReturnStatus);
    }
}
