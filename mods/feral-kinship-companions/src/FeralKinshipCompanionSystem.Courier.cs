#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    internal const string CourierActiveKey = "feralKinshipAnimalCourierActive";
    internal const string CourierHiddenKey = "feralKinshipAnimalCourierHidden";
    internal const string CourierBoxesKey = "feralKinshipAnimalCourierBoxes";
    internal const long CourierOfferLifetimeMs = 90_000;
    private const string CourierChannel = "feralkinship-animal-courier";
    private IServerNetworkChannel? courierServer;
    private IClientNetworkChannel? courierClient;
    private GuiDialog? courierDialog;
    private string courierClientOffer = "";
    private readonly Dictionary<long,string> courierAdmitted = new();
    private readonly Dictionary<long, long> courierLoadRetry = new();
    private readonly Dictionary<long, (string Token, string Stage, long At)> courierTeleports = new();
    private readonly Dictionary<string, long> courierPickerThrottle = new();

    internal static bool IsAnimalCourierActive(Entity e) => e.WatchedAttributes.GetBool(CourierActiveKey);
    internal static bool IsAnimalCourierHidden(Entity e) => e.WatchedAttributes.GetBool(CourierHiddenKey);
    internal static bool IsCompanionTransportBusy(Entity e) => IsBackpackDeliveryActive(e) || IsAnimalCourierActive(e);
    private static void RegisterAnimalCourier(ICoreAPI api) => api.Network.RegisterChannel(CourierChannel)
        .RegisterMessageType<AnimalCourierRequest>().RegisterMessageType<AnimalCourierReply>();
    private void StartAnimalCourier(ICoreServerAPI api) => courierServer=api.Network.GetChannel(CourierChannel)
        .SetMessageHandler<AnimalCourierRequest>(HandleAnimalCourier);
    private void StartAnimalCourier(ICoreClientAPI api) => courierClient=api.Network.GetChannel(CourierChannel)
        .SetMessageHandler<AnimalCourierReply>(OnAnimalCourierReply);
    internal void ShowAnimalCourierPicker(long entityId) => courierClient?.SendPacket(
        new AnimalCourierRequest{Action="players",EntityId=entityId});

    private AnimalCourierJob? CourierJob(Entity e)
    {
        string id=GetDomesticationStatus(e)?.GetString(FoxIdKey,"")??"";
        return packRepository?.TryGetRecord(id,out var r)==true?r?.Courier:null;
    }
    private void CourierError(IServerPlayer p,string message) => courierServer?.SendPacket(new AnimalCourierReply{Stage="error",Message=message},p);
    private bool CanDispatchCourier(IServerPlayer player,Entity animal,out FoxPackRecordV2? row,out string why)
    {
        row=null;why="This companion already has an Animal Courier trip in progress.";
        if(IsAnimalCourierActive(animal))return false;
        why="Keep your adult companion nearby, healthy and available, with cargo in its backpack.";
        if(packRepository is not {CanCheckpointRecovery:true} repo || player.ConnectionState!=EnumClientState.Playing
            || !IsOwner(animal, player.PlayerUID) || !CanPlayerUseCompanionBackpack(player,animal)
            || animal.Teleporting || IsCompanionTransportBusy(animal)
            || IsFoxAwayFromWorld(animal) || IsFoxIncapacitated(animal) || HasFoxStorageJob(animal)
            || GetDomesticationStatus(animal)?.GetBool(TargetedAttackActiveKey)==true) return false;
        why="Dismount the companion before sending an Animal Courier.";
        if(animal is EntityAgent agent && agent.MountedOn!=null
            || serverApi!.World.AllOnlinePlayers.Any(p=>p.Entity?.MountedOn?.MountSupplier?.OnEntity==animal))return false;
        why="Finish this companion's current job before sending an Animal Courier.";
        string id=GetDomesticationStatus(animal)?.GetString(FoxIdKey,"")??"";
        if(!repo.TryGetRecord(id,out row) || row==null || row.EntityId!=animal.EntityId || row.Courier?.Active==true
            || row.OwnerUid!=GetCompanionOwnerUid(animal) || row.Archived || row.MissingContentArchive?.Active==true
            || repo.GetExpeditionForMember(row.OwnerUid,id)!=null || !string.IsNullOrEmpty(row.PendingDepartureStatus)
            || !string.IsNullOrEmpty(row.PendingReturnStatus) || !string.IsNullOrEmpty(row.RetainedTrip)
                && row.RetainedPhase!="Complete") return false;
        string recovery = RecoveryPackActionBlocker(row, animal);
        if (recovery.Length != 0) { why = recovery; return false; }
        var b=animal.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>();
        if(b?.HasCompanionBackpack!=true || b.CompanionBackpackContents?.Any(slot=>!slot.Empty)!=true)return false;
        why="Someone else is using this companion's backpack. Wait until they close it.";
        if(b.CompanionBackpackContents!.openedByPlayerGUIds.Any(uid=>uid!=player.PlayerUID)
            || b.CompanionBackpackEquipment!.openedByPlayerGUIds.Any(uid=>uid!=player.PlayerUID))return false;
        return true;
    }
    private void HandleAnimalCourier(IServerPlayer player,AnimalCourierRequest request)
    {
        if(serverApi==null || packRepository?.Loaded!=true || player.ConnectionState!=EnumClientState.Playing
            || player.Entity?.Alive!=true)return;
        if(request.Action is "accept" or "decline")
        {
            if(request.Token.Length!=32)return;
            var row=packRepository.GetAllRecords().FirstOrDefault(r=>r.Courier?.Token==request.Token);
            if(row?.Courier is not {Stage:"waiting"} job || job.RecipientUid!=player.PlayerUID
                || job.OfferExpiresUtcMs<=UtcNowMs() || serverApi.World.GetEntityById(job.NativeId) is not Entity body
                || !body.Alive || body.Pos.Dimension!=player.Entity.Pos.Dimension
                || body.Pos.SquareDistanceTo(player.Entity.Pos)>25)return;
            if(request.Action=="decline"){BeginCourierReturn(row,body,"declined",notifyRecipient:true);return;}
            AcceptCourier(row,body,player);return;
        }
        if(request.Action is not ("players" or "send") || serverApi.World.GetEntityById(request.EntityId) is not Entity animal)return;
        if(!CanDispatchCourier(player,animal,out var record,out string reason)){CourierError(player,reason);return;}
        if(request.Action=="players")
        {
            long now=UtcNowMs();
            if(courierPickerThrottle.TryGetValue(player.PlayerUID,out long prior)&&now-prior<500)return;
            courierPickerThrottle[player.PlayerUID]=now;
            courierServer?.SendPacket(new AnimalCourierReply{Stage="players",EntityId=animal.EntityId,
                Players=serverApi.World.AllOnlinePlayers.OfType<IServerPlayer>()
                    .Where(p=>p.PlayerUID!=player.PlayerUID&&GetPlayingPackPeer(p.PlayerUID)!=null)
                    .OrderBy(p=>p.PlayerName,StringComparer.OrdinalIgnoreCase)
                    .Select(p=>new PackPlayerChoice{Uid=p.PlayerUID,Name=p.PlayerName}).ToList()},player);return;
        }
        var recipient=GetPlayingPackPeer(request.PeerUid);
        if(recipient==null || recipient.PlayerUID==player.PlayerUID){CourierError(player,"That player is no longer available.");return;}
        if(recipient.Entity.Pos.Dimension!=animal.Pos.Dimension){CourierError(player,"Animal couriers need both players in the same dimension.");return;}
        StartAnimalCourier(player,recipient,animal,record!,request.DeliveryMessage);
    }
    private void StartAnimalCourier(IServerPlayer sender,IServerPlayer recipient,Entity body,FoxPackRecordV2 row,string? deliveryMessage = null)
    {
        long now=UtcNowMs();
        var job=new AnimalCourierJob{Token=Guid.NewGuid().ToString("N"),Stage="depart",SenderUid=sender.PlayerUID,
            RecipientUid=recipient.PlayerUID,SenderName=sender.PlayerName,RecipientName=recipient.PlayerName,
            NativeId=body.EntityId,EntityCode=body.Code.ToString(),PhaseStartedUtcMs=now,
            PreviousActivity=GetCompanionActivityMode(body),SenderX=sender.Entity.Pos.X,SenderY=sender.Entity.Pos.Y,SenderZ=sender.Entity.Pos.Z,
            TravelMs=CourierTravelMs(body,recipient.Entity.Pos.XYZ),DepartX=body.Pos.X,DepartZ=body.Pos.Z,
            DeliveryMessage=CourierMessage.Normalize(deliveryMessage)};
        row.Courier=job;
        CaptureCourierBoxes(body);SetCourierPresence(body,job,false);
        SetCompanionActivityState(body,CompanionActivityMode.AtEase);
        StopAmbientCompanionAi((EntityAgent)body);
        foreach(var p in serverApi!.World.AllOnlinePlayers.OfType<IServerPlayer>())
            body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.CloseCompanionBackpackServer(p);
        NotifyCourierOwner(row,$"{GetFoxDisplayName(body)} has departed to {job.RecipientName}.");
        CheckpointCourier(row,body);
    }
    private long CourierTravelMs(Entity body,Vec3d target) => CalculateBackpackReturnTravelMs(
        Math.Sqrt(body.Pos.SquareDistanceTo(target)),Math.Max(.05,.9*GetFoxMovementSpeedMultiplier(body)),GetFoxPerkRank(body,"homeward-bound"));
    private void CheckpointCourier(FoxPackRecordV2 row,Entity? body)
    {
        if(body!=null&&row.Courier is AnimalCourierJob job)
        {
            RefreshCourierLocation(row,body);
            PersistCompanionBackpack(body);
        }
        packRepository?.Save();
    }
    private bool RefreshCourierLocation(FoxPackRecordV2 row,Entity body)
    {
        if(serverApi==null||row.Courier is not {Active:true} job||body.EntityId!=job.NativeId
            ||body.Code.ToString()!=job.EntityCode||body.Teleporting)return false;
        // Only publish a position once the engine has moved native chunk membership.
        // A courier may follow a moving recipient across chunks without changing phase.
        var p=body.Pos.AsBlockPos;
        long chunk=serverApi.WorldManager.ChunkIndex3D((int)Math.Floor(p.X/(double)GlobalConstants.ChunkSize),
            (int)Math.Floor(p.InternalY/(double)GlobalConstants.ChunkSize),(int)Math.Floor(p.Z/(double)GlobalConstants.ChunkSize));
        if(chunk!=body.InChunkIndex3d)return false;
        job.X=body.Pos.X;job.Y=body.Pos.Y;job.Z=body.Pos.Z;job.Dimension=body.Pos.Dimension;
        row.LastKnownX=p.X;row.LastKnownY=p.Y;row.LastKnownZ=p.Z;
        row.LastKnownDimension=p.dimension;row.HasLastKnownPosition=true;return true;
    }
    private void RefreshLoadedCourierLocations()
    {
        if(packRepository?.Loaded!=true)return;
        foreach(var row in packRepository.GetAllRecords().Where(r=>r.Courier?.Active==true))
            if(serverApi?.World.GetEntityById(row.Courier!.NativeId)is Entity body)RefreshCourierLocation(row,body);
    }
    internal void CheckpointAnimalCourierUnload(Entity body)
    {
        if(Environment.CurrentManagedThreadId!=RuntimeEnv.ServerMainThreadId||packRepository?.Loaded!=true)return;
        string id=GetDomesticationStatus(body)?.GetString(FoxIdKey,"")??"";
        if(packRepository.TryGetRecord(id,out var row)&&row?.Courier?.Active==true&&RefreshCourierLocation(row,body))
            CheckpointCourier(row,body);
    }
    private static void CaptureCourierBoxes(Entity e)
    {
        var m=new TreeAttribute();m.SetInt("state",(int)e.State);
        Cuboidf?[] boxes={e.CollisionBox,e.OriginCollisionBox,e.SelectionBox,e.OriginSelectionBox};
        for(int i=0;i<boxes.Length;i++)if(boxes[i] is Cuboidf b)
            m["box"+i]=new FloatArrayAttribute(new[]{b.X1,b.Y1,b.Z1,b.X2,b.Y2,b.Z2});
        e.WatchedAttributes.SetAttribute(CourierBoxesKey,m);e.WatchedAttributes.MarkPathDirty(CourierBoxesKey);
    }
    internal static void RestoreCourierBoxes(Entity e)
    {
        var m=e.WatchedAttributes.GetTreeAttribute(CourierBoxesKey);if(m==null)return;
        Cuboidf? Box(int n){var a=(m["box"+n]as FloatArrayAttribute)?.value;
            return a?.Length==6&&a.All(float.IsFinite)&&a[3]>a[0]&&a[4]>a[1]&&a[5]>a[2]?new Cuboidf(a[0],a[1],a[2],a[3],a[4],a[5]):null;}
        if(Box(0)is Cuboidf c)e.CollisionBox=c;if(Box(1)is Cuboidf o)e.OriginCollisionBox=o;
        if(Box(2)is Cuboidf s)e.SelectionBox=s;if(Box(3)is Cuboidf os)e.OriginSelectionBox=os;
        e.State=EnumEntityState.Active;
    }
    private static void SetCourierPresence(Entity body,AnimalCourierJob job,bool hidden)
    {
        job.Hidden=hidden;body.WatchedAttributes.SetBool(CourierActiveKey,job.Active);
        body.WatchedAttributes.SetBool(CourierHiddenKey,hidden);
        body.WatchedAttributes.MarkPathDirty(CourierActiveKey);body.WatchedAttributes.MarkPathDirty(CourierHiddenKey);
        body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.RefreshExpeditionSuspension();
        body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.RefreshCompanionBackpackLock();
        if(!hidden){RestoreCourierBoxes(body);body.Pos.Motion.Set(0,0,0);RetainedNativeSuspension.AdmitPresent(body);}
    }
    private bool TryRegisterCourierBody(Entity e)
    {
        string id=GetDomesticationStatus(e)?.GetString(FoxIdKey,"")??"";
        if(packRepository?.TryGetRecord(id,out var row)!=true || row?.Courier is not {Active:true} job)return false;
        if(job.NativeId!=e.EntityId || job.EntityCode!=e.Code.ToString() || GetCompanionOwnerUid(e)!=row.OwnerUid)return false;
        loadedFoxes[e.EntityId]=e;
        if(courierAdmitted.TryGetValue(e.EntityId,out string? admitted)&&admitted==job.Token)return true;
        courierAdmitted[e.EntityId]=job.Token;
        RestoreCourierBoxes(e);e.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.EndRetainedSuspension();
        RetainedNativeSuspension.AdmitPresent(e);SetCourierPresence(e,job,job.Hidden);
        return true;
    }
    private void NotifyCourierOwner(FoxPackRecordV2 row,string text)
    {
        var j=row.Courier!;j.LatestOwnerMessage=text;j.NoticeVersion++;
        FlushCourierNotices(row);
    }
    private void FlushCourierNotices(FoxPackRecordV2 row)
    {
        var j=row.Courier!;
        if(j.LastOwnerNotice<j.NoticeVersion&&GetPlayingPackPeer(j.SenderUid)is IServerPlayer p)
        {p.SendMessage(GlobalConstants.GeneralChatGroup,j.LatestOwnerMessage,EnumChatType.Notification);j.LastOwnerNotice=j.NoticeVersion;}
        if(j.Stage=="complete"&&j.NotifyRecipientOnReturn&&GetPlayingPackPeer(j.RecipientUid)is IServerPlayer r)
        {r.SendMessage(GlobalConstants.GeneralChatGroup,$"{row.Name} has returned to {j.SenderName} with the delivery.",EnumChatType.Notification);j.NotifyRecipientOnReturn=false;}
    }
    private void CourierDisconnected(string uid)
    {
        if(packRepository?.Loaded!=true)return;
        foreach(var row in packRepository.GetAllRecords().Where(r=>r.Courier?.Active==true).ToArray())
        {
            var j=row.Courier!;
            if(j.RecipientUid==uid&&!j.HandedOver&&j.Stage!="handoff"&&j.Outcome!="recipient disconnected")
                AbortCourierForRecipient(row,serverApi?.World.GetEntityById(j.NativeId));
        }
    }
    private void AbortCourierForRecipient(FoxPackRecordV2 row,Entity? body)
    {
        var j=row.Courier!;j.Stage="return";j.Outcome="recipient disconnected";j.DueUtcMs=UtcNowMs();j.Hidden=true;
        NotifyCourierOwner(row,$"{j.RecipientName} disconnected. {row.Name} is returning home immediately with the delivery.");
        if(body!=null)SetCourierPresence(body,j,true);
        CheckpointCourier(row,body);
        if(body!=null)TryCourierReturnPlacement(row,body);
    }
    private void BeginCourierReturn(FoxPackRecordV2 row,Entity body,string outcome,bool notifyRecipient=false)
    {
        var j=row.Courier!;j.Outcome=outcome;j.NotifyRecipientOnReturn=notifyRecipient;
        j.Stage="return-depart";j.PhaseStartedUtcMs=UtcNowMs();j.DepartX=body.Pos.X;j.DepartZ=body.Pos.Z;
        j.TravelMs=CourierTravelMs(body,new Vec3d(j.SenderX,j.SenderY,j.SenderZ));
        if(GetPlayingPackPeer(j.RecipientUid)is IServerPlayer recipient)
            courierServer?.SendPacket(new AnimalCourierReply{Stage="close",Token=j.Token},recipient);
        NotifyCourierOwner(row,$"{row.Name} is returning home ({outcome}).");CheckpointCourier(row,body);
    }
    private void MaintainAnimalCouriers()
    {
        if(serverApi==null || packRepository?.Loaded!=true)return;
        long now=UtcNowMs();
        foreach(var row in packRepository.GetAllRecords().Where(r=>r.Courier!=null).ToArray())
        {
            var j=row.Courier!;FlushCourierNotices(row);if(!j.Active)continue;
            var owner=GetPlayingPackPeer(j.SenderUid);var receiver=GetPlayingPackPeer(j.RecipientUid);
            if(owner!=null&&owner.Entity.Pos.Dimension==j.Dimension){j.SenderX=owner.Entity.Pos.X;j.SenderY=owner.Entity.Pos.Y;j.SenderZ=owner.Entity.Pos.Z;}
            Entity? body=serverApi.World.GetEntityById(j.NativeId);
            if(receiver==null&&!j.HandedOver&&j.Stage!="handoff"&&j.Outcome!="recipient disconnected")
                AbortCourierForRecipient(row,body);
            if(body==null){RequestCourierBody(row,now);continue;}
            if(body.EntityId!=row.EntityId || body.Code.ToString()!=j.EntityCode)continue;
            RefreshCourierLocation(row,body);
            if(!body.Alive){j.Stage="complete";j.Hidden=false;SetCourierPresence(body,j,false);NotifyCourierOwner(row,$"{row.Name}'s courier trip was interrupted. Check the companion and its backpack.");CheckpointCourier(row,body);continue;}
            if(j.Stage=="handoff")continue; // A recovered partial handoff must never be blindly replayed.
            if(IsFoxIncapacitated(body)&&!j.Hidden){BeginCourierReturn(row,body,"interrupted");HideCourierForTravel(row,body);continue;}
            switch(j.Stage)
            {
                case "depart":case "return-depart":
                    if(now-j.PhaseStartedUtcMs>=8000 || (body.Pos.X-j.DepartX)*(body.Pos.X-j.DepartX)+(body.Pos.Z-j.DepartZ)*(body.Pos.Z-j.DepartZ)>=36)
                        HideCourierForTravel(row,body);
                    break;
                case "outbound":
                    if(now>=j.DueUtcMs&&receiver!=null)
                    {
                        if(receiver.Entity.Pos.Dimension!=j.Dimension){BeginCourierReturn(row,body,"recipient changed dimension");HideCourierForTravel(row,body);break;}
                        TryPlaceCourier(row,body,receiver,approach:true);
                    }
                    break;
                case "approach":
                    if(receiver==null)break;
                    if(body.Pos.Dimension!=receiver.Entity.Pos.Dimension){AbortCourierForRecipient(row,body);break;}
                    if(body.Pos.SquareDistanceTo(receiver.Entity.Pos)<=9)
                    {
                        j.Stage="waiting";j.PhaseStartedUtcMs=now;j.OfferExpiresUtcMs=now+CourierOfferLifetimeMs;
                        j.OfferSignature=CourierCargoSignature(body);
                        NotifyCourierOwner(row,$"{row.Name} is waiting for {j.RecipientName} to accept the delivery.");
                        ShowCourierOffer(row,body,receiver);CheckpointCourier(row,body);
                    }
                    else if(now-j.PhaseStartedUtcMs>=15000)CourierCatchUp(row,body,receiver);
                    break;
                case "waiting":
                    if(now>=j.OfferExpiresUtcMs)BeginCourierReturn(row,body,"delivery timed out",notifyRecipient:true);
                    else if(receiver!=null&&body.Pos.SquareDistanceTo(receiver.Entity.Pos)>100)CourierCatchUp(row,body,receiver);
                    break;
                case "return":if(now>=j.DueUtcMs)TryCourierReturnPlacement(row,body);break;
            }
        }
    }
    private void HideCourierForTravel(FoxPackRecordV2 row,Entity body)
    {
        var j=row.Courier!;if(j.Stage is not ("depart" or "return-depart"))return;
        j.Stage=j.Stage=="depart"?"outbound":"return";j.DueUtcMs=UtcNowMs()+j.TravelMs;
        SetCourierPresence(body,j,true);CheckpointCourier(row,body);
    }
    private void RequestCourierBody(FoxPackRecordV2 row,long now)
    {
        var j=row.Courier!;if(courierLoadRetry.TryGetValue(j.NativeId,out long next)&&now<next)return;
        courierLoadRetry[j.NativeId]=now+15000;
        int x=(int)Math.Floor(j.X/GlobalConstants.ChunkSize),z=(int)Math.Floor(j.Z/GlobalConstants.ChunkSize);
        if(j.Dimension==0)serverApi!.WorldManager.LoadChunkColumnPriority(x,z,new ChunkLoadOptions{KeepLoaded=false});
        else serverApi!.WorldManager.LoadChunkColumnForDimension(x,z,j.Dimension);
    }
    private void TryCourierReturnPlacement(FoxPackRecordV2 row,Entity body)
    {
        var j=row.Courier!;var owner=GetPlayingPackPeer(j.SenderUid);if(owner==null || owner.Entity.Pos.Dimension!=j.Dimension)return;
        TryPlaceCourier(row,body,owner,approach:false);
    }
    private void TryPlaceCourier(FoxPackRecordV2 row,Entity body,IServerPlayer player,bool approach)
    {
        var j=row.Courier!;
        if(body.Teleporting)return;
        if(courierTeleports.TryGetValue(body.EntityId,out var pending)&&UtcNowMs()-pending.At<30000)return;
        Vec3d? safe=null;
        if(approach)
        {
            var away=player.Entity.Pos.AsBlockPos.AddCopy(8,0,0);
            safe=FindSafeEntityPosition(away,body.Properties,body,3,4);
        }
        safe??=FindSafeEntityPosition(player.Entity.Pos.AsBlockPos,body.Properties,body,5,4);
        if(safe==null)return;
        string stage=j.Stage;var attempt=(j.Token,stage,UtcNowMs());courierTeleports[body.EntityId]=attempt;
        // Keep hidden until native teleport has actually completed. A stale
        // callback after an abort cannot advance a different trip or phase.
        var destination=body.Pos.Copy();destination.SetPos(safe);
        body.TeleportTo(destination,()=>
        {
            if(!courierTeleports.TryGetValue(body.EntityId,out var current)||current!=attempt)return;
            courierTeleports.Remove(body.EntityId);
            if(row.Courier!=j||j.Token!=attempt.Item1)return;
            if(j.Stage!=stage){CheckpointCourier(row,body);return;}
            if(approach)
            {
                if(GetPlayingPackPeer(j.RecipientUid)==null){AbortCourierForRecipient(row,body);return;}
                j.Stage="approach";j.PhaseStartedUtcMs=UtcNowMs();SetCourierPresence(body,j,false);
                NotifyCourierOwner(row,$"{row.Name} has arrived near {j.RecipientName}.");
            }
            else
            {
                if(GetPlayingPackPeer(j.SenderUid)==null)
                {SetCourierPresence(body,j,true);CheckpointCourier(row,body);return;}
                j.Stage="complete";SetCourierPresence(body,j,false);courierAdmitted.Remove(body.EntityId);
                SetCompanionActivityState(body,j.PreviousActivity);
                NotifyCourierOwner(row,$"{row.Name} has returned. "+(j.HandedOver?"Delivery complete!":"The delivery is still in the backpack."));
                FlushCourierNotices(row);
            }
            CheckpointCourier(row,body);
        });
    }
    private void CourierCatchUp(FoxPackRecordV2 row,Entity body,IServerPlayer receiver)
    {
        if(body.Teleporting||receiver.Entity.Pos.Dimension!=body.Pos.Dimension)return;
        Vec3d? safe=FindSafeEntityPosition(receiver.Entity.Pos.AsBlockPos,body.Properties,body,2,3);
        if(safe!=null)body.TeleportTo(safe);
        row.Courier!.PhaseStartedUtcMs=UtcNowMs();
    }
    internal bool TryAnimalCourierMove(Entity body,out Vec3d? target)
    {
        target=null;var j=CourierJob(body);if(j?.Active!=true||j.Hidden)return false;
        if(j.Stage is "depart" or "return-depart")
        {
            var destination=j.Stage=="depart"?GetPlayingPackPeer(j.RecipientUid)?.Entity.Pos.XYZ:new Vec3d(j.SenderX,j.SenderY,j.SenderZ);
            double dx=(destination?.X??j.DepartX+8)-j.DepartX,dz=(destination?.Z??j.DepartZ)-j.DepartZ;
            double length=Math.Sqrt(dx*dx+dz*dz);if(length<.1){dx=1;dz=0;length=1;}
            var p=new BlockPos((int)Math.Floor(j.DepartX+dx/length*9),(int)body.Pos.Y,(int)Math.Floor(j.DepartZ+dz/length*9),body.Pos.Dimension);
            target=FindSafeEntityPosition(p,body.Properties,body,2,3);return target!=null;
        }
        if(j.Stage is "approach" or "waiting" && GetPlayingPackPeer(j.RecipientUid)is IServerPlayer receiver)
        {if(body.Pos.SquareDistanceTo(receiver.Entity.Pos)>4){target=receiver.Entity.Pos.XYZ.Clone();return true;}}
        return false;
    }
    internal void AnimalCourierRouteFailed(Entity body)
    {
        var j=CourierJob(body);if(j==null||packRepository?.TryGetRecord(GetDomesticationStatus(body)!.GetString(FoxIdKey,""),out var row)!=true||row==null)return;
        if(j.Stage is "depart" or "return-depart")HideCourierForTravel(row,body);
        else if(GetPlayingPackPeer(j.RecipientUid)is IServerPlayer receiver)CourierCatchUp(row,body,receiver);
    }
    private static string CourierCargoSignature(Entity body) => string.Join("|",body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()!
        .CompanionBackpackContents!.Select(s=>s.Empty?"":s.Itemstack.Collectible.Code+":"+s.StackSize));
    private void ShowCourierOffer(FoxPackRecordV2 row,Entity body,IServerPlayer recipient)
    {
        var j=row.Courier!;
        string species=CompanionLang.Get("species-"+row.SpeciesId);
        if(species.StartsWith("species-",StringComparison.Ordinal)||species.Contains(":"))species=row.SpeciesId;
        species=string.IsNullOrWhiteSpace(species)?"Animal":char.ToUpperInvariant(species[0])+species[1..];
        courierServer?.SendPacket(new AnimalCourierReply{Stage="offer",Token=j.Token,EntityId=body.EntityId,
            Title=species+" Courier Service",Message=$"Special delivery! {j.SenderName}'s {species.ToLowerInvariant()}, {row.Name}, would like to give you:",
            DeliveryMessage=CourierMessage.Normalize(j.DeliveryMessage),
            Items=body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()!.CompanionBackpackContents!
                .Where(s=>!s.Empty).Select(s=>$"{s.StackSize} × {s.Itemstack!.GetName()}").ToList()},recipient);
    }
    private void AcceptCourier(FoxPackRecordV2 row,Entity body,IServerPlayer recipient)
    {
        var j=row.Courier!;
        if(CourierCargoSignature(body)!=j.OfferSignature)
        {j.OfferSignature=CourierCargoSignature(body);ShowCourierOffer(row,body,recipient);return;}
        j.Stage="handoff";CheckpointCourier(row,body); // consume offer before any inventory callback
        var inventory=body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()!.CompanionBackpackContents!;
        bool remaining=false;
        ItemStack? inFlight=null;ItemSlot? sourceSlot=null;
        try
        {
            foreach(ItemSlot slot in inventory)
            {
                if(slot.Empty)continue;
                sourceSlot=slot;inFlight=slot.TakeOutWhole();var stack=inFlight;if(stack==null)continue;
                // Native giving mutates StackSize to the actual remainder.
                recipient.InventoryManager.TryGiveItemstack(stack,true);
                if(stack.StackSize>0)
                {
                    var drop=serverApi!.World.SpawnItemEntity(stack,recipient.Entity.Pos.XYZ.AddCopy(0,.15,0));
                    if(drop==null){slot.Itemstack=stack;remaining=true;}
                }
                // The recipient/drop owns this stack now. A dirty listener
                // failure must not restore an already published item.
                inFlight=null;
                slot.MarkDirty();sourceSlot=null;
            }
            PersistCompanionBackpack(body);j.HandedOver=!remaining;
            NotifyCourierOwner(row,$"{j.RecipientName} accepted {row.Name}'s delivery.");
            BeginCourierReturn(row,body,remaining?"some items could not be placed":"delivery accepted");
        }
        catch(Exception error)
        {
            if(inFlight?.StackSize>0&&sourceSlot!=null&&sourceSlot.Empty)
            {sourceSlot.Itemstack=inFlight;sourceSlot.MarkDirty();}
            j.Failure=error.GetType().Name+": "+error.Message;
            // Never replay an interrupted handoff. The real bag/player/drop
            // inventories remain authoritative; preserve the body for inspection.
            body.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.FlushCompanionBackpackContents();
            PersistCompanionBackpack(body);CheckpointCourier(row,body);
            NotifyCourierOwner(row,$"{row.Name}'s delivery was interrupted and needs attention. It will not be delivered twice.");
            serverApi!.Logger.Error("[AnimalCourier] Handoff held for {0}: {1}",row.FoxId,error);
        }
    }
    private static string CourierRosterStatus(AnimalCourierJob j) => j.Stage switch
    {
        "depart" or "outbound"=>$"Courier to {j.RecipientName}","approach"=>$"Courier approaching {j.RecipientName}",
        "waiting"=>$"Waiting for {j.RecipientName} to accept","return-depart" or "return"=>"Courier returning home",
        "handoff"=>"Courier handoff needs attention",_=>"Present"
    };
    private void OnAnimalCourierReply(AnimalCourierReply reply)
    {
        if(clientApi==null)return;
        clientApi.Event.EnqueueMainThreadTask(()=>
        {
            if(reply.Stage=="error"){clientApi.ShowChatMessage(reply.Message);return;}
            if(reply.Stage=="close")
            {if(courierClientOffer==reply.Token){courierDialog?.TryClose();courierClientOffer="";}return;}
            courierDialog?.TryClose();
            if(reply.Stage=="players")
            {
                if(reply.Players.Count==0){clientApi.ShowChatMessage("There are no other online players to send a courier to.");return;}
                courierDialog=new GuiDialogAnimalCourierSend(clientApi,reply.Players,
                    (uid,message)=>courierClient?.SendPacket(new AnimalCourierRequest{Action="send",EntityId=reply.EntityId,PeerUid=uid,DeliveryMessage=message}));
            }
            else if(reply.Stage=="offer")
            {
                courierClientOffer=reply.Token;
                courierDialog=new GuiDialogAnimalCourier(clientApi,reply,accept=>courierClient?.SendPacket(
                    new AnimalCourierRequest{Action=accept?"accept":"decline",Token=reply.Token,EntityId=reply.EntityId}));
            }
            courierDialog?.TryOpen();
        },"feralkinship-animal-courier");
    }
}
