#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private bool TryGetOtherWorkCrew(Entity fox, out BlockEntityFeralKinshipWorkCart? cart, out FoxWorkCartRecord? record)
    {
        cart = null;
        if (!TryGetAssignedWorkCart(fox, false, out record, out var pos, false) || pos == null
            || record?.Kind is not ("logging" or "digging" or "field" or "ruins")) return false;
        cart = EnsureWorkCartTools(pos);
        return cart != null && (record.Kind switch
        {
            "logging" => record.LoggingEnabled,
            "digging" => cart.Dig.Enabled,
            "ruins" => cart.Ruins.Enabled,
            _ => true
        });
    }

    private bool CanUseOtherWorkCrew(Entity fox, BlockEntityFeralKinshipWorkCart cart)
        => serverApi != null && fox.Alive && fox.State == EnumEntityState.Active && IsTamedFox(fox)
            && !IsCompanionJuvenile(fox) && !IsFoxAwayFromWorld(fox) && !IsFoxIncapacitated(fox)
            && !IsCompanionFoodRestricted(fox) && !IsCompanionOwnerOffline(fox) && !HasFoxCommandedStorageJob(fox)
            && GetCompanionActivityMode(fox) == CompanionActivityMode.AtEase && !IsCartRescuePaused(fox, cart.Pos)
            && !ShouldFoxSeekDenShelter(fox) && GetMood(fox) != "alarmed"
            && AllowsWellbeingDuty(fox, demanding: false);

    private void ReviewOtherWorkCrew(Entity fox, BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record)
    {
        var sweep = cart.QuarrySweep;
        long now = serverApi!.World.ElapsedMilliseconds;
        if (now < sweep.ReviewAt) return;
        sweep.ReviewAt = now + 1000;
        if (sweep.FirstReview == 0) sweep.FirstReview = now;
        var world = serverApi.World;
        var owner = GetCompanionBlockAccessPlayer(fox);
        if (owner == null) return;
        foreach (long id in sweep.RetryAfter.Where(pair => pair.Value <= now || world.GetEntityById(pair.Key) is not EntityItem { Alive: true })
                     .Select(pair => pair.Key).ToArray())
        {
            sweep.RetryAfter.Remove(id);
            sweep.FailedStands.Remove(id);
        }
        foreach (long id in sweep.RouteFailures.Keys.Where(id => world.GetEntityById(id) is not EntityItem { Alive: true }).ToArray())
            sweep.RouteFailures.Remove(id);

        float radius = GetWorkCartRadius(fox);
        RuinSurvey? ruins = record.Kind == "ruins" ? SurveyRuins(record) : null;
        var drops = FindOtherWorkCrewDrops(fox, cart, record.Kind, ruins)
            .Where(item => !sweep.RetryAfter.ContainsKey(item.EntityId)
                && world.Claims.TestAccess(owner, item.Pos.AsBlockPos, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted)
            .ToArray();
        cart.QuarryDebris.Clear();
        cart.QuarryDebris.AddRange(drops.Select(item => item.EntityId));

        int workers = 0, ready = 0, activeHaulers = 0, freeHaulers = 0, producers = 0;
        bool carrying = false;
        foreach (var worker in loadedFoxes.Values)
        {
            if (worker.Pos.Dimension != cart.Pos.dimension
                || !record.AssignedFoxIds.Contains(GetDomesticationStatus(worker)?.GetString(FoxIdKey, "") ?? "")) continue;
            bool hasCargo = HasFoxStorageCargo(worker) && !HasFoxCommandedStorageJob(worker);
            carrying |= hasCargo;
            if (worker.Pos.XYZ.HorizontalSquareDistanceTo(cart.Pos.ToVec3d()) > radius * radius
                || !CanUseOtherWorkCrew(worker, cart)) continue;
            workers++;
            var tasks = worker.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.ActiveTasksBySlot;
            bool onHaul = hasCargo || tasks?.OfType<AiTaskFeralKinshipFetchDroppedItem>()
                .Any(task => task.IsWorkCrewHauling) == true;
            if (onHaul) activeHaulers++;
            if (!hasCargo) freeHaulers++;
            if (!onHaul && AllowsWellbeingDuty(worker, demanding: true)) ready++;
            if (tasks?.Any(task => task is AiTaskFeralKinshipLogging { IsWorkCrewProducing: true }
                or AiTaskFeralKinshipFieldWork { IsWorkCrewProducing: true }
                or AiTaskFeralKinshipFetchDroppedItem { IsWorkCrewProducing: true }) == true) producers++;
        }
        sweep.ProductionWorkers = producers;
        // Farm construction and maintenance already serialize access through one worker lease.
        int productionLimit = record.Kind == "field" ? 1 : workers;
        UpdateWorkCrewSchedule(fox, cart, drops, (workers, ready, activeHaulers, freeHaulers, carrying),
            productionLimit, producers > 0, now, item => world.BlockAccessor.GetChunkAtBlockPos(item.Pos.AsBlockPos) != null);
        UpdateOtherWorkCrewStatus(cart, record.Kind);
    }

    private void UpdateOtherWorkCrewStatus(BlockEntityFeralKinshipWorkCart cart, string kind)
    {
        string? status = cart.QuarrySweep.Phase switch
        {
            QuarrySweepPhase.Closing => "Crew putting away the day's haul.",
            QuarrySweepPhase.Closed => "Crew finished for the day.",
            QuarrySweepPhase.Sweeping => "Crew collecting drops before they disappear.",
            _ => null
        };
        if (status == null) return;
        if (kind == "field") FieldStatus(cart, status);
        if (kind == "ruins" && cart.Ruins.Status != status)
        { cart.Ruins.Status = status; cart.MarkDirty(true); }
    }

    private IEnumerable<EntityItem> FindOtherWorkCrewDrops(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        string kind, RuinSurvey? survey)
    {
        var world = serverApi!.World;
        float radius = survey?.Radius ?? GetWorkCartRadius(fox);
        var center = cart.Pos.ToVec3d().Add(.5, .5, .5);
        string key = WorkCartPositionKey(cart.Pos);
        return world.GetEntitiesAround(center, radius + (kind == "logging" ? 8 : 2), world.BlockAccessor.MapSizeY,
            candidate => candidate is EntityItem item && item.Alive && item.Pos.Dimension == cart.Pos.dimension
                && item.Itemstack?.StackSize > 0 && !CompanionPickupPolicy.IsCorpse(item.Itemstack.Collectible?.GetType()))
            .OfType<EntityItem>().Where(item => kind switch
            {
                "logging" => IsInsideWorkCartHorizontalRadius(item, center, radius + 8)
                    && IsLoggingDebris(item.Itemstack) && !IsSuspendedTreeDebris(item),
                "ruins" => survey != null && survey.Sites.Any(site => InRuinArea(site, item.Pos.AsBlockPos, 4))
                    && RuinBlockSafe(fox, survey, item.Pos.AsBlockPos, false)
                    && (cart.Ruins.TakeBlocks || !item.Attributes.GetBool(RuinDiscardKey) && !item.Attributes.GetBool(RuinStructuralDropKey)),
                _ => IsInsideWorkCartHorizontalRadius(item, center, radius + 2)
                    && item.Attributes.GetString(QuarryDropOriginKey) == key
            });
    }

    private bool CanStartOtherWorkCrewProduction(Entity fox, BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record)
    {
        ReviewOtherWorkCrew(fox, cart, record);
        return cart.QuarrySweep.Phase == QuarrySweepPhase.Working
            && cart.QuarrySweep.ProductionWorkers < cart.QuarrySweep.MinerLimit;
    }

    internal bool CanContinueWorkCrewLogging(Entity fox, BlockPos pos)
    {
        if (!TryGetOtherWorkCrew(fox, out var cart, out var record) || cart == null || record?.Kind != "logging"
            || !cart.Pos.Equals(pos)) return false;
        ReviewOtherWorkCrew(fox, cart, record);
        return cart.QuarrySweep.Phase == QuarrySweepPhase.Working
            && cart.QuarrySweep.ProductionWorkers <= cart.QuarrySweep.MinerLimit;
    }

    private bool TryCreateOtherWorkCrewPickup(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        FoxWorkCartRecord record, out FoxStoragePlan? plan, bool idle = false)
    {
        plan = null;
        if (!CanUseOtherWorkCrew(fox, cart) || HasFoxStorageCargo(fox)
            || !IsInsideWorkCartHorizontalRadius(fox, cart.Pos.ToVec3d().Add(.5, .5, .5), GetWorkCartRadius(fox)))
            return false;
        ReviewOtherWorkCrew(fox, cart, record);
        var sweep = cart.QuarrySweep;
        if (sweep.Phase == QuarrySweepPhase.Closed) return false;
        // Native dig/ruin/field/logging plans still run when the production side
        // has a slot. The storage coordinator picks up debris when a hauler is needed.
        if (!idle && sweep.Phase == QuarrySweepPhase.Working && sweep.ProductionWorkers < sweep.MinerLimit
            && AllowsWellbeingDuty(fox, demanding: true)) return false;
        var world = serverApi!.World;
        long now = world.ElapsedMilliseconds;
        var owner = GetCompanionBlockAccessPlayer(fox);
        if (owner == null) return false;
        foreach (var item in cart.QuarryDebris.Select(world.GetEntityById).OfType<EntityItem>()
            .Where(item => item.Alive && item.Itemstack?.StackSize > 0
                && now - item.itemSpawnedMilliseconds >= 1500 && !sweep.RetryAfter.ContainsKey(item.EntityId)
                && cart.QuarryFailedDebris.GetValueOrDefault(item.EntityId) <= now)
            .OrderBy(item => sweep.Phase != QuarrySweepPhase.Working || QuarryDropTimeLeft(item, now) <= QuarryDropLifetime(item) / 2
                ? Math.Floor(QuarryDropTimeLeft(item, now) / 20) : double.MaxValue)
            .ThenBy(item => item.Pos.SquareDistanceTo(fox.Pos)))
        {
            if (droppedItemReservations.TryGetValue(item.EntityId, out long holder) && holder != fox.EntityId
                || !AllowsWellbeingCargo(fox, item.Itemstack)
                || world.Claims.TestAccess(owner, item.Pos.AsBlockPos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted
                || ShouldLeaveStoneForQuarryBuffer(fox, item)) continue;
            bool ruin = record.Kind == "ruins";
            var preview = ruin ? item.Itemstack : GetDroppedItemPickupPreview(fox, item);
            if (preview == null || !TryGetFoxStorage(fox, out var target, preview) || target == null) continue;
            droppedItemReservations[item.EntityId] = fox.EntityId;
            plan = new FoxStoragePlan
            {
                WorkCrewCartPos = cart.Pos.Copy(), RuinCartPos = ruin ? cart.Pos.Copy() : null,
                RuinAction = ruin ? "pickup" : "", ItemEntityId = item.EntityId, ItemTarget = item.Pos.XYZ.Clone(),
                StoragePos = target, StorageTarget = GetFoxStorageApproachTarget(fox, target)
            };
            return true;
        }
        return false;
    }

    internal bool IsWorkCrewHaulDue(Entity fox)
    {
        if (!TryGetOtherWorkCrew(fox, out var cart, out _) || cart == null) return false;
        var sweep = cart.QuarrySweep;
        return sweep.Phase is QuarrySweepPhase.Sweeping or QuarrySweepPhase.Closing
            || sweep.Phase == QuarrySweepPhase.Working && cart.QuarryDebris.Count > 0
                && sweep.ProductionWorkers >= sweep.MinerLimit;
    }

    internal bool CanTakeWorkCrewPickup(Entity fox, FoxStoragePlan plan)
    {
        if (plan.WorkCrewCartPos == null) return true;
        return TryGetOtherWorkCrew(fox, out var cart, out var record) && cart?.Pos.Equals(plan.WorkCrewCartPos) == true
            && record != null && CanUseOtherWorkCrew(fox, cart)
            && serverApi!.World.GetEntityById(plan.ItemEntityId) is EntityItem item
            && GetCompanionBlockAccessPlayer(fox) is { } owner
            && serverApi.World.Claims.TestAccess(owner, item.Pos.AsBlockPos, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted;
    }

    internal void FinishWorkCrewPickup(Entity fox, FoxStoragePlan plan, bool failed)
    {
        if (!failed || plan.WorkCrewCartPos == null || serverApi?.World.GetEntityById(plan.ItemEntityId) is not EntityItem { Alive: true } item
            || !TryGetOtherWorkCrew(fox, out var cart, out _) || cart?.Pos.Equals(plan.WorkCrewCartPos) != true) return;
        RecordQuarryDebrisFailure(cart, item, serverApi.World.ElapsedMilliseconds, 4000);
    }

    internal void RecordOtherWorkCrewDeposit(Entity fox, int count)
    {
        if (count > 0 && TryGetOtherWorkCrew(fox, out var cart, out _) && cart != null)
            RecordQuarryDeposit(cart, count);
    }

    private void WithWorkCrewDropOrigin(BlockEntityFeralKinshipWorkCart cart, Action action)
    {
        var previous = activeQuarryCut;
        activeQuarryCut = cart;
        try { action(); }
        finally { activeQuarryCut = previous; }
    }
}

