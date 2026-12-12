#nullable enable
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipFieldWork : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private FieldJob? job;
    private WorkCampJob? campJob;
    private int campStop;
    private bool carrying, done, arrived, performed, reserved;
    private long nextScan;
    private float workTime;

    public AiTaskFeralKinshipFieldWork(EntityAgent entity, JsonObject config, JsonObject aiConfig)
        : base(entity, config, aiConfig) => navigation = new CompanionNavigation(entity, pathTraverser);

    private FeralKinshipCompanionSystem System => entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = 1.41f;
        priorityForCancel = 1.41f;
        MinCooldownMs = MaxCooldownMs = 0;
    }

    internal bool IsWorkCrewProducing => reserved && job != null && !done;

    public override bool ShouldExecute()
    {
        if (entity.World.ElapsedMilliseconds < nextScan) return false;
        nextScan = entity.World.ElapsedMilliseconds + 700 + rand.Next(700);
        if (FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)) return false;
        if (System.TryPlanWorkCampJob(entity, out campJob)) { job = null; return true; }
        return System.TryPlanFieldJob(entity, out job);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        done = performed = false;
        workTime = 0;
        if (campJob != null)
        {
            reserved = System.ReserveWorkCampJob(entity, campJob);
            if (!reserved) { done = true; return; }
            campStop = 0;
            Navigate(campJob.SupplyStops.Length > 0 ? campJob.SupplyStops[0] : campJob.Approach);
            return;
        }
        reserved = job != null && System.ReserveFieldJob(entity, job);
        if (!reserved) { done = true; return; }
        carrying = job!.Supply == null;
        if (job.Kind is FieldWorkKind.Water or FieldWorkKind.Refill)
        {
            entity.WatchedAttributes.SetBool(FeralKinshipCompanionSystem.FieldCanKey, true);
            entity.WatchedAttributes.MarkPathDirty(FeralKinshipCompanionSystem.FieldCanKey);
        }
        Navigate(carrying ? job.Approach : job.Supply!.Approach);
    }

    private void Navigate(Vec3d target)
    {
        arrived = false;
        navigation.Start(target, .025f, .4f, () => arrived = true, () => done = true,
            3600, CompanionNavigationTargetKind.StorageApproach, adaptiveSearch: true, resumableSearch: true);
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (campJob != null) return ContinueCamp(dt);
        if (done || job == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            || !System.CanContinueFieldJob(entity, job)) return false;
        System.RenewFieldJob(job);
        if (!arrived && !navigation.IsAtValidatedDestination)
        {
            navigation.Tick();
            return !done && (arrived || navigation.IsRunning);
        }
        if (!carrying)
        {
            if (!System.TakeFieldSupply(entity, job)) return false;
            carrying = true;
            Navigate(job.Approach);
            return !done;
        }
        entity.Controls.StopAllMovement();
        workTime += dt;
        if (workTime < job.Seconds) return true;
        performed = System.RunFieldJob(entity, job);
        return false;
    }

    private bool ContinueCamp(float dt)
    {
        var work = campJob!;
        if (done || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            || !System.ContinueWorkCampJob(entity, work)) return false;
        if (!arrived && !navigation.IsAtValidatedDestination)
        {
            navigation.Tick();
            return !done && (arrived || navigation.IsRunning);
        }
        if (campStop < work.SupplyStops.Length)
        {
            campStop++;
            Navigate(campStop < work.SupplyStops.Length ? work.SupplyStops[campStop] : work.Approach);
            return !done;
        }
        entity.Controls.StopAllMovement();
        workTime += dt;
        if (workTime < (work.Step.Kind == WorkCampAction.Excavate ? 1.25f : .7f)) return true;
        performed = System.ApplyWorkCampJob(entity, work);
        return false;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        if (campJob != null && reserved) System.ReleaseWorkCampJob(entity, campJob, performed);
        if (job != null && reserved) System.ReleaseFieldJob(entity, job, !performed);
        if (entity.WatchedAttributes.GetBool(FeralKinshipCompanionSystem.FieldCanKey))
        {
            entity.WatchedAttributes.RemoveAttribute(FeralKinshipCompanionSystem.FieldCanKey);
            entity.WatchedAttributes.MarkPathDirty(FeralKinshipCompanionSystem.FieldCanKey);
        }
        reserved = false;
        job = null;
        campJob = null;
        base.FinishExecute(cancelled);
    }
}
