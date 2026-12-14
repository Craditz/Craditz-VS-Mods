using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.Client;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private Entity? GetJournalMount(long entityId)
    {
        var entity = clientApi?.World.GetEntityById(entityId);
        return entity is { Alive: true }
            && FeverstoneCompanions.Supports(entity.Code)
            && FeverstoneCompanions.IsManaged(entity)
            && entity.GetBehavior<EntityBehaviorSeatable>()?.Seats?.Any(seat => seat.CanControl) == true
            ? entity : null;
    }

    internal bool ShowsJournalMount(long entityId) => GetJournalMount(entityId) != null;

    internal bool HasJournalMountSaddle(long entityId) =>
        GetJournalMount(entityId) is { } entity && FindJournalSaddle(entity) >= 0;

    private static int FindJournalSaddle(Entity entity)
    {
        var mount = entity.GetBehavior<EntityBehaviorSeatable>();
        var boxes = entity.GetBehavior<EntityBehaviorSelectionBoxes>()?.selectionBoxes;
        var equipment = entity.GetBehavior<EntityBehaviorAttachable>();
        if (mount?.Seats == null || boxes == null || equipment == null) return -1;

        for (int i = 0; i < boxes.Length; i++)
        {
            string point = boxes[i].AttachPoint.Code;
            var seat = mount.Seats.FirstOrDefault(s => s.Config.APName == point || s.Config.SelectionBox == point);
            var stack = equipment.GetSlotFromSelectionBoxIndex(i)?.Itemstack;
            if (seat?.CanControl == true && mount.CanSitOn(seat)
                && stack?.ItemAttributes?["isSaddle"].AsBool(false) == true)
                return i;
        }
        return -1;
    }

    internal void RequestJournalMount(long entityId)
    {
        if (clientApi?.World is not ClientMain game || GetJournalMount(entityId) is not { } entity) return;
        var player = clientApi.World.Player;
        EntityPlayer rider = player.Entity;
        var activeSlot = player.InventoryManager.ActiveHotbarSlot;
        int boxIndex = FindJournalSaddle(entity);
        if (boxIndex < 0)
        {
            clientApi.TriggerIngameError(this, "companion-journal-mount-seat", CompanionLang.Get("journal-mount-seat"));
            return;
        }
        if (!rider.Alive || rider.MountedOn != null || player.WorldData.CurrentGameMode == EnumGameMode.Spectator
            || rider.Controls.CtrlKey || rider.Controls.ShiftKey || rider.Controls.Sneak
            || activeSlot?.Empty != true || rider.Pos.Dimension != entity.Pos.Dimension
            || entity.GetBehavior<EntityBehaviorSelectionBoxes>()?.GetCenterPosOfBox(boxIndex) is not { } saddle)
        {
            clientApi.TriggerIngameError(this, "companion-journal-mount-use", CompanionLang.Get("journal-mount-use"));
            return;
        }

        Vec3d eye = rider.Pos.XYZ.Add(rider.LocalEyePos);
        float reach = player.WorldData.PickingRange;
        BlockSelection? block = null;
        EntitySelection? obstacle = null;
        if (eye.SquareDistanceTo(saddle) <= reach * reach)
            game.RayTraceForSelection(eye, saddle, ref block, ref obstacle, efilter: target => target != rider);
        if (eye.SquareDistanceTo(saddle) > reach * reach || block != null
            || (obstacle != null && obstacle.Entity != entity))
        {
            clientApi.TriggerIngameError(this, "companion-journal-mount-reach", CompanionLang.Get("journal-mount-reach"));
            return;
        }

        var selection = new EntitySelection
        {
            Entity = entity,
            Position = saddle,
            HitPosition = saddle.SubCopy(entity.Pos.XYZ),
            SelectionBoxIndex = boxIndex + 1,
            Face = obstacle?.Face ?? BlockFacing.UP
        };
        var previousSelection = rider.EntitySelection;
        try
        {
            rider.EntitySelection = selection;
            // The mouse handler uses this same local prediction and vanilla
            // interaction packet. The provider and server still authorize the ride.
            entity.OnInteract(rider, activeSlot, selection.HitPosition, EnumInteractMode.Interact);
            game.SendPacketClient(ClientPackets.EntityInteraction(1, entity.EntityId, selection.Face,
                selection.HitPosition, selection.SelectionBoxIndex));
        }
        finally
        {
            rider.EntitySelection = previousSelection;
        }
        if (rider.MountedOn?.Entity == entity) CloseFoxSocialGui();
    }
}
