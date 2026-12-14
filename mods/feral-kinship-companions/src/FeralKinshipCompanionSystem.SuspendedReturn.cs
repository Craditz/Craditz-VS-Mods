#nullable enable
using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using System.Threading;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public partial class FeralKinshipCompanionSystem
{
    // A saved ledger can be newer than its native chunk. Only repair an absent
    // first-trip snapshot. A partial receipt or a different trip is evidence
    // of another state, never permission to rewrite it.
    private bool TryResumeMissingHealthyReturn(Entity e, FoxPackRecordV2 r, string outcome)
    {
        if (serverApi == null || packRepository?.Loaded != true || outcome != "Returned healthy"
            || r.PendingReturnStatus != outcome || r.PendingReturnAtUtcMs <= 0
            || r.Status is not ("Returning" or "Awaiting safe return") || r.RetainedPhase != "Suspended"
            || !Guid.TryParseExact(r.RetainedTrip, "N", out var trip) || trip == Guid.Empty
            || !string.IsNullOrEmpty(r.RetainedOutcome) || !string.IsNullOrEmpty(r.RetainedLegacyAuthority)
            || r.CompletionProof != null || r.ReturnTransit is not { } j
            || j.Trip != r.RetainedTrip || j.NativeId != r.EntityId || j.Outcome != outcome
            || j.OutcomePrepared || j.Attempts != 0 || j.LastAttemptUtcMs != 0 || j.WasMortallyWounded
            || j.OutcomeHours != 0 || !string.IsNullOrEmpty(j.Destination)
            || !string.IsNullOrEmpty(r.PendingDepartureStatus) || r.PendingDepartureAtUtcMs != 0
            || r.PendingDepartureDeadlineUtcMs != 0 || r.PendingDepartureMoment
            || r.Archived || r.MissingContentArchive?.Active == true || !r.DurableStateInitialized
            || r.HealthState != 0 || !(r.CurrentHealth > 0) || !float.IsFinite(r.CurrentHealth)
            || r.IsJuvenile || r.PregnancyActive || r.BackpackDeliveryActive
            || r.SaveMigration?.State is "Prepared" or "ManualNeeded"
            || r.EmergencyBody != null || EmergencyPending(LastEmergency(r))
            || r.MissingRecoveryState == "Prepared" || pendingFullRebuilds.Contains(r.FoxId)
            || returnAttempts.ContainsKey(r.FoxId) || packRepository.IsPermanentlyDeleted(r.FoxId)
            || e.EntityId != r.EntityId || e.Code?.Domain != "feralkinship" || e.Code.ToString() != r.EntityCode
            || string.IsNullOrEmpty(r.OwnerUid) || !IsOwner(e, r.OwnerUid) || !IsTamedFox(e)
            || e.Teleporting || e.State == EnumEntityState.Despawned || IsAnimalCourierActive(e)
            || GetDomesticationStatus(e) is not { } s || s.GetString(FoxIdKey) != r.FoxId
            || s.GetBool(ExpeditionAwayKey) || s.GetBool(JuvenileKey) || s.GetBool(GrowthInProgressKey)
            || e.WatchedAttributes.GetInt("healthState") != 0
            || e.GetBehavior<EntityBehaviorMortallyWoundable>()?.HealthState == EnumEntityHealthState.MortallyWounded
            || !RetainedNativeSuspension.MissingReturnReceipt(e)
            || !RetainedNativeSuspension.Qualified(e, out _) || !RetainedNativeSuspension.LegacyClockSafe(e, out _)
            || !CanHydrateRetainedProgress(e, r)) return false;

        var a = CaptureExpeditionPresentationAuthority();
        if (a == null || a.Assigned.Contains(r.FoxId) || a.Conflicts.Contains(r.FoxId)
            || a.NativeConflicts.Contains(r.EntityId) || !ReferenceEquals(a.Records.GetValueOrDefault(r.FoxId), r)
            || !ReferenceEquals(a.NativeBodies.GetValueOrDefault(r.FoxId), e)
            || !ReferenceEquals(FindArchiveOriginal(r, out _), e) || !RetainedCanonicalAdmission(e)
            || !RetainedNativeSuspension.TryRecaptureReturn(e, r)) return false;

        // Use the normal, absolute XP projection and the existing safe placement
        // transaction. Never call expedition resolution or issue another reward.
        SetFoxAwayFromWorld(e, true);
        CheckpointTripChunk(e);
        packRepository.Save();
        serverApi.Logger.Notification("[FeralKinshipCompanions] Recovered missing suspension snapshot for original native {0}. Continuing verified return.", e.EntityId);
        return true;
    }

    private static void CheckpointTripChunk(Entity e)
    {
        // MarkPathDirty alone synchronizes attributes. Also schedule the native
        // chunk for storage when its expedition state changes.
        var chunk = e.World.BlockAccessor.GetChunkAtBlockPos(e.Pos.AsBlockPos);
        if (chunk != null && !chunk.Disposed) chunk.MarkModified();
    }
}

internal static partial class RetainedNativeSuspension
{
    internal const string TripMismatch = "Expedition status authority mismatch";
    internal static bool MissingReturnReceipt(Entity e)
    {
        var m = Marker(e);
        if (m == null) return !e.WatchedAttributes.HasAttribute(Key);
        return m.Count == 2 && m.GetString("phase") == "Hold"
            && m.GetString("reason") is TripMismatch or "Legacy Away native/ledger identity or living original cannot be verified";
    }

    internal static bool TryRecaptureReturn(Entity e, FoxPackRecordV2 r)
    {
        var gate = gates.GetValue(e, _ => new());
        lock (gate.Sync)
        {
            if (gate.Migrating || gate.Completing || gate.TeleportPending || !MissingReturnReceipt(e)) return false;
            var m = new TreeAttribute();
            m.SetLong("nativeId", e.EntityId);
            m.SetString("owner", r.OwnerUid);
            m.SetString("companionId", r.FoxId);
            m.SetString("trip", r.RetainedTrip);
            m.SetString("code", r.EntityCode);
            m.SetString("phase", "Suspended");
            // The historic departure time is unknown. Freeze only from now,
            // retaining native data and the social behavior's original boxes.
            m.SetDouble("capturedHours", e.World.Calendar.TotalHours);
            CaptureBoxes(e, m);
            CaptureClocks(e, m);
            m.SetBool("captured", true);
            if (!ValidSnapshot(m)) return false;
            Volatile.Write(ref gate.Blocked, 1);
            gate.ProgressHydrated = gate.Admitted = false;
            e.WatchedAttributes.SetAttribute(Key, m);
            Dirty(e);
            return true;
        }
    }
}
