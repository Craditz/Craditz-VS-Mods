#nullable enable

using System;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipEggCollection : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private FeralKinshipCompanionSystem System => entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
    private CompanionEggJob? job;
    private long nextScan;
    private long collectAt;
    private bool failed;

    public AiTaskFeralKinshipEggCollection(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig) => navigation = new CompanionNavigation(entity, pathTraverser);

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = 1.3635f;
        priorityForCancel = 1.3635f;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextScan) return false;
        nextScan = now + 2100 + rand.Next(500);
        return !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            && System.TryPlanEggCollection(entity, out job);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        failed = job == null || !System.ReserveEggNest(entity, job);
        collectAt = 0;
        if (failed || job == null) return;
        navigation.Start(job.Approach, .022f, .5f, Arrive, Unreachable, 2400,
            CompanionNavigationTargetKind.StorageApproach, adaptiveSearch: true, resumableSearch: true);
    }

    private void Unreachable()
    {
        failed = true;
        System.MarkNaturalCleanupTargetFailed(entity, job?.Position, "henbox path failed");
    }

    private void Arrive()
    {
        if (job == null || collectAt != 0) return;
        var pos = job.Position;
        entity.Pos.Yaw = (float)Math.Atan2(pos.X + .5 - entity.Pos.X, pos.Z + .5 - entity.Pos.Z);
        collectAt = entity.World.ElapsedMilliseconds + 750;
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (failed || job == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            || !System.CanCollectEggs(entity, job)) return false;
        if (collectAt == 0)
        {
            if (navigation.IsAtValidatedDestination) Arrive();
            else navigation.Tick();
            return !failed && (collectAt != 0 || navigation.IsRunning);
        }
        if (entity.World.ElapsedMilliseconds < collectAt) return true;
        System.TryCollectEggs(entity, job);
        return false;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        System.ReleaseNaturalCleanupTarget(entity, job?.Position);
        job = null;
        nextScan = entity.World.ElapsedMilliseconds + (failed ? 8000 : 2500);
        base.FinishExecute(cancelled);
    }
}
