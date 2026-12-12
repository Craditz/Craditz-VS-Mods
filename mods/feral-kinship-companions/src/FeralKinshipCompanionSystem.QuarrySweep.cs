#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal enum QuarrySweepPhase { Working, Sweeping, Closing, Closed }

internal sealed class QuarrySweep
{
    internal QuarrySweepPhase Phase;
    internal long ReviewAt;
    internal long FirstReview;
    internal int MinerLimit;
    internal int ReadyToMine;
    internal int ProductionWorkers;
    internal int HaulerTarget;
    internal long ReduceHaulersAt;
    internal long LastCrewReview;
    internal readonly Queue<(long Time, double Seconds)> HaulTime = new();
    internal long StorageCheckAt;
    internal bool StorageBlocked;
    internal readonly Queue<(long Time, int Count)> Deposits = new();
    internal readonly Dictionary<long, int> RouteFailures = new();
    internal readonly Dictionary<long, HashSet<BlockPos>> FailedStands = new();
    internal readonly Dictionary<long, long> RetryAfter = new();
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string QuarryDropOriginKey = "feralKinshipQuarryDropOrigin";
    private const int QuarryDropRim = 3;
    private BlockEntityFeralKinshipWorkCart? activeQuarryCut;

    private void MarkQuarryDropOrigin(Entity entity)
    {
        if (activeQuarryCut is { } cart && entity is EntityItem item && item.Pos.Dimension == cart.Pos.dimension)
            item.Attributes.SetString(QuarryDropOriginKey, WorkCartPositionKey(cart.Pos));
    }

    private bool IsQuarryDropInRange(BlockEntityFeralKinshipWorkCart cart, EntityItem item, BlockPos at)
    {
        var q = cart.Quarry;
        if (q.Contains(at.X, at.Z)) return true;
        return at.X >= q.MinX - QuarryDropRim && at.X <= q.MaxX + QuarryDropRim
            && at.Z >= q.MinZ - QuarryDropRim && at.Z <= q.MaxZ + QuarryDropRim
            && item.Attributes.GetString(QuarryDropOriginKey) == WorkCartPositionKey(cart.Pos);
    }

    private bool CanQuarryReachDrop(BlockEntityFeralKinshipWorkCart cart, EntityItem item, BlockPos at)
        => at.dimension == cart.Pos.dimension && IsQuarryDropInRange(cart, item, at)
            && IsRecoverableQuarryDrop(cart, at);

    private static double QuarryDropLifetime(EntityItem item)
    {
        float timer = item.GetBehavior<EntityBehaviorDespawn>()?.DespawnSeconds ?? 600;
        // The vanilla behavior adds up to 5 percent jitter to its configured timer.
        var properties = item.Properties.Server?.BehaviorsAsJsonObj?
            .FirstOrDefault(entry => entry["code"].AsString() == "despawn");
        float configured = properties?["minSeconds"].AsFloat(600) ?? 600;
        if (!float.IsFinite(timer) || timer <= 0) return 600d;
        if (configured <= 0 || !float.IsFinite(configured)) return timer;
        float vanillaTimer = configured + (float)(item.EntityId / 5.0 % (configured / 20));
        return Math.Abs(timer - vanillaTimer) < .01f ? configured : timer;
    }

    private static double QuarryDropAge(EntityItem item, long now)
    {
        double nativeAge = item.GetBehavior<EntityBehaviorDespawn>()?.DeathTime ?? 0;
        return Math.Max(nativeAge, (now - item.itemSpawnedMilliseconds) / 1000d);
    }

    private static double QuarryDropTimeLeft(EntityItem item, long now)
        => QuarryDropLifetime(item) - QuarryDropAge(item, now);

    private void ReviewQuarrySweep(Entity fox, BlockEntityFeralKinshipWorkCart cart, long now)
    {
        var sweep = cart.QuarrySweep;
        if (now < sweep.ReviewAt) return;
        sweep.ReviewAt = now + 1000;
        if (sweep.FirstReview == 0) sweep.FirstReview = now;
        var world = serverApi!.World;
        var owner = GetCompanionBlockAccessPlayer(fox);
        if (owner == null) return;
        UpdateQuarryDebris(fox, cart, now);
        foreach (var id in sweep.RetryAfter.Where(entry => entry.Value <= now).Select(entry => entry.Key).ToArray())
        {
            sweep.RetryAfter.Remove(id);
            sweep.FailedStands.Remove(id);
        }
        foreach (var id in sweep.RouteFailures.Keys.Concat(sweep.FailedStands.Keys)
                     .Where(id => world.GetEntityById(id) is not EntityItem { Alive: true }).Distinct().ToArray())
        {
            sweep.RouteFailures.Remove(id);
            sweep.FailedStands.Remove(id);
        }

        var debris = cart.QuarryDebris.Select(id => world.GetEntityById(id)).OfType<EntityItem>()
            .Where(item => item.Alive && item.Itemstack?.StackSize > 0
                && !sweep.RetryAfter.ContainsKey(item.EntityId)
                && world.Claims.TestAccess(owner, item.Pos.AsBlockPos, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted)
            .ToArray();
        var crew = ReadQuarryCrew(cart, now);
        UpdateWorkCrewSchedule(fox, cart, debris, crew, null, cart.QuarryJobs.Count > 0, now,
            item => cart.MiningMode
                ? IsRecoverableQuarryDrop(cart, item.Pos.AsBlockPos)
                : CanQuarryReachDrop(cart, item, item.Pos.AsBlockPos));
        if (!cart.MiningMode && sweep.Phase == QuarrySweepPhase.Working && now >= sweep.StorageCheckAt)
        {
            ItemStack? stone = MakeQuarryOutputPreview(cart);
            sweep.StorageBlocked = stone != null && !TryGetFoxStorage(fox, out _, stone, requireFullStack: false);
            sweep.StorageCheckAt = now + 3000;
        }

        if (sweep.Phase != QuarrySweepPhase.Working || sweep.StorageBlocked)
            SetQuarrySweepStatus(cart, sweep.StorageBlocked ? "Quarry waiting for linked storage with space."
                : sweep.Phase == QuarrySweepPhase.Closed ? "Quarry crew finished for the day."
                : sweep.Phase == QuarrySweepPhase.Closing ? "Quarry crew putting away the day's haul."
                : "Quarry crew collecting drops before they disappear.");
        else if (cart.MiningMode && cart.Mining.Status.StartsWith("Mining crew ", StringComparison.Ordinal))
            SetQuarrySweepStatus(cart, "Mining crew ready to work.");
    }

    private void UpdateWorkCrewSchedule(Entity fox, BlockEntityFeralKinshipWorkCart cart, EntityItem[] debris,
        (int Workers, int ReadyToMine, int ActiveHaulers, int FreeHaulers, bool Carrying) crew,
        int? productionLimit, bool productionActive, long now, System.Func<EntityItem, bool> reachable)
    {
        var sweep = cart.QuarrySweep;
        double haulRate = EstimateQuarryHaulRate(sweep, crew.ActiveHaulers, now);
        int units = debris.Sum(item => item.Itemstack.StackSize);
        UpdateQuarryStaffing(cart, crew.Workers, crew.ReadyToMine, units, haulRate, now, productionLimit);
        double secondsNeeded = EstimateQuarrySweepSeconds(cart, debris, now);
        var calendar = fox.World.Calendar;
        double normalHour = calendar.HoursPerDay / 24d;
        double advance = Math.Clamp(secondsNeeded * calendar.SpeedOfTime * calendar.CalendarSpeedMul / 3600d,
            normalHour, 3 * normalHour);
        bool bedtime = IsCompanionBedtime(fox);
        double bedtimeHour = (19.5 + Math.Max(0, GetFoxPackTalentRank(fox, "later-bedtime"))) * normalHour;
        long day = (long)Math.Floor((calendar.ElapsedHours - calendar.HourOfDay) / calendar.HoursPerDay + .0001);
        long? closingDay = productionLimit == null ? cart.Quarry.LastClosingDay : cart.LastWorkCrewClosingDay;
        if (calendar.HourOfDay >= bedtimeHour - advance && closingDay != day)
        {
            closingDay = day;
            if (productionLimit == null) cart.Quarry.LastClosingDay = day;
            else cart.LastWorkCrewClosingDay = day;
            cart.MarkDirty(true);
        }
        var previous = sweep.Phase;
        if (bedtime || closingDay == day)
        {
            bool afterMidnight = bedtime && calendar.HourOfDay < bedtimeHour;
            sweep.Phase = !afterMidnight && (debris.Length > 0 || crew.Carrying || productionActive)
                ? QuarrySweepPhase.Closing : QuarrySweepPhase.Closed;
        }
        else
        {
            sweep.Phase = IsQuarryDropAtRisk(debris, crew.Workers, crew.FreeHaulers, haulRate, now,
                previous == QuarrySweepPhase.Sweeping, reachable)
                ? QuarrySweepPhase.Sweeping : QuarrySweepPhase.Working;
        }
        if (sweep.Phase != previous) sweep.StorageBlocked = false;
    }

    private (int Workers, int ReadyToMine, int ActiveHaulers, int FreeHaulers, bool Carrying)
        ReadQuarryCrew(BlockEntityFeralKinshipWorkCart cart, long now)
    {
        int workers = 0, ready = 0, busy = 0, free = 0;
        bool carrying = false;
        var assigned = packRepository?.GetWorkCart(cart.Pos)?.AssignedFoxIds;
        if (assigned == null) return default;
        var center = cart.Pos.ToVec3d();
        foreach (Entity worker in loadedFoxes.Values)
        {
            if (worker.Pos.Dimension != cart.Pos.dimension
                || !assigned.Contains(GetDomesticationStatus(worker)?.GetString(FoxIdKey, "") ?? "")) continue;
            bool hasCargo = worker.WatchedAttributes.GetItemstack(QuarryCarryKey)?.StackSize > 0;
            carrying |= hasCargo;
            if (worker.Pos.XYZ.HorizontalSquareDistanceTo(center) > Math.Pow(GetWorkCartRadius(worker), 2)
                || !IsQuarryWorkerAvailable(worker, cart, hauling: true)) continue;
            workers++;
            bool onHaul = hasCargo || worker.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.ActiveTasksBySlot
                .OfType<AiTaskFeralKinshipQuarry>().Any(task => task.IsQuarryHauling(cart)) == true;
            if (onHaul) busy++;
            if (!hasCargo) free++;
            if (!onHaul && IsQuarryWorkerAvailable(worker, cart) && AllowsWellbeingDuty(worker, demanding: true)
                && !IsQuarryShiftOnBreak(cart, worker.EntityId, now)) ready++;
        }
        return (workers, ready, busy, free, carrying);
    }

    private static double EstimateQuarryHaulRate(QuarrySweep sweep, int activeHaulers, long now)
    {
        if (sweep.LastCrewReview != 0 && activeHaulers > 0)
            sweep.HaulTime.Enqueue((now, activeHaulers * Math.Min(2, (now - sweep.LastCrewReview) / 1000d)));
        sweep.LastCrewReview = now;
        const long window = 90000;
        while (sweep.HaulTime.TryPeek(out var sample) && now - sample.Time > window)
            sweep.HaulTime.Dequeue();
        while (sweep.Deposits.TryPeek(out var delivery) && now - delivery.Time > window)
            sweep.Deposits.Dequeue();
        double haulerSeconds = sweep.HaulTime.Sum(sample => sample.Seconds);
        int stored = sweep.Deposits.Sum(delivery => delivery.Count);
        // Start with a short prior so a single delivery cannot swing the whole crew.
        return Math.Clamp((stored + 24d) / (haulerSeconds + 45d), .18, 1.6);
    }

    private static void UpdateQuarryStaffing(BlockEntityFeralKinshipWorkCart cart, int workers, int ready,
        int units, double haulRate, long now, int? productionLimit)
    {
        var sweep = cart.QuarrySweep;
        int picks = productionLimit ?? Enumerable.Range(0, WorkCartAxeInventory.ToolSlotCount)
            .Count(index => cart.Tools.IsUsableTool(cart.Tools[index], 0));
        int maximum = Math.Max(0, workers - 1);
        int baseHaulers = units > 0 ? Math.Clamp(workers - picks, Math.Min(1, maximum), maximum) : 0;
        int target = Math.Clamp((int)Math.Ceiling(units / (haulRate * 75)), baseHaulers, maximum);
        sweep.HaulerTarget = Math.Min(maximum, sweep.HaulerTarget);
        if (target > sweep.HaulerTarget)
        {
            sweep.HaulerTarget = target;
            sweep.ReduceHaulersAt = now + 12000;
        }
        else if (target < sweep.HaulerTarget && now >= sweep.ReduceHaulersAt)
        {
            sweep.HaulerTarget--;
            sweep.ReduceHaulersAt = now + 12000;
        }
        sweep.ReadyToMine = ready;
        sweep.MinerLimit = Math.Min(picks, Math.Min(ready, workers - sweep.HaulerTarget));
    }

    private static bool IsQuarryDropAtRisk(EntityItem[] debris, int workers,
        int freeHaulers, double haulRate, long now, bool alreadySweeping, System.Func<EntityItem, bool> reachable)
    {
        if (workers == 0) return false;
        int urgentUnits = 0;
        int haulersWithOneMiner = Math.Max(1, workers - 1);
        double startDelay = freeHaulers > 0 ? 12 : 25;
        foreach (var item in debris.OrderBy(item => QuarryDropTimeLeft(item, now)))
        {
            double lifetime = QuarryDropLifetime(item);
            double timeLeft = lifetime - QuarryDropAge(item, now);
            // Compare real pickup slack. A large pile alone can add haulers,
            // but an all-hands pause needs an actual approaching deadline.
            double horizon = Math.Clamp(lifetime * .18, 10, 90) + (alreadySweeping ? 8 : 0);
            if (timeLeft > horizon) continue;
            if (!reachable(item)) continue;
            urgentUnits += item.Itemstack.StackSize;
            double margin = Math.Clamp(lifetime * .12, 8, 45);
            if (timeLeft <= startDelay + margin + urgentUnits / (haulRate * haulersWithOneMiner))
                return true;
        }
        return false;
    }

    private ItemStack? MakeQuarryOutputPreview(BlockEntityFeralKinshipWorkCart cart)
    {
        string rock = QuarryStackRock(cart.Tools[4].Itemstack);
        if (rock.Length == 0) rock = cart.Quarry.PreferredRock;
        if (rock.Length == 0) return null;
        var item = serverApi!.World.GetItem(new AssetLocation("game:stone-" + rock));
        return item == null ? null : new ItemStack(item);
    }

    private double EstimateQuarrySweepSeconds(BlockEntityFeralKinshipWorkCart cart, EntityItem[] debris, long now)
    {
        if (debris.Length == 0) return 0;
        var sweep = cart.QuarrySweep;
        const long window = 90000;
        while (sweep.Deposits.TryPeek(out var delivery) && now - delivery.Time > window)
            sweep.Deposits.Dequeue();
        double observedSeconds = Math.Clamp((now - sweep.FirstReview) / 1000d, 30, window / 1000d);
        // Use delivery throughput so the estimate accounts for the walk to storage.
        // Budget extra hands for the cleanup without assuming an instant increase.
        int units = debris.Sum(item => item.Itemstack.StackSize);
        double rate = Math.Max(.5, sweep.Deposits.Sum(entry => entry.Count) / observedSeconds * 1.4);
        return 20 + units / rate;
    }

    private void RecordQuarryDeposit(BlockEntityFeralKinshipWorkCart cart, int count)
    {
        if (count <= 0) return;
        cart.QuarrySweep.Deposits.Enqueue((serverApi!.World.ElapsedMilliseconds, count));
    }

    private void SetQuarrySweepStatus(BlockEntityFeralKinshipWorkCart cart, string status)
    {
        if (cart.MiningMode) status = status.Replace("Quarry", "Mining", StringComparison.Ordinal);
        if ((cart.MiningMode ? cart.Mining.Status : cart.Quarry.Status) == status) return;
        SetCartMaterialStatus(cart, status);
    }

    private void RecordQuarryDebrisFailure(BlockEntityFeralKinshipWorkCart cart, EntityItem item,
        long now, int cooldown, BlockPos? failedStand = null)
    {
        long id = item.EntityId;
        cart.QuarryFailedDebris[id] = now + cooldown;
        var sweep = cart.QuarrySweep;
        if (failedStand != null)
        {
            if (!sweep.FailedStands.TryGetValue(id, out var stands)) sweep.FailedStands[id] = stands = new();
            stands.Add(failedStand);
        }
        int failures = sweep.RouteFailures.GetValueOrDefault(id) + 1;
        if (failures < 3)
        {
            sweep.RouteFailures[id] = failures;
            return;
        }
        sweep.RouteFailures.Remove(id);
        sweep.RetryAfter[id] = now + (long)Math.Clamp(QuarryDropLifetime(item) * 250, 5000, 90000);
        ReportCartFinding(cart, item.Pos.AsBlockPos, "Unreachable work cart drop. Clear the route so the crew can collect it.");
    }
}

