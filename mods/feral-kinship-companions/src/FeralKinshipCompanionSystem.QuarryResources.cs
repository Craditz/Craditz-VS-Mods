#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private static void SetCartMaterialStatus(BlockEntityFeralKinshipWorkCart cart, string status)
    {
        cart.Quarry.Status = status;
        if (cart.MiningMode) cart.Mining.Status = status;
        cart.MarkDirty(true);
    }

    private static bool QuarryBufferHas(BlockEntityFeralKinshipWorkCart cart, string rock, int count)
        => cart.Tools.QuarryMode && cart.Tools[4].Itemstack?.Collectible?.Code.ToString() == "game:stone-" + rock
            && cart.Tools[4].StackSize >= count;

    private static string QuarryStackRock(ItemStack? stack) =>
        WorkCartAxeInventory.IsRock(stack) ? stack!.Collectible.Code.Path[6..] : "";

    private static bool QuarryCanBuildWith(BlockEntityFeralKinshipWorkCart cart, string rock) =>
        rock.Length > 0
        && cart.Api.World.GetBlock(new AssetLocation("game:cobblestone-" + rock))?.Id > 0
        && cart.Api.World.GetBlock(new AssetLocation("game:cobblestonestairs-" + rock + "-up-north-free"))?.Id > 0;

    private static bool CanReplaceQuarryBuffer(BlockEntityFeralKinshipWorkCart cart, ItemStack? stack) =>
        !cart.MiningMode && stack?.StackSize >= 8
        && QuarryStackRock(stack) != QuarryStackRock(cart.Tools[4].Itemstack)
        && (cart.Tools[4].StackSize < 8 || !QuarryCanBuildWith(cart, QuarryStackRock(cart.Tools[4].Itemstack)))
        && QuarryCanBuildWith(cart, QuarryStackRock(stack));

    private static int QuarryBufferRoom(BlockEntityFeralKinshipWorkCart cart, ItemStack? stack)
    {
        if (!cart.Tools.QuarryMode || stack == null || !cart.Tools.Accepts(4, stack)) return 0;
        ItemSlot buffer = cart.Tools[4];
        string rock = QuarryStackRock(stack);
        if (cart.MiningMode ? rock != cart.Quarry.PreferredRock : !QuarryCanBuildWith(cart, rock)) return 0;
        return buffer.CanTakeFrom(new DummySlot(stack)) ? buffer.GetRemainingSlotSpace(stack) : 0;
    }

    private bool IsRecoverableQuarryDrop(BlockEntityFeralKinshipWorkCart cart, BlockPos target)
    {
        if (serverApi!.World.BlockAccessor.GetChunkAtBlockPos(target) == null) return false;
        if (cart.MiningMode) return true;
        var point = new QuarryPoint(target.X, target.Y, target.Z);
        var quarry = cart.Quarry;
        return quarry.WasExcavated(point) || quarry.IsStructure(point) || QuarryOpenToSky(target, quarry);
    }

    private bool ShouldLeaveStoneForQuarryBuffer(Entity fox, EntityItem item)
    {
        if (serverApi == null || packRepository?.Loaded != true || !WorkCartAxeInventory.IsRock(item.Itemstack)
            || GetCompanionBlockAccessPlayer(fox) is not { } owner)
            return false;
        var target = item.Pos.AsBlockPos;
        var world = serverApi.World;
        foreach (var record in packRepository.GetWorkCartsForOwner(owner.PlayerUID))
        {
            if (record.Kind != "quarrying" || record.Dimension != target.dimension || record.AssignedFoxIds.Count == 0) continue;
            var position = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            if (world.BlockAccessor.GetBlockEntity(position) is not BlockEntityFeralKinshipWorkCart cart
                || !cart.Quarry.Started || !cart.Quarry.Enabled || cart.Quarry.UnreadablePayload != null
                || !IsQuarryDropInRange(cart, item, target)
                || cart.QuarryFailedDebris.GetValueOrDefault(item.EntityId) > world.ElapsedMilliseconds
                || (QuarryBufferRoom(cart, item.Itemstack) <= 0 && !CanReplaceQuarryBuffer(cart, item.Itemstack))
                || world.Claims.TestAccess(owner, position, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted)
                continue;
            if (IsRecoverableQuarryDrop(cart, target)) return true;
        }
        return false;
    }

    private bool QuarryContainerAllowed(Entity fox, BlockPos pos, bool deposit, ItemStack? stack,
        out IInventory? inventory, out BlockEntity? entity)
    {
        inventory = null; entity = null;
        if (serverApi == null || packRepository == null || pos.dimension != fox.Pos.Dimension
            || serverApi.World.BlockAccessor.GetChunkAtBlockPos(pos) == null) return false;
        string ownerUid = GetDomesticationStatus(fox)?.GetString("owner", "") ?? "";
        var owner = serverApi.World.PlayerByUid(ownerUid);
        var record = packRepository.GetAmenity(pos);
        if (owner == null || record?.OwnerUid != ownerUid || !IsStorageRoutingEnabled(record)
            || serverApi.World.Claims.TestAccess(owner, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted
            || (deposit && stack != null && !StorageRoutingAccepts(record, stack))) return false;
        entity = serverApi.World.BlockAccessor.GetBlockEntity(pos);
        if (!FoxStorageRouting.IsSupportedStorageTarget(serverApi.World.BlockAccessor.GetBlock(pos), entity)
            || entity is not IBlockEntityContainer container) return false;
        inventory = container.Inventory;
        return inventory != null;
    }

    private bool TryCreateQuarrySupply(Entity fox, BlockEntityFeralKinshipWorkCart cart, out WorkCartQuarryJob? job)
    {
        job = null;
        if (serverApi == null || packRepository == null) return false;
        if (!cart.MiningMode && (!cart.Quarry.Started || !cart.Quarry.Enabled || cart.Quarry.UnreadablePayload != null))
            return false;
        ItemSlot buffer = cart.Tools[4];
        bool miningMismatch = cart.MiningMode && !buffer.Empty
            && QuarryStackRock(buffer.Itemstack) != cart.Quarry.PreferredRock;
        if (cart.MiningMode && cart.Quarry.PreferredRock.Length == 0) return false;
        if (!miningMismatch && !buffer.Empty && QuarryBufferRoom(cart, buffer.Itemstack) <= 0
            && (cart.MiningMode || buffer.StackSize >= 8 && QuarryCanBuildWith(cart, QuarryStackRock(buffer.Itemstack))))
            return false;
        if (cart.QuarrySupplyWorker != 0 && cart.QuarrySupplyWorker != fox.EntityId
            && cart.QuarrySupplyLease >= serverApi.World.ElapsedMilliseconds) return false;

        bool hasSupply = !miningMismatch && ((!cart.MiningMode && buffer.Empty
            && TryFindQuarrySupply(fox, cart, false, out job, minimum: 8))
            || TryFindQuarrySupply(fox, cart, false, out job));
        if (!hasSupply && (miningMismatch || (!buffer.Empty && !cart.MiningMode
            && TryFindQuarrySupply(fox, cart, true, out _))))
        {
            if (!TryGetFoxStorage(fox, out _, buffer.Itemstack))
            { SetCartMaterialStatus(cart, "Free linked storage space to change the buffer's stone type."); return false; }
            if (!TryGetFoxStorageApproachTarget(fox, cart.Pos, out var approach) || approach == null) return false;
            job = new() { Kind = QuarryJobKind.TakeBuffer, Cart = cart, Target = cart.Pos.Copy(), Approach = approach };
        }
        if (job == null) return false;
        cart.QuarrySupplyWorker = fox.EntityId;
        cart.QuarrySupplyLease = serverApi.World.ElapsedMilliseconds + 15000;
        return true;
    }

    private bool TryFindQuarrySupply(Entity fox, BlockEntityFeralKinshipWorkCart cart, bool replacingBuffer,
        out WorkCartQuarryJob? job, int minimum = 1)
    {
        if (TryCreateQuarryCollection(fox, cart, true, out job, replacingBuffer, minimum)) return true;
        string owner = GetDomesticationStatus(fox)?.GetString("owner", "") ?? "";
        double radius = GetWorkCartRadius(fox);
        foreach (var record in packRepository!.GetAmenitiesForOwner(owner).Where(r => r.Dimension == cart.Pos.dimension
            && (r.Kind is "storage" or "storage-target") && IsStorageRoutingEnabled(r))
            .OrderBy(r => fox.Pos.SquareDistanceTo(new Vec3d(r.X, r.Y, r.Z))))
        {
            var pos = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            if (pos.HorDistanceSqTo(cart.Pos.X, cart.Pos.Z) > radius * radius
                || !QuarryContainerAllowed(fox, pos, false, null, out var inventory, out _)) continue;
            for (int i = 0; i < inventory!.Count; i++)
            {
                ItemSlot? slot = inventory[i];
                if (slot == null || slot.StackSize < minimum || !slot.CanTake()
                    || !(replacingBuffer ? CanReplaceQuarryBuffer(cart, slot.Itemstack) : QuarryBufferRoom(cart, slot.Itemstack) > 0))
                    continue;
                if (!TryGetFoxStorageApproachTarget(fox, pos, out var approach) || approach == null) break;
                job = new() { Kind = QuarryJobKind.Withdraw, Cart = cart, Target = pos, Approach = approach,
                    SourceSlot = i, Rock = QuarryStackRock(slot.Itemstack), BufferDelivery = true };
                return true;
            }
        }
        return false;
    }

    private bool TryCreateQuarryCollection(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        bool bufferOnly, out WorkCartQuarryJob? job, bool replacingBuffer = false, int minimum = 1)
    {
        job = null;
        if (serverApi == null) return false;
        long now = serverApi.World.ElapsedMilliseconds;
        UpdateQuarryDebris(fox, cart, now);
        IEnumerable<EntityItem> debris = cart.QuarryDebris.Select(id => serverApi.World.GetEntityById(id))
            .OfType<EntityItem>().Where(item => item.Alive && !item.Slot.Empty
                && cart.QuarryFailedDebris.GetValueOrDefault(item.EntityId) <= now
                && (!droppedItemReservations.TryGetValue(item.EntityId, out long holder) || holder == fox.EntityId));
        bool sweeping = cart.QuarrySweep.Phase is QuarrySweepPhase.Sweeping or QuarrySweepPhase.Closing;
        debris = debris.Where(item => now - item.itemSpawnedMilliseconds >= 1500
                    && !cart.QuarrySweep.RetryAfter.ContainsKey(item.EntityId)
                    && (cart.MiningMode || IsQuarryDropInRange(cart, item, item.Pos.AsBlockPos)))
                .OrderBy(item => sweeping || QuarryDropTimeLeft(item, now) <= QuarryDropLifetime(item) / 2
                    ? Math.Floor(QuarryDropTimeLeft(item, now) / 20) : double.MaxValue)
                .ThenBy(item => item.Pos.SquareDistanceTo(fox.Pos));
        IPlayer? owner = GetCompanionBlockAccessPlayer(fox);
        if (owner == null) return false;
        bool noStorage = false;
        foreach (EntityItem item in debris)
        {
            long id = item.EntityId;
            var stack = item.Slot.Itemstack;
            if (stack == null || stack.StackSize < minimum) continue;
            bool toBuffer = replacingBuffer ? CanReplaceQuarryBuffer(cart, stack) : QuarryBufferRoom(cart, stack) > 0;
            if (bufferOnly && !toBuffer) continue;
            if (!toBuffer && !TryGetFoxStorage(fox, out _, stack, requireFullStack: cart.MiningMode))
            {
                noStorage = true;
                continue;
            }
            // Navigation still validates a real stand position; no remote pickup.
            var target = item.Pos.AsBlockPos;
            if (serverApi.World.Claims.TestAccess(owner, target, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) continue;
            // Drops can be pushed into a sealed cavity while buried supports
            // are replaced. Leave those alone instead of sending every worker
            // into the protected cave and starving the mining queue.
            if (!IsRecoverableQuarryDrop(cart, target))
            {
                if (!cart.MiningMode) RecordQuarryDebrisFailure(cart, item, now, 3000);
                continue;
            }
            Vec3d? approach;
            if (cart.MiningMode)
            {
                if (CompanionNavigation.CanReachDroppedItem(fox, item)) approach = fox.Pos.XYZ;
                else if (!TryMiningApproach(fox, cart, target, false, out approach) || approach == null)
                {
                    RecordQuarryDebrisFailure(cart, item, now, 3000);
                    continue;
                }
            }
            else
            {
                if (CompanionNavigation.CanReachDroppedItem(fox, item)) approach = fox.Pos.XYZ;
                else if (!TryQuarryApproach(fox, cart, target, construction: false, out approach, drop: item)
                    || approach == null)
                {
                    // The terrain or item position can change. Recheck after a short delay.
                    RecordQuarryDebrisFailure(cart, item, now, 3000);
                    continue;
                }
            }
            // When checking for replacement stock, leave it alone until the old stack is unloaded.
            if (!replacingBuffer) droppedItemReservations[id] = fox.EntityId;
            if (sweeping) cart.QuarrySweep.StorageBlocked = false;
            job = new() { Kind = QuarryJobKind.Collect, Cart = cart, Target = target, Approach = approach,
                ItemEntityId = id, BufferDelivery = toBuffer };
            return true;
        }
        if (sweeping && noStorage)
        {
            cart.QuarrySweep.StorageBlocked = true;
            SetQuarrySweepStatus(cart, "Quarry waiting for linked storage with space.");
        }
        return false;
    }

    private void UpdateQuarryDebris(Entity fox, BlockEntityFeralKinshipWorkCart cart, long now)
    {
        if (now >= cart.NextQuarryDebrisScan)
        {
            foreach (long expired in cart.QuarryFailedDebris.Where(p => p.Value <= now).Select(p => p.Key).ToArray())
                cart.QuarryFailedDebris.Remove(expired);
            var q = cart.Quarry;
            var center = cart.MiningMode ? cart.Pos.ToVec3d().Add(.5, 0, .5) : new Vec3d(q.OriginX + .5, cart.Pos.InternalY, (q.MinZ + q.MaxZ) / 2d);
            cart.QuarryDebris.Clear();
            var drops = serverApi!.World.GetEntitiesAround(center, cart.MiningMode ? GetWorkCartRadius(fox) : q.Width + QuarryDropRim + 3,
                cart.MiningMode ? cart.Mining.Depth + 24 : q.Depth + 52,
                e => e is EntityItem item && item.Alive && item.Itemstack?.StackSize > 0
                    && item.Pos.Dimension == cart.Pos.dimension
                    && (cart.MiningMode ? MiningBounds(fox, cart, new((int)Math.Floor(item.Pos.X), (int)Math.Floor(item.Pos.Y), (int)Math.Floor(item.Pos.Z)))
                        && now - item.itemSpawnedMilliseconds >= 1500 : IsQuarryDropInRange(cart, item, item.Pos.AsBlockPos))
                    && !CompanionPickupPolicy.IsCorpse(item.Itemstack.Collectible?.GetType())).OfType<EntityItem>();
            if (cart.MiningMode) drops = drops.OrderBy(e => e.Pos.SquareDistanceTo(fox.Pos)).Take(512);
            cart.QuarryDebris.AddRange(drops.Select(e => e.EntityId));
            cart.NextQuarryDebrisScan = now + 1000;
        }
    }

    private bool TryCreateQuarryDelivery(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        ItemStack cargo, out WorkCartQuarryJob? job)
    {
        job = null;
        if (serverApi == null || !cargo.ResolveBlockOrItem(serverApi.World)) return false;
        bool buffer = CanReturnStoneToQuarryBuffer(fox, cart, cargo);
        BlockPos? destination;
        if (buffer) destination = cart.Pos.Copy();
        else if ((!TryGetFoxStorage(fox, out destination, cargo)
            && (cart.MiningMode || !TryGetFoxStorage(fox, out destination, cargo, requireFullStack: false)))
            || destination == null)
        {
            cart.QuarrySweep.StorageBlocked = true;
            SetCartMaterialStatus(cart, "Waiting for linked storage space for carried material.");
            return false;
        }
        if (!TryGetFoxStorageApproachTarget(fox, destination, out var approach) || approach == null) return false;
        job = new() { Kind = QuarryJobKind.Deliver, Cart = cart, Target = destination, Approach = approach,
            BufferDelivery = buffer };
        return true;
    }

    private static bool CanReturnStoneToQuarryBuffer(Entity fox, BlockEntityFeralKinshipWorkCart cart, ItemStack cargo) =>
        fox.WatchedAttributes.GetString(QuarryCarryCartKey) == WorkCartPositionKey(cart.Pos)
        && QuarryBufferRoom(cart, cargo) > 0;

    private void SetQuarryCargo(Entity fox, BlockEntityFeralKinshipWorkCart cart, ItemStack? cargo, bool returnToBuffer = true)
    {
        if (cargo == null) fox.WatchedAttributes.RemoveAttribute("cartToolReturn");
        fox.WatchedAttributes.SetItemstack(QuarryCarryKey, cargo);
        fox.WatchedAttributes.SetString(QuarryCarryCartKey, returnToBuffer ? WorkCartPositionKey(cart.Pos) : "");
        fox.WatchedAttributes.MarkPathDirty(QuarryCarryKey);
        fox.WatchedAttributes.MarkPathDirty(QuarryCarryCartKey);
    }

    private bool ExecuteQuarryResourceJob(Entity fox, WorkCartQuarryJob job)
    {
        if (serverApi == null || job.Done
            || (job.Kind != QuarryJobKind.Collect && fox.Pos.SquareDistanceTo(job.Approach) > 4)) return false;
        var cart = job.Cart;
        if (job.Kind is QuarryJobKind.WithdrawTool or QuarryJobKind.DeliverTool) return ExecuteCartToolJob(fox, job);
        if (cart.QuarrySupplyWorker == fox.EntityId) cart.QuarrySupplyLease = serverApi.World.ElapsedMilliseconds + 15000;
        var carry = fox.WatchedAttributes.GetItemstack(QuarryCarryKey);
        if (job.Kind == QuarryJobKind.Deliver)
        {
            job.Done = true;
            if (carry == null || !carry.ResolveBlockOrItem(serverApi.World)) return false;
            int before = carry.StackSize;
            bool bufferNow = CanReturnStoneToQuarryBuffer(fox, cart, carry);
            // The crew can spend stones or fill the buffer while a worker is
            // walking. Replan from the worker's current position when the choice changes.
            if (job.BufferDelivery != bufferNow) return false;
            if (job.BufferDelivery)
            {
                if (packRepository?.GetWorkCart(cart.Pos)?.OwnerUid != (GetDomesticationStatus(fox)?.GetString("owner", "") ?? ""))
                    return false;
                var source = new DummySlot(carry);
                source.TryPutInto(serverApi.World, cart.Tools[4], carry.StackSize);
                cart.Tools[4].MarkDirty();
                RecordQuarryDeposit(cart, before - source.StackSize);
                SetQuarryCargo(fox, cart, source.Empty ? null : source.Itemstack);
                cart.MarkDirty(true);
            }
            else if (QuarryContainerAllowed(fox, job.Target, true, carry, out var inventory, out var blockEntity))
            {
                TransferCargoIntoInventory(fox, carry, inventory!, blockEntity, out var remainder);
                int deposited = before - (remainder?.StackSize ?? 0);
                RecordQuarryDeposit(cart, deposited);
                if (deposited > 0) cart.QuarrySweep.StorageBlocked = false;
                bool returnToBuffer = fox.WatchedAttributes.GetString(QuarryCarryCartKey) == WorkCartPositionKey(cart.Pos);
                SetQuarryCargo(fox, cart, remainder, returnToBuffer);
            }
            return false;
        }
        if (carry != null && carry.StackSize > 0) return false;
        ItemStack? taken = null;
        if (job.Kind == QuarryJobKind.TakeBuffer)
        {
            string bufferedRock = QuarryStackRock(cart.Tools[4].Itemstack);
            if (cart.MiningMode
                ? cart.Quarry.PreferredRock.Length == 0 || bufferedRock == cart.Quarry.PreferredRock
                : cart.Tools[4].StackSize >= 8 && QuarryCanBuildWith(cart, bufferedRock))
            { job.Done = true; return false; }
            taken = cart.Tools[4].TakeOutWhole(); cart.Tools[4].MarkDirty(); cart.MarkDirty(true);
        }
        else if (job.Kind == QuarryJobKind.Withdraw)
        {
            if (!QuarryContainerAllowed(fox, job.Target, false, null, out var inventory, out var blockEntity)
                || job.SourceSlot < 0 || job.SourceSlot >= inventory!.Count) return false;
            ItemSlot? source = inventory![job.SourceSlot];
            if (source == null || source.Empty || !source.CanTake()
                || source.Itemstack?.Collectible?.Code.ToString() != "game:stone-" + job.Rock) return false;
            int room = QuarryBufferRoom(cart, source.Itemstack);
            if (room <= 0) return false;
            taken = source.TakeOut(Math.Min(room, source.StackSize)); source.MarkDirty(); blockEntity?.MarkDirty(true);
        }
        else if (job.Kind == QuarryJobKind.Collect)
        {
            if (serverApi.World.GetEntityById(job.ItemEntityId) is not EntityItem item || !item.Alive || item.Slot.Empty
                || !CompanionNavigation.CanReachDroppedItem(fox, item,
                    cart.MiningMode && fox.Pos.SquareDistanceTo(job.Approach) <= 4 ? 4 : 2.2d)
                || droppedItemReservations.GetValueOrDefault(item.EntityId) != fox.EntityId) return false;
            int amount = item.Slot.StackSize;
            if (job.BufferDelivery) amount = Math.Min(amount, QuarryBufferRoom(cart, item.Slot.Itemstack));
            if (amount <= 0) { job.Done = true; return false; }
            int capacity = item.Slot.Itemstack.Collectible.MaxStackSize;
            if (job.BufferDelivery) capacity = Math.Min(capacity, QuarryBufferRoom(cart, item.Slot.Itemstack));
            if (!cart.MiningMode)
            {
                var owner = GetCompanionBlockAccessPlayer(fox);
                if (owner == null || !CanCollectQuarryDrop(cart, owner, item)) return false;
                if (!job.BufferDelivery) capacity = QuarryStorageHaulCapacity(fox, item.Slot.Itemstack, capacity);
                if (capacity <= 0) { job.Done = true; return false; }
                taken = TakeQuarryHaul(fox, cart, owner, item, Math.Min(amount, capacity), capacity);
                if (taken != null)
                {
                    cart.QuarrySweep.RouteFailures.Remove(item.EntityId);
                    cart.QuarrySweep.FailedStands.Remove(item.EntityId);
                }
            }
            else
            {
                var owner = GetCompanionBlockAccessPlayer(fox);
                var target = item.Pos.AsBlockPos;
                if (owner == null || serverApi.World.Claims.TestAccess(owner, target, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted
                    || !MiningBounds(fox, cart, new QuarryPoint(target.X, target.Y, target.Z))) return false;
                taken = item.Slot.TakeOut(Math.Min(amount, capacity));
                UpdateDroppedItemEntity(item);
                droppedItemReservations.Remove(item.EntityId);
            }
        }
        if (taken != null) SetQuarryCargo(fox, cart, taken, returnToBuffer: job.Kind != QuarryJobKind.TakeBuffer);
        job.Done = true; return false;
    }

    private bool CanCollectQuarryDrop(BlockEntityFeralKinshipWorkCart cart, IPlayer owner, EntityItem item)
    {
        var position = item.Pos.AsBlockPos;
        return CanQuarryReachDrop(cart, item, position)
            && serverApi!.World.Claims.TestAccess(owner, position, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted;
    }

    private int QuarryStorageHaulCapacity(Entity fox, ItemStack source, int capacity)
    {
        ItemStack preview = source.Clone();
        preview.StackSize = Math.Min(source.StackSize, capacity);
        if (!TryGetFoxStorage(fox, out var position, preview, requireFullStack: false) || position == null
            || !QuarryContainerAllowed(fox, position, true, source, out var inventory, out _)) return 0;
        // Take only what this container can receive, including part of a pile.
        int low = 0;
        int high = capacity;
        while (low < high)
        {
            int amount = low + (high - low + 1) / 2;
            preview.StackSize = amount;
            if (CanInventoryFullyAccept(inventory!, preview)) low = amount;
            else high = amount - 1;
        }
        return low;
    }

    private ItemStack? TakeQuarryHaul(Entity fox, BlockEntityFeralKinshipWorkCart cart, IPlayer owner,
        EntityItem primary, int amount, int capacity)
    {
        var stack = primary.Slot.TakeOut(amount);
        UpdateDroppedItemEntity(primary);
        droppedItemReservations.Remove(primary.EntityId);
        if (stack == null || stack.StackSize >= capacity) return stack;

        var world = serverApi!.World;
        const double reach = 2.2d;
        var nearby = world.GetEntitiesAround(fox.Pos.XYZ, (float)reach, 1f,
            entity => entity is EntityItem item && item.EntityId != primary.EntityId
                && item.Alive && item.Itemstack != null
                && world.ElapsedMilliseconds - item.itemSpawnedMilliseconds >= 1500
                && !droppedItemReservations.ContainsKey(item.EntityId));
        foreach (var other in nearby.OfType<EntityItem>().OrderBy(item => item.Pos.SquareDistanceTo(fox.Pos)))
        {
            if (stack.StackSize >= capacity) break;
            if (!stack.Equals(world, other.Slot.Itemstack, GlobalConstants.IgnoredStackAttributes)
                || !CompanionNavigation.CanReachDroppedItem(fox, other, reach)
                || !CanCollectQuarryDrop(cart, owner, other)) continue;
            var extra = other.Slot.TakeOut(capacity - stack.StackSize);
            if (extra == null) continue;
            stack.StackSize += extra.StackSize;
            UpdateDroppedItemEntity(other);
        }
        return stack;
    }

    private void DropQuarryCargo(Entity fox)
    {
        ItemStack? cargo = fox.WatchedAttributes.GetItemstack(QuarryCarryKey);
        if (cargo == null || serverApi == null || !cargo.ResolveBlockOrItem(serverApi.World)) return;
        if (serverApi.World.SpawnItemEntity(cargo, fox.Pos.XYZ.AddCopy(0, .25, 0)) == null) return;
        fox.WatchedAttributes.RemoveAttribute(QuarryCarryKey);
        fox.WatchedAttributes.RemoveAttribute(QuarryCarryCartKey);
        fox.WatchedAttributes.MarkPathDirty(QuarryCarryKey);
    }
}
