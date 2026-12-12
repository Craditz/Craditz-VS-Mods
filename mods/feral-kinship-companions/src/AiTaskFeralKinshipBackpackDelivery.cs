#nullable enable

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipBackpackDelivery : AiTaskBase
{
    private const int PathSearchDepth = 5000;
    private readonly float moveSpeed;
    private readonly CompanionNavigation navigation;
    private readonly CompanionHomeDeparture departure;
    private FeralKinshipCompanionSystem? system;
    private Vec3d? target;
    private bool stopped;
    private string phaseAtStart = string.Empty;
    private long nextAttemptAtMs;

    public AiTaskFeralKinshipBackpackDelivery(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        moveSpeed = taskConfig["movespeed"].AsFloat(0.045f);
        navigation = new CompanionNavigation(entity, pathTraverser);
        departure = new CompanionHomeDeparture(entity, navigation, TryFinishDeparture, OnFailed);
    }

    public override bool ShouldExecute()
    {
        if (entity.World.ElapsedMilliseconds < nextAttemptAtMs
            || !FeralKinshipCompanionSystem.IsBackpackDeliveryActive(entity)
            || FeralKinshipCompanionSystem.IsFoxIncapacitated(entity)) return false;
        system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
        string phase = entity.WatchedAttributes.GetString(FeralKinshipCompanionSystem.BackpackDeliveryPhaseKey);
        if (system.TryResolveBackpackDeliveryTarget(entity, out target) && target != null) return true;
        if (FeralKinshipCompanionSystem.IsSupplySearch(phase) || phase == FeralKinshipCompanionSystem.SupplyWalkBack)
        {
            nextAttemptAtMs = entity.World.ElapsedMilliseconds + 500;
            return false;
        }
        return FeralKinshipCompanionSystem.IsBackpackDeliveryActive(entity);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        stopped = false;
        phaseAtStart = entity.WatchedAttributes.GetString(
            FeralKinshipCompanionSystem.BackpackDeliveryPhaseKey,
            string.Empty);
        if (target == null)
        {
            entity.Controls.StopAllMovement();
            entity.Pos.Motion.Set(0, 0, 0);
            return;
        }
        if (phaseAtStart == "home"
            && departure.TryStart(target, moveSpeed, system?.PreferSupplyDepartureHandoff(entity) == true)) return;
        if (!navigation.Start(
                target,
                moveSpeed,
                phaseAtStart == FeralKinshipCompanionSystem.SupplyWalkBack ? 2f
                    : FeralKinshipCompanionSystem.IsSupplySearch(phaseAtStart) ? 0.8f
                    : FeralKinshipCompanionSystem.GetCompanionArrivalRadius(entity),
                OnArrived,
                OnFailed,
                PathSearchDepth,
                FeralKinshipCompanionSystem.IsSupplySearch(phaseAtStart)
                    ? CompanionNavigationTargetKind.StorageApproach : CompanionNavigationTargetKind.Position,
                6,
                adaptiveSearch: true))
        {
            if (!stopped) OnFailed();
        }
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (stopped
            || !FeralKinshipCompanionSystem.IsBackpackDeliveryActive(entity)
            || !string.Equals(
                phaseAtStart,
                entity.WatchedAttributes.GetString(
                    FeralKinshipCompanionSystem.BackpackDeliveryPhaseKey,
                    string.Empty),
                System.StringComparison.Ordinal)) return false;
        if (target == null)
        {
            entity.Controls.StopAllMovement();
            entity.Pos.Motion.Set(0, 0, 0);
            return true;
        }
        if (departure.Active) return departure.Tick();
        navigation.Tick();
        return navigation.IsRunning;
    }

    public override void FinishExecute(bool cancelled)
    {
        departure.Reset();
        navigation.Cancel();
        target = null;
        base.FinishExecute(cancelled);
    }

    private bool TryFinishDeparture() => system?.TryFinishBackpackHomeDeparture(entity) == true;

    private void OnArrived()
    {
        stopped = true;
        system?.OnBackpackDeliveryArrived(entity);
    }

    private void OnFailed()
    {
        stopped = true;
        nextAttemptAtMs = entity.World.ElapsedMilliseconds + 1200;
        system?.OnBackpackDeliveryRouteFailed(entity);
    }
}
