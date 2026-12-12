#nullable enable
using Vintagestory.API.Common.Entities;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private string RecoveryPackActionBlocker(FoxPackRecordV2 record, Entity? body = null)
    {
        if (pendingFullRebuilds.Contains(record.FoxId)
            || pendingRecoveryChecks.Contains(record.FoxId)
            || pendingRecoveryBatches.Contains(record.OwnerUid))
            return "A recovery or rebuild is currently running. Wait for it to finish.";
        string reason = CompanionRecoveryActivity.Blocker(record);
        if (reason.Length != 0) return reason;
        if (body != null && record.EmergencyBody is { Phase: "Ready" } authority
            && !AuthorityMatches(record, authority, body))
            return "This body is not the recovered companion's selected active generation.";
        return string.Empty;
    }
}
