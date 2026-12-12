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

public sealed partial class FeralKinshipCompanionSystem
{
    private bool CampSiteSafe(Entity fox, BlockEntityFeralKinshipWorkCart cart, WorkCampStep step,
        BlockPos target, Block current, bool relight, out string reason)
    {
        var blocks = serverApi!.World.BlockAccessor;
        double dx = target.X - cart.Pos.X, dz = target.Z - cart.Pos.Z;
        if (dx * dx + dz * dz > cart.Camp.Radius * cart.Camp.Radius)
        { reason = "Outside the saved camp radius"; return false; }
        if (target.Y < 2 || target.Y >= blocks.MapSizeY - 1 || blocks.GetChunkAtBlockPos(target) == null)
        { reason = "Camp site is not loaded or has no room"; return false; }
        if (!CanCompanionModifyBlock(fox, target))
        { reason = "Claim blocks camp work"; return false; }
        if (blocks.GetBlock(target, BlockLayersAccess.Fluid).IsLiquid())
        { reason = "Water blocks camp work"; return false; }

        if (step.Kind == WorkCampAction.Excavate)
        {
            if (!CampNatural(current) || blocks.GetBlockEntity(target) != null
                || IsCampEdited(cart, target))
            { reason = "A structure blocks excavation"; return false; }
            if (BlockFacing.ALLFACES.Any(face => blocks.GetBlock(target.AddCopy(face), BlockLayersAccess.Fluid).IsLiquid()))
            { reason = "Water beside the dugout"; return false; }
        }
        else
        {
            if (!relight && (current.Id != 0 && (!AiTaskFeralKinshipMowGrass.IsMowableGrass(current)
                    || IsCampEdited(cart, target)) || blocks.GetBlockEntity(target) != null))
            { reason = "Camp spot is occupied"; return false; }
            // A completed wall may suspend part of a single-block-thick roof.
            bool lintel = step.Kind == WorkCampAction.Planks && step.Stage == WorkCartCampState.DoorTrimStage
                && blocks.GetBlock(target.UpCopy()).SideSolid[BlockFacing.DOWN.Index];
            Block below = blocks.GetBlock(target.DownCopy());
            bool timber = step.Kind == WorkCampAction.Decor && step.Stage == WorkCartCampState.PostDecorStage
                && below.Code?.ToString() == "feralkinshipcompanions:lognarrow-placed-cypress-ud";
            if (!(step.Kind == WorkCampAction.Planks && step.Y == 3) && !lintel && !timber
                && !below.SideSolid[BlockFacing.UP.Index])
            { reason = "Camp spot needs solid footing"; return false; }
            if (CampTrunkOtherHalf(cart, step, target) is { } second)
            {
                double secondDx = second.X - cart.Pos.X, secondDz = second.Z - cart.Pos.Z;
                if (step.Kind == WorkCampAction.StorageTrunk && packRepository!.GetAmenity(target) != null)
                { reason = "Storage spot already has a Ledger entry"; return false; }
                if (secondDx * secondDx + secondDz * secondDz > cart.Camp.Radius * cart.Camp.Radius
                    || !CanCompanionModifyBlock(fox, second) || blocks.GetChunkAtBlockPos(second) == null
                    || (blocks.GetBlockId(second) != 0 && (!AiTaskFeralKinshipMowGrass.IsMowableGrass(blocks.GetBlock(second))
                        || IsCampEdited(cart, second))) || blocks.GetBlockEntity(second) != null
                    || blocks.GetBlock(second, BlockLayersAccess.Fluid).IsLiquid()
                    || !blocks.GetBlock(second.DownCopy()).SideSolid[BlockFacing.UP.Index])
                { reason = "The trunk needs two clear blocks on solid ground"; return false; }
            }
        }
        reason = "";
        return true;
    }

    private bool CampOccupied(BlockPos pos) => serverApi!.World.GetEntitiesAround(pos.ToVec3d().Add(.5, .5, .5), 2, 2,
        entity => entity.Alive && entity is EntityAgent
            && CampIntersects(entity.CollisionBox, entity.Pos.XYZ, pos)).Length > 0;

    private static bool CampIntersects(Cuboidf box, Vec3d point, BlockPos pos) =>
        point.X + box.X2 > pos.X && point.X + box.X1 < pos.X + 1
        && point.Z + box.Z2 > pos.Z && point.Z + box.Z1 < pos.Z + 1
        && point.Y + box.Y2 > pos.InternalY && point.Y + box.Y1 < pos.InternalY + 1;

    private bool TryCampApproach(Entity fox, BlockPos target, out Vec3d? approach, BlockPos? second = null)
    {
        approach = null;
        var candidates = from x in Enumerable.Range(-2, 5)
                         from z in Enumerable.Range(-2, 5)
                         from y in Enumerable.Range(-3, 7)
                         where (x != 0 || z != 0) && x * x + z * z + y * y <= 17
                         let feet = target.AddCopy(x, y, z)
                         let point = feet.ToVec3d().Add(.5, 0, .5)
                         orderby fox.Pos.SquareDistanceTo(point)
                         select (feet, point);
        foreach (var (feet, point) in candidates)
        {
            if (CampIntersects(fox.CollisionBox, point, target)
                || second != null && CampIntersects(fox.CollisionBox, point, second)) continue;
            var world = serverApi!.World;
            if (IsValidFoxStorageApproach(fox, feet, feet.DownCopy(), point)
                || world.BlockAccessor.GetBlock(feet.DownCopy()) is BlockStairs
                    && !world.BlockAccessor.GetBlock(feet, BlockLayersAccess.Fluid).IsLiquid()
                    && !world.CollisionTester.IsColliding(world.BlockAccessor, fox.CollisionBox, point, false))
            { approach = point; return true; }
        }
        return false;
    }

    private IEnumerable<BlockPos> CampSupplies(Entity fox, BlockEntityFeralKinshipWorkCart cart)
    {
        if (cart.Camp.Strict)
        {
            if (cart.Camp.HasPlacedTrunk) yield return cart.Camp.Position(cart.Pos, WorkCartCampState.Trunk);
            yield break;
        }
        foreach (var record in packRepository!.GetAmenitiesForOwner(GetCompanionOwnerUid(fox)))
        {
            if (record.Kind is not ("storage" or "storage-target") || record.Dimension != cart.Pos.dimension
                || !IsStorageRoutingEnabled(record)) continue;
            var pos = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            if (pos.HorDistanceSqTo(cart.Pos.X, cart.Pos.Z) <= cart.Camp.Radius * cart.Camp.Radius)
                yield return pos;
        }
    }

    private InventoryBase? CampInventory(Entity fox, BlockEntityFeralKinshipWorkCart cart, BlockPos pos, bool cartSlot)
    {
        var world = serverApi!.World;
        if (world.BlockAccessor.GetChunkAtBlockPos(pos) == null
            || GetCompanionBlockAccessPlayer(fox) is not { } owner
            || world.Claims.TestAccess(owner, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return null;
        if (cartSlot) return pos.Equals(cart.Pos) ? cart.Tools : null;
        if (!CampSupplies(fox, cart).Any(candidate => candidate.Equals(pos))) return null;
        return world.BlockAccessor.GetBlockEntity(pos) is IBlockEntityContainer container
            && container.Inventory is InventoryBase { TakeLocked: false } inventory
            && inventory.openedByPlayerGUIds.Count == 0 ? inventory : null;
    }

    private bool FindCampMaterials(Entity fox, BlockEntityFeralKinshipWorkCart cart, System.Func<ItemStack, bool> match,
        int count, List<WorkCampPayment> payments, List<Vec3d> stops, out ItemStack? example)
    {
        example = null;
        foreach (var pos in CampSupplies(fox, cart))
        {
            if (CampInventory(fox, cart, pos, false) is not { } inv
                || !TryGetFoxStorageApproachTarget(fox, pos, out var stop) || stop == null) continue;
            for (int index = 0; index < inv.Count && count > 0; index++)
            {
                var slot = inv[index];
                if (slot?.Itemstack is not { StackSize: > 0 } stack || !slot.CanTake()
                    || !CompanionFertilizer.SupportedSourceSlot(slot) || !match(stack)) continue;
                int take = Math.Min(count, stack.StackSize);
                example ??= stack;
                payments.Add(new(pos, index, take, stack.Id, stack.Class, false));
                stops.Add(stop);
                count -= take;
            }
            if (count == 0) return true;
        }
        return false;
    }

    private bool FindCampFence(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        List<WorkCampPayment> payments, List<Vec3d> stops, out Block? fence)
    {
        var world = serverApi!.World;
        var rockSlot = cart.Tools[4];
        int reserve = cart.Quarry.Structure.Any(part => !part.Placed) || cart.Quarry.Stage == "stairs" ? 8 : 0;
        string rock = QuarryStackRock(rockSlot.Itemstack);
        string wanted = rock.Length > 0 ? rock : cart.Quarry.PreferredRock;
        fence = wanted.Length == 0 ? null : world.GetBlock(new AssetLocation($"game:drystonefence-{wanted}-ew-free"));
        if (fence?.Id > 0 && rock == wanted && rockSlot.StackSize >= reserve + 6)
        {
            var stack = rockSlot.Itemstack!;
            payments.Add(new(cart.Pos.Copy(), 4, 6, stack.Id, stack.Class, true));
            if (TryGetFoxStorageApproachTarget(fox, cart.Pos, out var stop) && stop != null) stops.Add(stop);
            return true;
        }
        var choices = CampSupplies(fox, cart).SelectMany(pos => CampInventory(fox, cart, pos, false)
                ?.Select(slot => QuarryStackRock(slot.Itemstack)) ?? Enumerable.Empty<string>())
            .Where(name => name.Length > 0).Distinct().OrderByDescending(name => name == wanted);
        foreach (string name in choices)
        {
            Block? candidate = world.GetBlock(new AssetLocation($"game:drystonefence-{name}-ew-free"));
            if (candidate?.Id is not > 0) continue;
            payments.Clear(); stops.Clear();
            if (!FindCampMaterials(fox, cart, stack => QuarryStackRock(stack) == name, 6, payments, stops, out _)) continue;
            fence = candidate;
            return true;
        }
        return false;
    }

    private ItemSlot? FindCampPick(Entity fox, BlockEntityFeralKinshipWorkCart cart, int tier)
    {
        var pos = cart.Camp.Position(cart.Pos, WorkCartCampState.Trunk);
        if (CampInventory(fox, cart, pos, false) is not { } inventory) return null;
        return inventory.FirstOrDefault(slot => slot.Itemstack is { } stack && slot.CanTake()
            && stack.Collectible.GetTool(slot) == EnumTool.Pickaxe
            && stack.Collectible.GetToolTier(slot) >= tier && stack.Collectible.GetRemainingDurability(stack) > 0);
    }

    internal bool ReserveWorkCampJob(Entity fox, WorkCampJob job)
    {
        if (!CampWorker(fox, out var cart, out _) || !ReferenceEquals(cart, job.Cart)) return false;
        var camp = job.Cart.Camp;
        long now = serverApi!.World.ElapsedMilliseconds;
        if (camp.Worker != 0 && camp.Lease > now) return false;
        camp.Worker = fox.EntityId;
        camp.Lease = now + 15000;
        return true;
    }

    internal bool ContinueWorkCampJob(Entity fox, WorkCampJob job)
    {
        if (!CampWorker(fox, out var cart, out var record) || !ReferenceEquals(cart, job.Cart)
            || cart!.Camp.Worker != fox.EntityId) return false;
        bool enabled = job.Step.Kind switch
        {
            WorkCampAction.Fence => cart.Camp.Fence,
            WorkCampAction.Torch when job.Step.Stage < 0 => cart.Camp.Torches,
            _ => cart.Camp.Strict
        };
        if (!enabled) return false;
        if (job.Step.Annex > 0 && job.Step.Annex > WorkCartCampState.WantedAnnexes(
                record!.Kind, record.AssignedFoxIds.Count, cart.Camp.AnnexesStarted)) return false;
        cart.Camp.Lease = serverApi!.World.ElapsedMilliseconds + 15000;
        return true;
    }

    internal void ReleaseWorkCampJob(Entity fox, WorkCampJob job, bool finished)
    {
        var camp = job.Cart.Camp;
        if (camp.Worker != fox.EntityId) return;
        camp.Worker = 0;
        long now = serverApi!.World.ElapsedMilliseconds;
        camp.NextPlan = now + (job.Step.Kind == WorkCampAction.Flower ? 25000 : 700);
        if (!finished) camp.RetryAfter[job.Step.Key] = now + 4500;
        else camp.RetryAfter.Remove(job.Step.Key);
    }

    internal bool ApplyWorkCampJob(Entity fox, WorkCampJob job)
    {
        if (!ContinueWorkCampJob(fox, job) || fox.Pos.SquareDistanceTo(job.Approach) > 2.25
            || GetCompanionBlockAccessPlayer(fox) is not { } owner) return false;
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var cart = job.Cart;
        var step = job.Step;
        var target = job.Target;
        Block current = blocks.GetBlock(target);
        bool relight = step.Kind == WorkCampAction.Torch && job.Payments.Length == 0;
        if (current.Id != job.ExpectedBlock) return false;
        if (step.Kind == WorkCampAction.Roof) return ApplyCampRoof(fox, job);
        if (step.Annex > cart.Camp.AnnexesStarted
            && !CanStartCampAnnex(fox, cart, step.Y < 0, step.Annex, out string siteIssue))
        {
            SetCampStatus(cart, siteIssue);
            return false;
        }
        if (!CampSiteSafe(fox, cart, step, target, current, relight, out string reason))
        { SetCampStatus(cart, $"{reason} at {target.X}, {target.Y}, {target.Z}."); return false; }
        if (CampOccupied(target))
        { SetCampStatus(cart, $"Waiting for someone to clear {target.X}, {target.Y}, {target.Z}."); return false; }
        if (relight && (!cart.Camp.ManagedLights.Contains(step.Key)
            || !(IsManagedCampTorch(current, "extinct") || IsManagedCampTorch(current, "burnedout")))) return false;
        var trunkOtherHalf = CampTrunkOtherHalf(cart, step, target);
        if (trunkOtherHalf != null && CampOccupied(trunkOtherHalf)) return false;
        if (step.Kind == WorkCampAction.Flower) return TransplantCampFlower(fox, job, owner);

        List<(ItemSlot slot, int count)> payments = new();
        foreach (var payment in job.Payments)
        {
            var inv = CampInventory(fox, cart, payment.Position, payment.CartSlot);
            if (inv == null || payment.Slot >= inv.Count || inv[payment.Slot] is not { } slot
                || slot.Itemstack is not { } stack || stack.Id != payment.Id || stack.Class != payment.Class
                || stack.StackSize < payment.Count || !slot.CanTake()
                || (trunkOtherHalf != null && !IsCampTrunk(stack))) return false;
            if (payment.CartSlot && payment.Slot == 4 && cart.Quarry.Structure.Any(part => !part.Placed)
                && stack.StackSize - payment.Count < 8) return false;
            payments.Add((slot, payment.Count));
        }
        if (step.Kind == WorkCampAction.Excavate)
        {
            if (current.BlockMaterial == EnumBlockMaterial.Stone)
            {
                ItemSlot? pick = FindCampPick(fox, cart, current.GetRequiredMiningTier(world, target));
                if (pick == null) return false;
                BreakCartWorkBlock(fox, pick, new BlockSelection { Position = target, Face = BlockFacing.UP, Block = current });
                pick.MarkDirty();
                blocks.GetBlockEntity(cart.Camp.Position(cart.Pos, WorkCartCampState.Trunk))?.MarkDirty();
            }
            else current.OnBlockBroken(world, target, null);
            if (blocks.GetBlockId(target) != 0) return false;
        }
        else
        {
            var selection = new BlockSelection { Position = target, Face = BlockFacing.UP, HitPosition = new Vec3d(.5, .5, .5) };
            string failure = "";
            if (!relight && !job.Building!.CanPlaceBlock(world, owner, selection, ref failure))
            { SetCampStatus(cart, $"Placement blocked at {target.X}, {target.Y}, {target.Z} ({failure})."); return false; }
            var stack = payments.Count > 0 && step.Kind is not (WorkCampAction.Torch or WorkCampAction.Fence)
                ? payments[0].slot.Itemstack!.Clone() : new ItemStack(job.Building);
            stack.StackSize = 1;
            int otherHalfBefore = trunkOtherHalf != null ? blocks.GetBlockId(trunkOtherHalf) : 0;
            bool placed = step.Kind == WorkCampAction.Fence
                ? job.Building!.TryPlaceBlock(world, owner, stack, selection, ref failure)
                : job.Building!.DoPlaceBlock(world, owner, selection, stack);
            if (!placed || blocks.GetBlockId(target) == current.Id) return false;
            if (trunkOtherHalf != null && !CampTrunkInstalled(blocks, target, trunkOtherHalf))
            {
                blocks.SetBlock(current.Id, target);
                if (blocks.GetBlockId(trunkOtherHalf) != otherHalfBefore) blocks.SetBlock(otherHalfBefore, trunkOtherHalf);
                return false;
            }
            foreach (var (slot, count) in payments)
            { slot.TakeOut(count); slot.MarkDirty(); }
            foreach (var payment in job.Payments.Where(payment => !payment.CartSlot))
                blocks.GetBlockEntity(payment.Position)?.MarkDirty();
            switch (step.Kind)
            {
                case WorkCampAction.Trunk: cart.Camp.HasPlacedTrunk = true; break;
                case WorkCampAction.Torch: cart.Camp.ManagedLights.Add(step.Key); break;
                case WorkCampAction.Output:
                case WorkCampAction.StorageTrunk:
                    packRepository!.RegisterStorageTarget(owner.PlayerUID, target, (int)FoxStorageRouting.Category.General);
                    packRepository.Save();
                    break;
                case WorkCampAction.Bed:
                    packRepository!.RegisterBed(owner.PlayerUID, target, job.Building.Code.ToShortString());
                    var record = packRepository.GetWorkCart(cart.Pos);
                    string? worker = record?.AssignedFoxIds.FirstOrDefault(id => !packRepository.GetBedsForOwner(owner.PlayerUID)
                        .Any(bed => bed.FoxId == id));
                    if (worker != null) packRepository.TryAssignBed(owner.PlayerUID, target, worker, out _);
                    packRepository.Save();
                    break;
                case WorkCampAction.Dining:
                    packRepository!.RegisterAmenity(owner.PlayerUID, target, "dining");
                    packRepository.Save();
                    break;
            }
        }
        cart.Camp.Built.Add(step.Key);
        if (step.Annex > cart.Camp.AnnexesStarted) cart.Camp.AnnexesStarted = step.Annex;
        SyncCartWorkBlock(target);
        SetCampStatus(cart, step.Kind == WorkCampAction.Trunk
            ? "Supply trunk placed. Fill it with the requested materials." : $"Camp work: {step.Kind.ToString().ToLowerInvariant()}.");
        cart.MarkDirty(true);
        return true;
    }

    private static void SetCampStatus(BlockEntityFeralKinshipWorkCart cart, string value)
    {
        if (cart.Camp.Status == value) return;
        cart.Camp.Status = value;
        cart.MarkDirty(true);
    }
}

