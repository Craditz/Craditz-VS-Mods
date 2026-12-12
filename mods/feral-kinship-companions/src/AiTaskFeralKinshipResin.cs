#nullable enable

using System;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipResin : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private readonly FeralKinshipCompanionSystem system;
    private CompanionResinJob? job;
    private long nextScan;
    private long gatherAt;
    private bool failed;

    public AiTaskFeralKinshipResin(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        navigation = new CompanionNavigation(entity, pathTraverser);
        system = entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
    }

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = 1.3637f;
        priorityForCancel = 1.3637f;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextScan) return false;
        nextScan = now + 950 + rand.Next(450);
        return !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            && system.TryPlanResinHarvest(entity, out job);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        failed = false;
        gatherAt = 0;
        if (job == null || !system.ReserveResinLog(entity, job)) { failed = true; return; }
        navigation.Start(job.Approach, .022f, .5f, Arrive, OnUnreachable, 2400,
            CompanionNavigationTargetKind.StorageApproach, adaptiveSearch: true, resumableSearch: true);
    }

    private void OnUnreachable()
    {
        failed = true;
        system.MarkNaturalCleanupTargetFailed(entity, job?.Log, "resin path failed");
    }

    private void Arrive()
    {
        if (job == null || gatherAt != 0) return;
        var target = job.Log;
        entity.Pos.Yaw = (float)Math.Atan2(target.X + .5 - entity.Pos.X, target.Z + .5 - entity.Pos.Z);
        gatherAt = entity.World.ElapsedMilliseconds + 1000;
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (failed || job == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            || !system.CanHarvestResin(entity, job.Log)) return false;
        if (gatherAt == 0)
        {
            if (navigation.IsAtValidatedDestination) Arrive();
            else navigation.Tick();
            return !failed && (gatherAt != 0 || navigation.IsRunning);
        }

        if (entity.World.ElapsedMilliseconds < gatherAt) return true;
        system.TryHarvestResin(entity, job);
        return false;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        system.ReleaseNaturalCleanupTarget(entity, job?.Log);
        job = null;
        nextScan = entity.World.ElapsedMilliseconds + (failed ? 8000 : 3000);
        base.FinishExecute(cancelled);
    }
}
