#nullable enable

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed class AiTaskFeralKinshipClayForming : AiTaskBase
{
    private enum Leg { Fetch, Form, Return }

    private readonly CompanionNavigation navigation;
    private FeralKinshipCompanionSystem System => entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
    private CompanionClayJob? job;
    private Leg leg;
    private bool done;
    private long nextScan;

    public AiTaskFeralKinshipClayForming(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig) => navigation = new CompanionNavigation(entity, pathTraverser);

    protected override void SetDefaultValues()
    {
        base.SetDefaultValues();
        Priority = 1.3638f;
        priorityForCancel = 1.3638f;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextScan) return false;
        nextScan = now + 1000 + rand.Next(500);
        return !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)
            && System.TryPlanClayForming(entity, out job);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        done = false;
        Navigate(Leg.Fetch);
    }

    private void Navigate(Leg next)
    {
        leg = next;
        if (job == null) { done = true; return; }
        navigation.Start(next == Leg.Form ? job.FormApproach : job.SourceApproach, .022f, .5f,
            Arrive, OnUnreachable, 2400, CompanionNavigationTargetKind.StorageApproach,
            adaptiveSearch: true, resumableSearch: true);
    }

    private void OnUnreachable()
    {
        if (leg == Leg.Form) Navigate(Leg.Return);
        else done = true;
    }

    private void Arrive()
    {
        if (done || job == null) return;
        switch (leg)
        {
            case Leg.Fetch:
                if (!System.TryTakeClayLump(entity, job)) { done = true; return; }
                // Complete the physical delivery before ordinary cargo sorting can claim it.
                Priority = 1.401f;
                priorityForCancel = 1.401f;
                Navigate(Leg.Form);
                break;
            case Leg.Form:
                if (System.TryPlaceClayLump(entity, job)) done = true;
                else Navigate(Leg.Return);
                break;
            case Leg.Return:
                System.TryReturnClayLump(entity, job);
                done = true;
                break;
        }
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (done || job == null || FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this)) return false;
        if (leg != Leg.Return && !System.CanContinueClayForming(entity, job))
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
        job = null;
        done = true;
        Priority = 1.3638f;
        priorityForCancel = 1.3638f;
        nextScan = entity.World.ElapsedMilliseconds + 1800;
        base.FinishExecute(cancelled);
    }
}
