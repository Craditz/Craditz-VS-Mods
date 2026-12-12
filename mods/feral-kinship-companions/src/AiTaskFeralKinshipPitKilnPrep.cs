#nullable enable

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipPitKilnPrep : AiTaskBase
{
    private const float WorkPriority = 1.3636f;
    private enum Leg { Fetch, Deliver, Return }

    private readonly CompanionNavigation navigation;
    private FeralKinshipCompanionSystem System => entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
    private CompanionPitKilnJob? job;
    private Leg leg;
    private bool done;
    private long nextScan;

    public AiTaskFeralKinshipPitKilnPrep(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig) => navigation = new CompanionNavigation(entity, pathTraverser);

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = WorkPriority;
        priorityForCancel = WorkPriority;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextScan) return false;
        nextScan = now + 1100 + rand.Next(500);
        return !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            && System.TryPlanPitKilnPrep(entity, out job);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        done = job == null || !System.ReservePitKiln(entity, job);
        if (!done) Navigate(Leg.Fetch);
    }

    private void Navigate(Leg next)
    {
        leg = next;
        if (job == null) { done = true; return; }
        navigation.Start(next == Leg.Deliver ? job.KilnApproach : job.SourceApproach, .022f, .5f,
            Arrive, OnUnreachable, 2400, CompanionNavigationTargetKind.StorageApproach,
            adaptiveSearch: true, resumableSearch: true);
    }

    private void OnUnreachable()
    {
        if (leg != Leg.Return)
            System.MarkNaturalCleanupTargetFailed(entity, job?.Position, "pit kiln supply path failed");
        if (leg == Leg.Deliver) Navigate(Leg.Return);
        else done = true;
    }

    private void Arrive()
    {
        if (done || job == null) return;
        switch (leg)
        {
            case Leg.Fetch:
                if (!System.TryTakePitKilnSupplies(entity, job)) { done = true; return; }
                // Keep the delivery ahead of ambient cargo sorting until done.
                Priority = 1.401f;
                priorityForCancel = 1.401f;
                Navigate(Leg.Deliver);
                break;
            case Leg.Deliver:
                if (System.TryPlacePitKilnSupplies(entity, job)) done = true;
                else Navigate(Leg.Return);
                break;
            case Leg.Return:
                System.TryReturnPitKilnSupplies(entity, job);
                done = true;
                break;
        }
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (done || job == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)) return false;
        if (leg != Leg.Return && !System.CanContinuePitKilnPrep(entity, job))
        {
            if (leg == Leg.Fetch) return false;
            Navigate(Leg.Return);
        }
        if (navigation.IsAtValidatedDestination) Arrive();
        else navigation.Tick();
        return !done && navigation.IsRunning;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        System.ReleaseNaturalCleanupTarget(entity, job?.Position);
        job = null;
        done = true;
        Priority = WorkPriority;
        priorityForCancel = WorkPriority;
        nextScan = entity.World.ElapsedMilliseconds + 1800;
        base.FinishExecute(cancelled);
    }
}
