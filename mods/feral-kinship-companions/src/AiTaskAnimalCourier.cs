#nullable enable
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
namespace FeralKinshipCompanions;
public sealed class AiTaskAnimalCourier : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private FeralKinshipCompanionSystem? system;
    private Vec3d? target;
    private long refreshAt;
    public AiTaskAnimalCourier(EntityAgent e,JsonObject taskConfig,JsonObject aiConfig):base(e,taskConfig,aiConfig)
    {navigation=new CompanionNavigation(e,pathTraverser);}
    public override bool ShouldExecute()=>FeralKinshipCompanionSystem.IsAnimalCourierActive(entity)
        &&!FeralKinshipCompanionSystem.IsAnimalCourierHidden(entity)&&!FeralKinshipCompanionSystem.IsFoxIncapacitated(entity);
    public override bool CanContinueExecute()=>true;
    public override void StartExecute(){base.StartExecute();system=entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();refreshAt=0;}
    public override bool ContinueExecute(float dt)
    {
        if(!ShouldExecute())return false;
        if(entity.World.ElapsedMilliseconds>=refreshAt)
        {
            refreshAt=entity.World.ElapsedMilliseconds+1200;
            if(system!.TryAnimalCourierMove(entity,out var next)&&next!=null)
            {
                if(target==null||target.SquareDistanceTo(next)>4||!navigation.IsRunning)
                {
                    target=next;
                    navigation.Start(next,.045f,1.5f,()=>{},()=>system.AnimalCourierRouteFailed(entity),2500,
                        CompanionNavigationTargetKind.Position,6,adaptiveSearch:true);
                }
            }
            else {navigation.Cancel();target=null;entity.Controls.StopAllMovement();}
        }
        if(navigation.IsRunning)navigation.Tick();
        return true;
    }
    public override void FinishExecute(bool cancelled){navigation.Cancel();target=null;base.FinishExecute(cancelled);}
}
