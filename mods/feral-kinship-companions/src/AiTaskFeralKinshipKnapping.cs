#nullable enable

using System;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipKnapping : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private CompanionKnappingProject? project;
    private Vec3d? approach;
    private long nextScan;
    private long strikeAt;
    private bool failed;

    public AiTaskFeralKinshipKnapping(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig) => navigation = new CompanionNavigation(entity, pathTraverser);

    private FeralKinshipCompanionSystem System => entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = 1.364f;
        priorityForCancel = 1.364f;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextScan) return false;
        nextScan = now + 850 + rand.Next(500);
        return !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            && System.TryPlanKnapping(entity, out project, out approach);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        failed = false;
        strikeAt = 0;
        if (approach == null) { failed = true; return; }
        navigation.Start(approach, .022f, .5f, Arrive, () => failed = true, 2400,
            CompanionNavigationTargetKind.StorageApproach, adaptiveSearch: true, resumableSearch: true);
    }

    private void Arrive()
    {
        if (strikeAt != 0 || project == null) return;
        var target = project.Position;
        entity.Pos.Yaw = (float)Math.Atan2(target.X + .5 - entity.Pos.X, target.Z + .5 - entity.Pos.Z);
        strikeAt = entity.World.ElapsedMilliseconds + 450;
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (failed || project == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            || !System.CanContinueKnapping(entity, project)) return false;

        if (strikeAt == 0)
        {
            if (navigation.IsAtValidatedDestination) Arrive();
            else navigation.Tick();
            return !failed && (strikeAt != 0 || navigation.IsRunning);
        }

        if (entity.World.ElapsedMilliseconds < strikeAt) return true;
        System.TryChipKnappingSurface(entity, project);
        return false;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        project = null;
        approach = null;
        nextScan = entity.World.ElapsedMilliseconds + 1800;
        base.FinishExecute(cancelled);
    }
}
