#nullable enable
using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private const long PriorityHomeWindowMs = 120_000;
    private const long PriorityCargoWindowMs = 30_000;
    private const long PriorityEscapeWindowMs = 15_000;
    private const string RoutineWorkCartReturnKey = "feralKinshipRoutineWorkCartReturn";
    private readonly HashSet<Entity> priorityActivationOwned = new();
    private readonly Dictionary<Entity, long> priorityCargoSince = new();
    private readonly Dictionary<Entity, long> priorityEscapeSince = new();

    private void MaintainPriorityCompanionActivation(Entity[] companions, long nowUtcMs)
    {
        foreach (Entity companion in companions)
        {
            if (!companion.Alive || companion.State == EnumEntityState.Despawned
                || !IsTamedFox(companion) || IsFoxAwayFromWorld(companion) || IsFoxIncapacitated(companion))
            {
                ForgetPriorityCompanionActivation(companion);
                continue;
            }

            // Evaluate the current order as a whole. An order that restores
            // Follow can hand off without releasing the flag in between.
            bool directed = HasPriorityCompanionOrder(companion);
            bool carrying = HasFoxStorageCargo(companion)
                || companion.WatchedAttributes.GetItemstack(QuarryCarryKey)?.StackSize > 0;
            bool escape = companion.Swimming && !IsFotsaAquatic(companion.Properties)
                && companion.WatchedAttributes.GetTreeAttribute("oxygen") is { } oxygen
                && !oxygen.GetBool("hasair")
                && oxygen.GetFloat("maxoxygen") > 0
                && oxygen.GetFloat("currentoxygen") < oxygen.GetFloat("maxoxygen") * .75f;
            bool finishCargo = WithinPriorityWindow(priorityCargoSince, companion, carrying, nowUtcMs, PriorityCargoWindowMs,
                start: companion.State == EnumEntityState.Active);
            bool finishEscape = WithinPriorityWindow(priorityEscapeSince, companion, escape, nowUtcMs, PriorityEscapeWindowMs,
                start: true);
            if (IsWhistleHoldActive(companion))
                SetPriorityCompanionActivation(companion, false);
            else
                SetPriorityCompanionActivation(companion, directed || finishCargo || finishEscape);
        }
    }

    private bool HasPriorityCompanionOrder(Entity companion)
    {
        if (IsAnimalCourierActive(companion))
            return CourierJob(companion) is { Active: true, Hidden: false,
                Stage: "depart" or "approach" or "waiting" or "return-depart" };

        if (IsBackpackDeliveryActive(companion))
            return companion.WatchedAttributes.GetString(BackpackDeliveryPhaseKey) switch
            {
                "home" or "unload" or SupplyLocalSearch or SupplyRemoteSearch or SupplyWalkBack => true,
                _ => false
            };

        if (HasFoxCommandedStorageJob(companion) || HasPendingExpeditionDeparture(companion)
            || GetDomesticationStatus(companion)?.GetBool(TargetedAttackActiveKey, false) == true)
            return true;

        string activity = GetCompanionActivityMode(companion);
        return activity switch
        {
            CompanionActivityMode.Follow => serverApi?.World.PlayerByUid(GetCompanionFollowPlayerUid(companion))
                is IServerPlayer { ConnectionState: EnumClientState.Playing, Entity: { Alive: true } target }
                && target.Pos.Dimension == companion.Pos.Dimension,
            CompanionActivityMode.ReturnHome => GetDomesticationStatus(companion)?.GetBool(RoutineWorkCartReturnKey) != true
                && GetCompanionActivityElapsedMs(companion) < PriorityHomeWindowMs,
            CompanionActivityMode.Rest => !HasCompanionRestArrival(companion)
                && GetCompanionActivityElapsedMs(companion) < PriorityHomeWindowMs,
            _ => false
        };
    }

    private static bool WithinPriorityWindow(Dictionary<Entity, long> started, Entity entity,
        bool inProgress, long now, long duration, bool start)
    {
        if (!inProgress)
        {
            started.Remove(entity);
            return false;
        }
        if (!started.TryGetValue(entity, out long since))
        {
            if (!start) return false;
            started.Add(entity, since = now);
        }
        return now - since < duration;
    }

    private void SetPriorityCompanionActivation(Entity entity, bool needed)
    {
        if (!needed)
        {
            if (priorityActivationOwned.Remove(entity)) entity.AlwaysActive = false;
            return;
        }

        if (!entity.AlwaysActive)
        {
            entity.AlwaysActive = true;
            priorityActivationOwned.Add(entity);
        }
        // Vintage Story preserves the existing state when AlwaysActive is set.
        // Match its normal transition when the order starts on an inactive body.
        if (entity.State == EnumEntityState.Inactive)
        {
            entity.State = EnumEntityState.Active;
            entity.OnStateChanged(EnumEntityState.Inactive);
        }
    }

    private void ForgetPriorityCompanionActivation(Entity entity)
    {
        SetPriorityCompanionActivation(entity, false);
        priorityCargoSince.Remove(entity);
        priorityEscapeSince.Remove(entity);
    }

    private void ResetPriorityCompanionActivation()
    {
        foreach (Entity entity in priorityActivationOwned) entity.AlwaysActive = false;
        priorityActivationOwned.Clear();
        priorityCargoSince.Clear();
        priorityEscapeSince.Clear();
    }

    internal bool IsPriorityActiveOffscreen(Entity entity)
        => priorityActivationOwned.Contains(entity) && entity.NearestPlayerDistance >= entity.SimulationRange;

    internal bool CanRunPriorityTask(EntityAgent entity, IAiTask task)
    {
        if (!IsPriorityActiveOffscreen(entity)) return true;

        // A priority order may finish carrying a stack, even when it woke the
        // animal offscreen. Fresh ambient production waits for a nearby player.
        return task switch
        {
            AiTaskFeralKinshipFollowMaster or AiTaskFeralKinshipCommandReturnHome
                or AiTaskFeralKinshipCommandRestApproach or AiTaskFeralKinshipCommandRest
                or AiTaskFeralKinshipBackpackDelivery or AiTaskAnimalCourier
                or AiTaskFeralKinshipExpeditionDepart or AiTaskFeralKinshipGetOutOfWater => true,
            AiTaskFeralKinshipCombatApproach or AiTaskFeralKinshipPetMeleeAttack =>
                GetDomesticationStatus(entity)?.GetBool(TargetedAttackActiveKey, false) == true,
            AiTaskFeralKinshipFetchDroppedItem => HasFoxStorageCargo(entity) || HasFoxCommandedStorageJob(entity),
            AiTaskFeralKinshipQuarry => entity.WatchedAttributes.GetItemstack(QuarryCarryKey)?.StackSize > 0,
            _ => false
        };
    }
}
