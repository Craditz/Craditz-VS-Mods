#nullable enable
using System.Linq;

namespace FeralKinshipCompanions;

/// <summary>Retained backup/escrow is history, not a running recovery job.</summary>
internal static class CompanionRecoveryActivity
{
    internal static string Blocker(FoxPackRecordV2 record)
    {
        // Older generations can retain interrupted journals after a later force
        // reconstruction supersedes them. The selected/latest operation governs.
        var current = record.EmergencyRebuilds.LastOrDefault();
        if (current != null && current.Stage is not ("Rebuilt" or "Undone" or "ForceFailed"))
            return "Recovery is still in progress (" + current.Stage + "). Wait for it to finish.";
        if (record.EmergencyBody is { } authority)
        {
            if (authority.Phase != "Ready")
                return "Recovery is still selecting or publishing this companion's active body (" + authority.Phase + ").";
            if (authority.NativeId <= 0 || authority.NativeId != record.EntityId)
                return "The recovered companion's active body and saved identity do not yet agree.";
        }
        return string.Empty;
    }
}
