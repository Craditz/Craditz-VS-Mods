#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private const string BackpackSupplyItemKey = "feralKinshipBackpackSupplyItem";
    internal const string SupplyLocalSearch = "supply-local-search";
    private const string SupplyRemoteSearch = "supply-remote-search";
    internal const string SupplyWalkBack = "supply-walk-back";
    private const long SupplyRouteTimeoutMs = 60_000;
    private const float SupplyHandoffRadius = 2.5f;
    private readonly Dictionary<long, SupplyRoute> supplyRoutes = new();

    private sealed class SupplyRoute
    {
        internal readonly HashSet<BlockPos> VisitedStorage = new();
        internal BlockPos? Storage;
        internal long NextChunkRequestAt;
    }

    private SupplyRoute GetSupplyRoute(Entity animal)
    {
        if (!supplyRoutes.TryGetValue(animal.EntityId, out SupplyRoute? route))
        {
            route = new SupplyRoute();
            supplyRoutes.Add(animal.EntityId, route);
        }
        return route;
    }

    internal static bool IsSupplySearch(string phase) => phase is SupplyLocalSearch or SupplyRemoteSearch;

    private static bool IsSupplyFetch(ITreeAttribute status) =>
        !string.IsNullOrEmpty(status.GetString(BackpackSupplyItemKey, string.Empty));

    internal void RequestCompanionSupplies(Entity companion, string item, SupplyAmount amount)
    {
        if (!ReferenceEquals(clientApi?.World.GetEntityById(companion.EntityId), companion)) return;
        clientChannel?.SendPacket(new CompanionBackpackRequestPacket
        {
            TargetEntityId = companion.EntityId,
            Action = CompanionBackpackAction.BringSupplies,
            SupplyItem = item,
            SupplyQuantity = (int)amount
        });
    }

    private void StartSupplyFetch(IServerPlayer owner, Entity animal, SupplyChoice choice, SupplyAmount amount)
    {
        if (serverApi == null || packRepository?.CanCheckpointRecovery != true) return;
        EntityBehaviorFeralKinshipFoxSocial? behavior = animal.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>();
        var contents = behavior?.CompanionBackpackContents;
        if (behavior?.HasCompanionBackpack != true || contents == null
            || !contents.Any(slot => slot.Empty || slot.StackSize < slot.Itemstack!.Collectible.MaxStackSize))
        {
            NotifySupply(owner, animal, "notice-supply-needs-room");
            return;
        }

        string foxId = GetDomesticationStatus(animal)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        if (!BackpackDeliveryBodyAvailable(animal) || animal.Teleporting || HasFoxStorageJob(animal)
            || HasActiveWorkCartDuty(animal)
            || !packRepository.TryGetRecord(foxId, out FoxPackRecordV2? row) || row == null
            || row.EntityId != animal.EntityId || row.Archived || row.MissingContentArchive?.Active == true
            || packRepository.GetExpeditionForMember(row.OwnerUid, foxId) != null
            || !string.IsNullOrEmpty(row.PendingDepartureStatus) || !string.IsNullOrEmpty(row.PendingReturnStatus)
            || RecoveryPackActionBlocker(row, animal).Length != 0
            || animal is EntityAgent { MountedOn: not null }
            || serverApi.World.AllOnlinePlayers.Any(p => p.Entity?.MountedOn?.MountSupplier?.OnEntity == animal))
        {
            NotifySupply(owner, animal, "notice-supply-busy");
            return;
        }

        BlockPos? cart = GetActiveCairnPosition(owner.PlayerUID, discoverNearby: true);
        if (cart == null || cart.dimension != animal.Pos.Dimension
            || !GetSupplyStorageRecords(owner.PlayerUID, cart).Any())
        {
            NotifySupply(owner, animal, "notice-supply-no-storage");
            return;
        }

        double radius = GetOwnerCampRadius(owner.PlayerUID, cart);
        bool local = SupplyIsInCamp(owner.Entity, cart, radius) && SupplyIsInCamp(animal, cart, radius);
        supplyRoutes.Remove(animal.EntityId);
        // A negative amount remembers the requested tier until we know the
        // actual collectible's max stack size. The positive roll is then fixed.
        int pendingQuantity = -1 - (int)amount;
        BeginBackpackTransport(owner, animal, behavior, cart, local ? SupplyLocalSearch : "home",
            returnToPlayer: true, startingCount: pendingQuantity, supplyItem: choice.Key);
        NotifySupply(owner, animal, "notice-supply-started");
    }

    private static bool SupplyIsInCamp(Entity entity, BlockPos cart, double radius)
    {
        BlockPos point = entity.Pos.AsBlockPos;
        return CompanionCampBounds.Contains(point.X, point.Z, point.dimension, cart.X, cart.Z, cart.dimension, radius);
    }

    internal bool PreferSupplyDepartureHandoff(Entity animal)
    {
        ITreeAttribute? status = GetDomesticationStatus(animal);
        if (status == null || !IsSupplyFetch(status)) return false;
        BlockPos cart = GetBackpackCart(status);
        return !SupplyIsInCamp(animal, cart, GetOwnerCampRadius(GetCompanionOwnerUid(animal), cart));
    }

    private IEnumerable<FoxPackAmenityRecord> GetSupplyStorageRecords(string ownerUid, BlockPos cart)
    {
        double radius = GetOwnerCampRadius(ownerUid, cart);
        return packRepository!.GetAmenitiesForOwner(ownerUid).Where(record =>
            record.Kind is "storage" or "storage-target" && IsStorageRoutingEnabled(record)
            && IsWithinStorageRoutingScope(record, cart, radius));
    }

    private IInventory? ResolveSupplyStorage(IServerPlayer owner, BlockPos cart, BlockPos pos)
    {
        if (serverApi == null || packRepository?.GetAmenity(pos) is not FoxPackAmenityRecord record
            || !packRepository.SamePack(record.OwnerUid, owner.PlayerUID)
            || record.Kind is not ("storage" or "storage-target")
            || !IsStorageRoutingEnabled(record)
            || !IsWithinStorageRoutingScope(record, cart, GetOwnerCampRadius(owner.PlayerUID, cart))
            || serverApi.World.Claims.TestAccess(owner, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted)
            return null;

        var blocks = serverApi.World.BlockAccessor;
        if (blocks.GetChunkAtBlockPos(pos) == null
            || blocks.GetBlockEntity(pos) is not BlockEntity blockEntity
            || blockEntity is not IBlockEntityContainer container
            || !FoxStorageRouting.IsSupportedStorageTarget(blocks.GetBlock(pos), blockEntity)) return null;
        try
        {
            IInventory? inventory = container.Inventory;
            return inventory?.TakeLocked == false ? inventory : null;
        }
        catch (Exception)
        {
            // Some modded block entities only expose an inventory during placement.
            return null;
        }
    }

    private bool TryResolveSupplyTarget(Entity animal, ITreeAttribute status, string phase, out Vec3d? target)
    {
        target = null;
        if (serverApi == null || GetOnlineBackpackOwner(animal) is not IServerPlayer owner) return false;
        BlockPos cart = GetBackpackCart(status);
        if (phase == SupplyWalkBack)
        {
            if (SupplyIsInCamp(owner.Entity, cart, GetOwnerCampRadius(owner.PlayerUID, cart)))
            {
                target = owner.Entity.Pos.XYZ;
                return true;
            }
            if (owner.Entity.Pos.Dimension == cart.dimension) BeginTimedSupplyReturn(animal, status);
            return false;
        }

        SupplyChoice? choice = CompanionSupplyRequest.Find(status.GetString(BackpackSupplyItemKey));
        if (choice == null || !cart.Equals(GetActiveCairnPosition(owner.PlayerUID)))
        {
            FinishSupplyPickup(animal, status, phase);
            return false;
        }

        SupplyRoute route = GetSupplyRoute(animal);
        bool waiting = false;
        long now = UtcNowMs();
        bool requestChunks = now >= route.NextChunkRequestAt;
        foreach (BlockPos pos in GetSupplyStorageRecords(owner.PlayerUID, cart)
                     .Select(record => new BlockPos(record.X, record.Y, record.Z, record.Dimension))
                     .OrderBy(pos => animal.Pos.SquareDistanceTo(pos.ToVec3d())))
        {
            if (route.VisitedStorage.Contains(pos)) continue;
            if (serverApi.World.BlockAccessor.GetChunkAtBlockPos(pos) == null)
            {
                waiting = true;
                if (requestChunks) RequestBackpackStorageChunk(pos);
                continue;
            }
            IInventory? inventory = ResolveSupplyStorage(owner, cart, pos);
            if (inventory?.Any(slot => choice.Matches(slot) && slot.CanTake()) != true) continue;
            if (!TryGetFoxStorageApproachTarget(animal, pos, out target))
            {
                LogBackpackDelivery(animal, "supply-no-approach", $"storage={pos}");
                continue;
            }
            route.Storage = pos;
            LogBackpackDelivery(animal, "supply-target", $"storage={pos} item={choice.Key}");
            return true;
        }

        if (waiting)
        {
            if (requestChunks) route.NextChunkRequestAt = now + BackpackChunkWakeRetryMs;
            return false;
        }
        FinishSupplyPickup(animal, status, phase);
        return false;
    }

    private void OnSupplyFetchArrived(Entity animal, ITreeAttribute status, string phase)
    {
        if (phase == SupplyWalkBack)
        {
            if (GetOnlineBackpackOwner(animal) is IServerPlayer owner
                && animal.Pos.Dimension == owner.Entity.Pos.Dimension
                && animal.Pos.SquareDistanceTo(owner.Entity.Pos.XYZ) <= SupplyHandoffRadius * SupplyHandoffRadius)
                FinishSupplyFetch(animal, status, true);
            return;
        }

        SupplyRoute route = GetSupplyRoute(animal);
        BlockPos? pos = route.Storage;
        route.Storage = null;
        if (pos == null) return;
        route.VisitedStorage.Add(pos);
        if (serverApi == null || GetOnlineBackpackOwner(animal) is not IServerPlayer requester
            || TryGetFoxStorageApproachTarget(animal, pos, out _) == false
            || animal.Pos.Dimension != pos.dimension
            || animal.Pos.SquareDistanceTo(pos.ToVec3d().Add(.5, 0, .5)) > 16) return;
        BlockPos cart = GetBackpackCart(status);
        if (!cart.Equals(GetActiveCairnPosition(requester.PlayerUID))) return;

        SupplyChoice? choice = CompanionSupplyRequest.Find(status.GetString(BackpackSupplyItemKey));
        IInventory? inventory = ResolveSupplyStorage(requester, cart, pos);
        EntityBehaviorFeralKinshipFoxSocial? behavior = animal.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>();
        InventoryGeneric? bag = behavior?.CompanionBackpackContents;
        if (choice == null || inventory == null || bag == null || bag.Count == 0) return;

        int count = status.GetInt(BackpackDeliveryMovedItemCountKey);
        int goal = status.GetInt(BackpackDeliveryStartingItemCountKey);
        if (goal < 0 && inventory.FirstOrDefault(slot => choice.Matches(slot) && slot.CanTake()) is ItemSlot first)
        {
            var (min, max) = CompanionSupplyRequest.QuantityRange((SupplyAmount)(-1 - goal),
                first.Itemstack!.Collectible.MaxStackSize);
            goal = (int)animal.World.Rand.NextInt64(min, (long)max + 1);
            status.SetInt(BackpackDeliveryStartingItemCountKey, goal);
        }
        if (goal <= 0) return;

        // This callback runs on the server thread. Unlock only the put side
        // while using the game's normal slot transfer and stack merging rules.
        bag.PutLocked = false;
        try
        {
            foreach (ItemSlot slot in inventory)
            {
                if (count >= goal) break;
                if (!choice.Matches(slot) || !slot.CanTake()) continue;
                foreach (ItemSlot target in bag.OrderBy(target => target.Empty))
                {
                    if (count >= goal || slot.Empty) break;
                    TransferSupplyToBag(animal.World, slot, target, goal, status, ref count);
                }
            }
        }
        catch (Exception error)
        {
            // Do not replay storage access after a third-party slot callback
            // fails. Reconcile the native bag and return anything already moved.
            behavior!.FlushCompanionBackpackContents();
            serverApi.Logger.Error("[Companions] Supply pickup interrupted for {0}: {1}", animal.EntityId, error);
            FinishSupplyPickup(animal, status, phase);
            return;
        }
        finally
        {
            bag.PutLocked = IsCompanionTransportBusy(animal);
        }
        PersistCompanionBackpack(animal);
        packRepository?.Save();
        LogBackpackDelivery(animal, "supply-picked-up", $"storage={pos} collected={count} requested={goal}");
        if (count >= goal || !bag.Any(slot => slot.Empty || slot.StackSize < slot.Itemstack!.Collectible.MaxStackSize))
            FinishSupplyPickup(animal, status, phase);
    }

    private static void TransferSupplyToBag(IWorldAccessor world, ItemSlot source, ItemSlot destination,
        int goal, ITreeAttribute status, ref int count)
    {
        ItemStack? stack = source.Itemstack;
        if (stack == null || !source.CanTake() || !destination.CanTakeFrom(source)
            || destination.Inventory?.CanContain(destination, source) == false) return;

        int quantity = Math.Min(goal - count, Math.Min(source.StackSize, Math.Min(
            stack.Collectible.MaxStackSize - destination.StackSize, destination.GetRemainingSlotSpace(stack))));
        if (quantity <= 0) return;

        // Use native stack merging on copies. Native full-stack extraction
        // can notify the source inventory before publishing the destination.
        // Publish both slots before either native inventory receives an event.
        var stagedSource = new DummySlot(stack.Clone());
        var stagedDestination = new DummySlot(destination.Itemstack?.Clone());
        int moved = stagedSource.TryPutInto(world, stagedDestination, quantity);
        if (moved <= 0) return;

        var extracted = stack.GetEmptyClone();
        extracted.StackSize = moved;
        source.Itemstack = stagedSource.Itemstack;
        destination.Itemstack = stagedDestination.Itemstack;
        count += moved;
        status.SetInt(BackpackDeliveryMovedItemCountKey, count);
        try { source.OnItemSlotModified(extracted); }
        finally { destination.MarkDirty(); }
    }

    private void FinishSupplyPickup(Entity animal, ITreeAttribute status, string phase)
    {
        LogBackpackDelivery(animal, "supply-search-ended",
            $"collected={status.GetInt(BackpackDeliveryMovedItemCountKey)} requested={status.GetInt(BackpackDeliveryStartingItemCountKey)}");
        supplyRoutes.Remove(animal.EntityId);
        if (phase == SupplyLocalSearch)
            SetBackpackDeliveryPhase(animal, status, SupplyWalkBack);
        else
            BeginTimedSupplyReturn(animal, status);
    }

    private void BeginTimedSupplyReturn(Entity animal, ITreeAttribute status)
    {
        status.SetLong(BackpackReturnDueUtcMsKey, 0);
        status.SetLong(BackpackReturnRetryUntilUtcMsKey, 0);
        status.SetBool(BackpackReturnSnapshotTakenKey, false);
        SetBackpackDeliveryPhase(animal, status, "wait-return");
        ScheduleBackpackReturn(animal, status);
    }

    private void FinishSupplyFetch(Entity animal, ITreeAttribute status, bool returned)
    {
        string result = !returned ? "notice-supply-return-failed"
            : status.GetInt(BackpackDeliveryMovedItemCountKey) <= 0 ? "notice-supply-empty"
            : status.GetInt(BackpackDeliveryMovedItemCountKey) < status.GetInt(BackpackDeliveryStartingItemCountKey)
                ? "notice-supply-partial" : "notice-supply-ready";

        IServerPlayer? owner = GetOnlineBackpackOwner(animal);
        if (owner != null) NotifySupply(owner, animal, result);
        status.SetString(BackpackLastDeliverySummaryKey, CompanionLang.Get(result, GetFoxDisplayName(animal)));
        CancelBackpackDelivery(animal, restorePreviousActivity: returned);
    }

    private static void NotifySupply(IServerPlayer owner, Entity animal, string key) =>
        owner.SendMessage(GlobalConstants.GeneralChatGroup, CompanionLang.For(owner, key, GetFoxDisplayName(animal)),
            EnumChatType.Notification);
}
