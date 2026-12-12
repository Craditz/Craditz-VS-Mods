#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private Dictionary<string, Block>? digCatalog;
    private Dictionary<string, Block> DigCatalog => digCatalog ??= serverApi!.World.Blocks
        .Where(b => WorkCartDigState.Category(b) != null)
        .GroupBy(b => WorkCartDigState.Category(b)!, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

    internal void SendFoxWorkCartDigging(FoxWorkCartAssignmentStatePacket state,
        string material, bool enabled)
    {
        clientChannel?.SendPacket(new FoxWorkCartAssignmentRequestPacket
        {
            X = state.X, Y = state.Y, Z = state.Z, Dimension = state.Dimension,
            SetDigging = true, DigMaterial = material, DigEnabled = enabled
        });
    }

    private List<FoxDigMaterialPacket> DigOptions(BlockPos pos) =>
        DigCatalog.Select(pair => new FoxDigMaterialPacket
        {
            Code = pair.Key, Label = WorkCartDigState.Label(pair.Key, pair.Value),
            Enabled = EnsureWorkCartTools(pos)?.Dig.Materials.Contains(pair.Key) == true
        }).OrderBy(row => row.Label, StringComparer.CurrentCulture).ToList();

    internal bool IsWorkCartDiggingEnabled(Entity fox, bool requireEnabled = true)
    {
        return TryGetAssignedWorkCart(fox, false, out FoxWorkCartRecord? record, out BlockPos? pos,
                requireFoxInsideRadius: false)
            && record?.Kind == "digging" && pos != null
            && EnsureWorkCartTools(pos) is BlockEntityFeralKinshipWorkCart cart
            && (!requireEnabled || cart.Dig.Enabled);
    }

    private bool CanDigCartTarget(Entity fox, BlockPos pos, bool requireReservation)
    {
        if (serverApi == null || !fox.Alive || IsFoxAwayFromWorld(fox) || IsFoxIncapacitated(fox)
            || IsCompanionJuvenile(fox) || HasFoxCommandedStorageJob(fox)
            || GetCompanionActivityMode(fox) != CompanionActivityMode.AtEase
            || ShouldFoxSeekDenShelter(fox) || !AllowsWellbeingDuty(fox, demanding: true)
            || !TryGetAssignedWorkCart(fox, false,
                out FoxWorkCartRecord? record, out BlockPos? cartPos, requireFoxInsideRadius: false)
            || record?.Kind != "digging" || cartPos == null
            || fox.Pos.Dimension != pos.dimension || cartPos.dimension != pos.dimension
            || EnsureWorkCartTools(cartPos) is not BlockEntityFeralKinshipWorkCart cart
            || !cart.Dig.Enabled || IsCartRescuePaused(fox, cartPos)) return false;
        double dx = pos.X - cartPos.X, dz = pos.Z - cartPos.Z;
        float radius = GetWorkCartRadius(fox);
        if (dx * dx + dz * dz > radius * radius || dx * dx + dz * dz < 9
            || serverApi.World.BlockAccessor.GetChunkAtBlockPos(pos) == null
            || !CanCompanionModifyBlock(fox, pos)) return false;
        var blocks = serverApi.World.BlockAccessor;
        Block block = blocks.GetBlock(pos);
        string? category = WorkCartDigState.Category(block);
        if (category == null || !cart.Dig.Materials.Contains(category)
            || blocks.GetBlockEntity(pos) != null || blocks.GetBlock(pos, BlockLayersAccess.Fluid).IsLiquid()
            || IsNaturalCleanupTargetBackedOff(pos)
            || !IsNaturalCleanupTargetAvailable(fox, pos)) return false;
        // Leave supporting ground below carts/buildings alone. Work an exposed
        // surface or face, without digging the floor out beneath an animal.
        Block above = blocks.GetBlock(pos.UpCopy());
        if (above.Id != 0 && WorkCartDigState.Category(above) == null
            && above.BlockMaterial != EnumBlockMaterial.Plant) return false;
        if (serverApi.World.GetEntitiesAround(pos.ToVec3d().Add(.5, 1, .5), .75f, 1.2f,
                e => e.Alive && e is EntityAgent && Math.Abs(e.Pos.X - pos.X - .5) < .75
                    && Math.Abs(e.Pos.Z - pos.Z - .5) < .75 && e.Pos.Y >= pos.Y + .5
                    && e.Pos.Y < pos.Y + 2.2).Length > 0) return false;
        return !requireReservation || naturalCleanupReservations.TryGetValue(NaturalCleanupKey(pos), out long worker)
            && worker == fox.EntityId;
    }

    private bool TryCreateDigCartPlan(Entity fox, out FoxStoragePlan? plan)
    {
        plan = null;
        if (!IsWorkCartDiggingEnabled(fox) || HasFoxStorageCargo(fox)
            || !TryGetWorkCartChoreQueue(fox, out WorkCartChoreQueue? queue) || queue == null) return false;
        if (!TryGetOtherWorkCrew(fox, out var cart, out var record) || cart == null || record == null
            || !CanStartOtherWorkCrewProduction(fox, cart, record)) return false;
        foreach (BlockPos target in queue.Digging.OrderBy(p => fox.Pos.SquareDistanceTo(p.ToVec3d())).ToArray())
        {
            if (!CanDigCartTarget(fox, target, false)
                || !TryGetNaturalCleanupApproachTarget(fox, target, out Vec3d? approach,
                    p => !(Math.Abs(p.X - target.X - .5) < .75 && Math.Abs(p.Z - target.Z - .5) < .75))
                || approach == null) continue;
            ItemStack? preview = serverApi!.World.BlockAccessor.GetBlock(target)
                .GetDrops(serverApi.World, target, null)?.FirstOrDefault(s => s?.StackSize > 0);
            if (preview == null || !TryGetFoxStorage(fox, out BlockPos? storage, preview) || storage == null
                || !TryReserveNaturalCleanupTarget(fox, target)) continue;
            plan = new FoxStoragePlan
            {
                StoragePos = storage, StorageTarget = GetFoxStorageApproachTarget(fox, storage),
                DigTarget = target.Copy(), DigBlockId = serverApi.World.BlockAccessor.GetBlockId(target),
                ItemTarget = approach, MoveSpeed = .022f
            };
            queue.Digging.Remove(target);
            return true;
        }
        return TryCreateOtherWorkCrewPickup(fox, cart, record, out plan, idle: true);
    }

    internal bool CanContinueDigPlan(Entity fox, FoxStoragePlan plan) => plan.DigTarget != null
        && CanDigCartTarget(fox, plan.DigTarget, true)
        && serverApi!.World.BlockAccessor.GetBlockId(plan.DigTarget) == plan.DigBlockId;

    internal bool TryTakeDigCartBlock(Entity fox, FoxStoragePlan plan)
    {
        BlockPos? target = plan.DigTarget;
        if (serverApi == null || target == null || HasFoxStorageCargo(fox)
            || !CanDigCartTarget(fox, target, true)
            || serverApi.World.BlockAccessor.GetBlockId(target) != plan.DigBlockId
            || fox.Pos.SquareDistanceTo(plan.ItemTarget) > 2.2 * 2.2
            || fox.Pos.SquareDistanceTo(target.ToVec3d().Add(.5, .5, .5)) > 3.2 * 3.2) return false;
        Block block = serverApi.World.BlockAccessor.GetBlock(target);
        ItemStack? preview = block.GetDrops(serverApi.World, target, null)?.FirstOrDefault(s => s?.StackSize > 0);
        if (preview == null || !TryGetFoxStorage(fox, out _, preview)) return false;
        Vec3d center = target.ToVec3d().Add(.5, .5, .5);
        HashSet<long> before = serverApi.World.GetEntitiesAround(center, 3, 3,
            e => e is EntityItem).Select(e => e.EntityId).ToHashSet();
        // Native breaking preserves modded drop behavior and layered blocks.
        // Capture a real spawned stack rather than rolling/inventing loot.
        if (!TryGetOtherWorkCrew(fox, out var cart, out _) || cart == null) return false;
        WithWorkCrewDropOrigin(cart, () => block.OnBlockBroken(serverApi.World, target, null));
        SyncCartWorkBlock(target);
        EntityItem? drop = serverApi.World.GetEntitiesAround(center, 3, 3,
                e => e is EntityItem item && item.Alive && item.Itemstack?.StackSize > 0
                    && !before.Contains(e.EntityId))
            .OfType<EntityItem>().FirstOrDefault();
        if (drop != null)
        {
            ItemStack? taken = drop.Slot.TakeOutWhole();
            if (taken != null)
            {
                UpdateDroppedItemEntity(drop);
                ClearFoxStorageReturnSource(fox); ClearFoxStorageFailedTargets(fox);
                fox.WatchedAttributes.SetItemstack(FoxStorageCarryKey, taken);
                fox.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
            }
        }
        AwardDutyExperience(fox, 2, exertion: 1.5);
        return HasFoxStorageCargo(fox);
    }
}

[ProtoContract]
public sealed class FoxDigMaterialPacket
{
    [ProtoMember(1)] public string Code = "";
    [ProtoMember(2)] public string Label = "";
    [ProtoMember(3)] public bool Enabled;
}
