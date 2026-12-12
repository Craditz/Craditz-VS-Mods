#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal enum FieldWorkKind { Gather, Cut, Fill, Soil, Till, Fence, Plant, Harvest, Water, Refill }

internal sealed record FieldSupply(BlockPos Position, int Slot, int Id, EnumItemClass Class, Vec3d Approach);

internal sealed record FieldJob(BlockEntityFeralKinshipWorkCart Cart, BlockPos Target, Vec3d Approach,
    FieldWorkKind Kind, int ExpectedBlock, FieldSupply? Supply = null, string? StoredSoil = null)
{
    internal float Seconds => Kind == FieldWorkKind.Till ? 3f : Kind == FieldWorkKind.Water ? 2.5f : .65f;
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const int FieldPreviewAction = 2;
    private const int FieldCommitAction = 3;
    private const int FieldToggleAction = 4;
    private const int FieldRefreshAction = 5;
    private const float FieldDryThreshold = .55f;
    private const int FieldMaximumGrade = 8;
    internal const string FieldCanKey = "feralKinshipFieldWateringCan";
    private static readonly AssetLocation FieldWateringCan = new("game:wateringcan-tan-fired");

    internal void SendFieldAction(FoxWorkCartAssignmentStatePacket state, int action, int option = 0) =>
        clientChannel?.SendPacket(new FoxWorkCartAssignmentRequestPacket
        {
            X = state.X, Y = state.Y, Z = state.Z, Dimension = state.Dimension,
            FieldAction = action, FieldOption = option
        });

    private static float GetFieldRadius(WorkCartFieldState field, float normal) =>
        field.Mode == WorkCartFieldState.Forage ? normal * 2 : field.Radius > 0 ? field.Radius : normal;

    private float GetActiveWorkCartRadius(FoxWorkCartRecord cart)
    {
        float normal = GetOwnerWorkCartRadius(cart.OwnerUid, cart.Kind);
        return cart.Kind == "field" && serverApi?.World.BlockAccessor.GetBlockEntity(
            new BlockPos(cart.X, cart.Y, cart.Z, cart.Dimension)) is BlockEntityFeralKinshipWorkCart field
            ? GetFieldRadius(field.Field, normal) : normal;
    }

    private float? GetFieldWorkerRadius(Entity worker, float normal) =>
        TryGetFieldCart(worker, out var cart) ? GetFieldRadius(cart!.Field, normal) : null;

    private bool TryGetFieldCart(Entity worker, out BlockEntityFeralKinshipWorkCart? cart)
    {
        cart = null;
        if (!TryGetAssignedWorkCart(worker, false, out var record, out var pos, requireFoxInsideRadius: false)
            || record?.Kind != "field" || pos == null) return false;
        cart = serverApi!.World.BlockAccessor.GetBlockEntity(pos) as BlockEntityFeralKinshipWorkCart;
        return cart?.FieldMode == true;
    }

    private void ApplyFieldRequest(IServerPlayer player, BlockEntityFeralKinshipWorkCart cart, int action, int option)
    {
        var field = cart.Field;
        switch (action)
        {
            case WorkCartFieldState.Forage:
                field.Mode = WorkCartFieldState.Forage;
                field.PreviewRadius = 0;
                field.Status = "Foraging";
                break;
            case FieldPreviewAction:
                if (field.Layout != null)
                {
                    field.Mode = WorkCartFieldState.Farm;
                    field.Status = "Resumed the saved farm layout";
                    break;
                }
                field.PreviewRadius = GetOwnerWorkCartRadius(player.PlayerUID);
                field.PreviewY = cart.Pos.Y - 1;
                field.PreviewGate = DoorUseEnabled;
                field.PreviewUntil = serverApi!.World.ElapsedMilliseconds + 180_000;
                field.Status = InspectFieldSite(player, cart.Pos, new FieldLayout(field.PreviewRadius), field.PreviewY)
                    ?? "The ground can be graded. Check the marked height and boundary.";
                break;
            case FieldCommitAction:
                if (field.Layout != null || field.PreviewRadius <= 0
                    || field.PreviewUntil < serverApi!.World.ElapsedMilliseconds) return;
                if (!TryCommitFieldLayout(player, cart, field.PreviewRadius, field.PreviewY, field.PreviewGate)) break;
                field.PreviewRadius = 0;
                break;
            case FieldToggleAction:
                if (option < 0 || option > 4) return;
                field.Gather ^= 1 << option;
                break;
            case FieldRefreshAction:
                return;
            default:
                return;
        }
        cart.MarkDirty(true);
    }

    private bool TryCommitFieldLayout(IServerPlayer player, BlockEntityFeralKinshipWorkCart cart,
        float radius, int gradeY, bool gate)
    {
        var field = cart.Field;
        if (field.Layout != null) return false;
        string? problem = InspectFieldSite(player, cart.Pos, new FieldLayout(radius), gradeY);
        if (problem != null)
        {
            field.Status = problem;
            return false;
        }
        field.Radius = radius;
        field.GroundY = gradeY;
        field.Gate = gate;
        field.Mode = WorkCartFieldState.Farm;
        field.Status = "Farm committed. Waiting for workers.";
        cart.MarkDirty(true);
        return true;
    }

    private string? InspectFieldSite(IServerPlayer player, BlockPos cart, FieldLayout layout, int gradeY)
    {
        int count = 0;
        var examples = new List<string>();
        foreach (var offset in layout.Columns)
        {
            var ground = FieldPosition(cart, gradeY, offset);
            if (FieldGradeWork(player, cart, ground, layout, out _, out _, out var reason)) continue;
            count++;
            if (examples.Count < 3) examples.Add($"{ground.X}, {ground.Z}: {reason}");
        }
        return count == 0 ? null : $"Blocked at {count} columns. {string.Join(" / ", examples)}";
    }

    private static BlockPos FieldPosition(BlockPos cart, int y, (int X, int Z) offset) =>
        new(cart.X + offset.X, y, cart.Z + offset.Z, cart.dimension);

    private bool FieldGradeWork(IPlayer owner, BlockPos cart, BlockPos ground, FieldLayout layout,
        out BlockPos? target, out FieldWorkKind kind, out string reason)
    {
        target = null;
        kind = FieldWorkKind.Cut;
        reason = "chunk unavailable";
        if (FieldCampUsesSurface(cart, ground)) return true;
        var blocks = serverApi!.World.BlockAccessor;
        if (ground.Y < FieldMaximumGrade || ground.Y >= blocks.MapSizeY - FieldMaximumGrade
            || blocks.GetChunkAtBlockPos(ground) == null) return false;
        reason = "claim blocks work";
        if (!CanPlayerModifyBlock(owner, ground) || !CanPlayerModifyBlock(owner, ground.UpCopy())) return false;
        int dx = ground.X - cart.X, dz = ground.Z - cart.Z;
        bool requiresClear = layout.IsBed(dx, dz) || layout.Fence.Contains((dx, dz));
        // Scan above the target plane too. Trees, buildings and fluid are
        // obstacles even when a soil block at the requested grade happens to exist below.
        int top = Math.Max(ground.Y + FieldMaximumGrade, blocks.GetRainMapHeightAt(ground) + 1);
        for (int y = Math.Min(top, blocks.MapSizeY - 1); y >= ground.Y - FieldMaximumGrade; y--)
        {
            BlockPos pos = new(ground.X, y, ground.Z, ground.dimension);
            Block block = blocks.GetBlock(pos);
            if (blocks.GetBlock(pos, BlockLayersAccess.Fluid).IsLiquid())
            {
                reason = "water or ice blocks grading"; return false;
            }
            if (block.Id == 0) continue;
            if (y == ground.Y + 1 && !requiresClear && IsFieldSiteFixture(owner, cart, pos, block))
            {
                if (!IsFieldGround(blocks.GetBlock(ground)))
                { reason = "a cart or storage needs level support"; return false; }
                continue;
            }
            if (y > ground.Y && IsFieldSurfaceDebris(block))
            {
                if (!CanPlayerModifyBlock(owner, pos)) return false;
                target ??= pos;
                continue;
            }
            if (!IsFieldGround(block) || blocks.GetBlockEntity(pos) is { } be && be is not BlockEntitySoilNutrition)
            { reason = "structure or protected block"; return false; }
            if (y > ground.Y)
            {
                // Validate every block that would be removed, not just the next bite.
                for (var check = pos.Copy(); check.Y > ground.Y; check.Y--)
                {
                    Block part = blocks.GetBlock(check);
                    if (!CanPlayerModifyBlock(owner, check)) return false;
                    if (!IsGradeSoil(part) || blocks.GetBlockEntity(check) is BlockEntitySoilNutrition)
                    { reason = "cut includes a non-soil block"; return false; }
                }
                if (!IsFieldGround(blocks.GetBlock(ground)))
                { reason = "cut would open a gap or expose a structure"; return false; }
                target ??= pos;
                return true;
            }
            if (y == ground.Y || target != null) return true;
            for (var check = pos.UpCopy(); check.Y <= ground.Y; check.Y++)
                if (!CanPlayerModifyBlock(owner, check)) return false;
            target = pos.UpCopy();
            kind = FieldWorkKind.Fill;
            return true;
        }
        reason = "ground is too far below the target height";
        return false;
    }

    private bool IsFieldSiteFixture(IPlayer owner, BlockPos cart, BlockPos pos, Block block)
    {
        if (pos.Equals(cart) || block is IMultiblockOffset offset && offset.GetControlBlockPos(pos).Equals(cart))
            return true;
        return packRepository!.GetAmenity(NormalizeStorageRoutingPosition(pos)) is { Kind: "storage" or "storage-target" } storage
            && storage.OwnerUid == owner.PlayerUID;
    }

    private static bool IsGradeSoil(Block? block) =>
        block?.BlockMaterial == EnumBlockMaterial.Soil && block.Code.Path.StartsWith("soil-", StringComparison.Ordinal);
    private static bool IsFieldGround(Block block) => IsGradeSoil(block)
        || block.Code.Domain == "game" && block.BlockMaterial is EnumBlockMaterial.Gravel or EnumBlockMaterial.Sand
        || block is BlockFarmland;
    private static bool IsFieldSurfaceDebris(Block block) => AiTaskFeralKinshipMowGrass.IsMowableGrass(block)
        || FeralKinshipNaturalCleanup.GetPriority(block) is 1 or 2 or 4;
    private static bool IsCropSoil(Block? block) => IsGradeSoil(block)
        && block!.LastCodePart(1) is "medium" or "high" or "veryhigh" or "compost";

    private bool FieldWorkerReady(Entity fox) => serverApi != null && fox.Alive && IsTamedFox(fox)
        && !IsCompanionJuvenile(fox) && !IsFoxAwayFromWorld(fox) && !IsFoxIncapacitated(fox)
        && !HasFoxCommandedStorageJob(fox) && !IsCompanionOwnerOffline(fox) && !IsCompanionFoodRestricted(fox)
        && GetCompanionActivityMode(fox) == CompanionActivityMode.AtEase
        && !ShouldFoxSeekDenShelter(fox) && AllowsWellbeingDuty(fox, demanding: true);

    internal bool TryPlanFieldJob(Entity fox, out FieldJob? job)
    {
        job = null;
        if (!FieldWorkerReady(fox) || HasFoxStorageCargo(fox) || !TryGetFieldCart(fox, out var cart)
            || IsCartRescuePaused(fox, cart!.Pos) || !TryGetOtherWorkCrew(fox, out _, out var record)
            || record == null || !CanStartOtherWorkCrewProduction(fox, cart, record)) return false;
        var field = cart.Field;
        if (field.Worker != 0 && field.WorkerLease > serverApi!.World.ElapsedMilliseconds) return false;
        field.Worker = 0;
        if (field.NextMaintenance > serverApi!.World.ElapsedMilliseconds) return false;
        if (field.Mode == WorkCartFieldState.Forage) job = PlanFieldForage(fox, cart);
        else if (field.Layout is { } layout && GetCompanionBlockAccessPlayer(fox) is { } owner)
            job = PlanFieldFarm(fox, cart, layout, owner);
        return job != null;
    }

    internal bool ReserveFieldJob(Entity fox, FieldJob job)
    {
        if (job.Cart.Field.Worker != 0 || !IsNaturalCleanupTargetAvailable(fox, job.Target)
            || !TryReserveNaturalCleanupTarget(fox, job.Target)) return false;
        job.Cart.Field.Worker = fox.EntityId;
        job.Cart.Field.WorkerLease = serverApi!.World.ElapsedMilliseconds + 15_000;
        return true;
    }

    internal void ReleaseFieldJob(Entity fox, FieldJob job, bool failed)
    {
        if (job.Cart.Field.Worker == fox.EntityId) job.Cart.Field.Worker = 0;
        ReleaseNaturalCleanupTarget(fox, job.Target);
        if (failed)
        {
            MarkNaturalCleanupTargetFailed(fox, job.Target, "Field Cart job interrupted");
            job.Cart.Field.NextMaintenance = serverApi!.World.ElapsedMilliseconds + 2500;
        }
    }

    private FieldJob? PlanFieldFarm(Entity fox, BlockEntityFeralKinshipWorkCart cart, FieldLayout layout, IPlayer owner)
    {
        var f = cart.Field;
        if (f.NextMaintenance > serverApi!.World.ElapsedMilliseconds) return null;
        var blocks = serverApi.World.BlockAccessor;
        int startCut = f.CutSurveyed;
        for (int scanned = 0; f.CutSurveyed < layout.Columns.Length && scanned < 64; scanned++)
        {
            BlockPos ground = FieldPosition(cart.Pos, f.GroundY, layout.Columns[f.CutSurveyed]);
            if (!FieldGradeWork(owner, cart.Pos, ground, layout, out var target, out var kind, out var reason))
            { FieldStatus(cart, $"Blocked at {ground.X}, {ground.Z}: {reason}"); return null; }
            if (target != null && kind == FieldWorkKind.Cut)
            {
                FieldStatus(cart, $"Clearing land · {f.CutSurveyed}/{layout.Columns.Length} columns checked");
                return CreateFieldJob(fox, cart, target, kind);
            }
            f.CutSurveyed++;
        }
        if (f.CutSurveyed != startCut) cart.MarkDirty();
        if (f.CutSurveyed < layout.Columns.Length) return null;
        for (int scanned = 0; f.Graded < layout.Columns.Length && scanned < 64; scanned++)
        {
            BlockPos ground = FieldPosition(cart.Pos, f.GroundY, layout.Columns[f.Graded]);
            if (!FieldGradeWork(owner, cart.Pos, ground, layout, out var target, out var kind, out var reason))
            { FieldStatus(cart, $"Blocked at {ground.X}, {ground.Z}: {reason}"); return null; }
            if (target == null) { f.Graded++; cart.MarkDirty(); continue; }
            string? soil = kind == FieldWorkKind.Fill ? StoredFieldSoil(f, false) : null;
            FieldSupply? supply = kind == FieldWorkKind.Fill && soil == null
                ? FindFieldSupply(fox, stack => stack.Block is { } block && IsGradeSoil(block)) : null;
            if (kind == FieldWorkKind.Fill && soil == null && supply == null)
            { FieldStatus(cart, $"Needs dirt for grading ({f.Graded}/{layout.Columns.Length} columns level)"); return null; }
            FieldStatus(cart, $"Grading {f.Graded}/{layout.Columns.Length} columns");
            return CreateFieldJob(fox, cart, target, kind, supply, soil);
        }
        if (f.Graded < layout.Columns.Length) return null;

        int total = layout.Beds.Length + layout.Fence.Length;
        if (f.Built > 0 && f.Built < total && ++f.CareTurn % 4 == 0
            && PlanFieldCare(fox, cart, layout) is { } care) return care;
        for (int scanned = 0; f.Built < total && scanned < 32; scanned++)
        {
            bool bed = f.Built < layout.Beds.Length;
            var offset = bed ? layout.Beds[f.Built] : layout.Fence[f.Built - layout.Beds.Length];
            var ground = FieldPosition(cart.Pos, f.GroundY, offset);
            var above = ground.UpCopy();
            if (FieldCampUsesSurface(cart.Pos, ground)) { f.Built++; cart.MarkDirty(); continue; }
            if (!CanPlayerModifyBlock(owner, ground) || !CanPlayerModifyBlock(owner, above))
            { FieldStatus(cart, $"Claim blocks work at {ground.X}, {ground.Z}"); break; }
            if (bed)
            {
                if (blocks.GetBlockEntity(ground) is BlockEntityFarmland)
                { f.Built++; cart.MarkDirty(); continue; }
                if (blocks.GetBlockId(above) != 0 || !IsFieldGround(blocks.GetBlock(ground)))
                { FieldStatus(cart, $"Bed is blocked at {ground.X}, {ground.Z}"); break; }
                if (IsCropSoil(blocks.GetBlock(ground)))
                {
                    FieldStatus(cart, $"Tilling beds · {f.Built}/{layout.Beds.Length} ready");
                    return CreateFieldJob(fox, cart, ground, FieldWorkKind.Till);
                }
                string? soil = StoredFieldSoil(f, true);
                FieldSupply? supply = soil == null
                    ? FindFieldSupply(fox, stack => stack.Block is { } block && IsCropSoil(block)) : null;
                if (soil == null && supply == null)
                { FieldStatus(cart, $"Needs medium fertility soil or better · {f.Built}/{layout.Beds.Length} beds ready"); break; }
                return CreateFieldJob(fox, cart, ground, FieldWorkKind.Soil, supply, soil);
            }
            bool gate = offset == layout.Entrance;
            Block current = blocks.GetBlock(above);
            bool openApproach = offset.X == 0 && offset.Z > layout.Entrance.Z
                || !f.Gate && Math.Abs(offset.X) <= 1 && offset.Z >= layout.Entrance.Z;
            if (openApproach || (gate ? IsFieldGate(current) : current is BlockFence))
            { f.Built++; cart.MarkDirty(); continue; }
            if (current.Id != 0) { FieldStatus(cart, $"Fence line is blocked at {above.X}, {above.Z}"); break; }
            FieldSupply? fence = FindFieldSupply(fox, stack => gate ? IsFieldGate(stack.Block) : stack.Block is BlockFence);
            if (fence == null)
            { FieldStatus(cart, gate ? "Needs a fence gate" : $"Needs fences · {total - f.Built} boundary positions left"); break; }
            FieldStatus(cart, "Putting up fences");
            return CreateFieldJob(fox, cart, above, FieldWorkKind.Fence, fence);
        }

        if (f.Built >= total) FieldStatus(cart, "Farm built · tending crops");
        return PlanFieldCare(fox, cart, layout);
    }

    private FieldJob? PlanFieldCare(Entity fox, BlockEntityFeralKinshipWorkCart cart, FieldLayout layout)
    {
        var f = cart.Field;
        var blocks = serverApi!.World.BlockAccessor;
        int ready = Math.Min(f.Built, layout.Beds.Length);
        if (ready == 0) return null;
        for (int n = 0; n < Math.Min(ready, 48); n++)
        {
            var offset = layout.Beds[f.MaintenanceIndex++ % ready];
            var ground = FieldPosition(cart.Pos, f.GroundY, offset);
            var target = ground.UpCopy();
            if (blocks.GetBlockEntity(ground) is not BlockEntityFarmland farm
                || !CanCompanionModifyBlock(fox, ground) || !CanCompanionModifyBlock(fox, target)) continue;
            Block block = blocks.GetBlock(target);
            if (block is BlockCrop && IsFinishedProductBlock(block, target))
            {
                if (TryGetFoxStorage(fox, out _)) return CreateFieldJob(fox, cart, target, FieldWorkKind.Harvest);
                continue;
            }
            if (block.Id == 0 && farm.CanPlant())
            {
                f.BedSeeds.TryGetValue(FieldLayout.BedKey(offset.X, offset.Z), out string? seed);
                var supply = FindFieldSupply(fox, s => FieldSeedCrop(s) != null && (seed == null || s.Collectible.Code.ToString() == seed));
                if (supply != null) return CreateFieldJob(fox, cart, target, FieldWorkKind.Plant, supply);
                continue;
            }
            if (block is not BlockCrop || farm.MoistureLevel >= FieldDryThreshold) continue;
            if (f.Water < 2.5f)
                return CreateFieldJob(fox, cart, cart.Pos, FieldWorkKind.Refill);
            return CreateFieldJob(fox, cart, target, FieldWorkKind.Water);
        }
        return null;
    }

    private FieldJob? CreateFieldJob(Entity fox, BlockEntityFeralKinshipWorkCart cart, BlockPos target,
        FieldWorkKind kind, FieldSupply? supply = null, string? storedSoil = null)
    {
        if (!IsNaturalCleanupTargetAvailable(fox, target) || IsNaturalCleanupTargetBackedOff(target)) return null;
        var around = kind is FieldWorkKind.Soil or FieldWorkKind.Till ? target.UpCopy() : target;
        bool FoundApproach(out Vec3d? point) => kind switch
        {
            FieldWorkKind.Refill => TryGetFoxStorageApproachTarget(fox, around, out point),
            FieldWorkKind.Soil or FieldWorkKind.Till or FieldWorkKind.Plant or FieldWorkKind.Harvest or FieldWorkKind.Water
                => TryGetFertilizerApproachTarget(fox, around, out point),
            FieldWorkKind.Gather when IsRipeResinLog(serverApi!.World.BlockAccessor.GetBlock(target))
                => TryGetResinApproach(fox, around, out point),
            _ => TryGetNaturalCleanupApproachTarget(fox, around, out point,
                p => kind == FieldWorkKind.Gather
                    || Math.Abs(p.X - target.X - .5) >= .75 || Math.Abs(p.Z - target.Z - .5) >= .75)
        };
        if (!FoundApproach(out var approach) || approach == null)
        { FieldStatus(cart, $"Can't reach {target.X}, {target.Y}, {target.Z}"); return null; }
        return new(cart, target, approach, kind, serverApi!.World.BlockAccessor.GetBlockId(target), supply, storedSoil);
    }

    private FieldSupply? FindFieldSupply(Entity worker, System.Func<ItemStack, bool> match)
    {
        foreach (var record in packRepository!.GetAmenitiesForOwner(GetCompanionOwnerUid(worker)))
        {
            var pos = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            if (!TryGetDutySupply(worker, pos, out var container)) continue;
            for (int i = 0; i < container!.Inventory.Count; i++)
            {
                ItemSlot? slot = container.Inventory[i];
                if (slot?.Itemstack is not { StackSize: > 0 } stack || !slot.CanTake()
                    || !CompanionFertilizer.SupportedSourceSlot(slot) || !match(stack)
                    || !StorageRoutingAccepts(record, stack)) continue;
                if (TryGetFoxStorageApproachTarget(worker, pos, out var approach) && approach != null)
                    return new(pos, i, stack.Id, stack.Class, approach);
            }
        }
        return null;
    }

    internal bool TakeFieldSupply(Entity worker, FieldJob job)
    {
        if (job.Supply is not { } supply || HasFoxStorageCargo(worker)
            || worker.Pos.SquareDistanceTo(supply.Approach) > 2.25 || !CanContinueFieldJob(worker, job)
            || !TryGetDutySupply(worker, supply.Position, out var container)
            || supply.Slot >= container!.Inventory.Count) return false;
        ItemSlot? slot = container.Inventory[supply.Slot];
        if (slot?.Itemstack is not { StackSize: > 0 } stack || stack.Id != supply.Id || stack.Class != supply.Class
            || !CompanionFertilizer.SupportedSourceSlot(slot) || !slot.CanTake()
            || !StorageRoutingAccepts(packRepository!.GetAmenity(supply.Position)!, stack)) return false;
        ItemStack one = stack.Clone();
        one.StackSize = 1;
        if (--stack.StackSize == 0) slot.Itemstack = null;
        SetFieldCargo(worker, one, supply.Position);
        slot.MarkDirty();
        (container as BlockEntity)?.MarkDirty();
        return true;
    }

    internal bool CanContinueFieldJob(Entity worker, FieldJob job) =>
        FieldWorkerReady(worker) && TryGetFieldCart(worker, out var cart) && ReferenceEquals(cart, job.Cart)
        && cart!.Field.Worker == worker.EntityId && !IsCartRescuePaused(worker, cart.Pos)
        && (cart.Field.Mode == WorkCartFieldState.Forage) == (job.Kind == FieldWorkKind.Gather)
        && serverApi!.World.BlockAccessor.GetChunkAtBlockPos(job.Target) != null
        && CanCompanionModifyBlock(worker, job.Target)
        && (job.Kind is not (FieldWorkKind.Plant or FieldWorkKind.Water or FieldWorkKind.Fence or FieldWorkKind.Harvest)
            || CanCompanionModifyBlock(worker, job.Target.DownCopy()))
        && serverApi.World.BlockAccessor.GetBlockId(job.Target) == job.ExpectedBlock;

    internal void RenewFieldJob(FieldJob job) =>
        job.Cart.Field.WorkerLease = serverApi!.World.ElapsedMilliseconds + 15_000;

    private static void FieldStatus(BlockEntityFeralKinshipWorkCart cart, string status)
    {
        if (cart.Field.Status == status) return;
        cart.Field.Status = status;
        cart.MarkDirty(true);
    }

    private string? StoredFieldSoil(WorkCartFieldState field, bool fertile) => field.Fill
        .Where(pair => pair.Value > 0 && serverApi!.World.GetBlock(new AssetLocation(pair.Key)) is { } block
            && (fertile ? IsCropSoil(block) : IsGradeSoil(block)))
        .OrderBy(pair => IsCropSoil(serverApi!.World.GetBlock(new AssetLocation(pair.Key))))
        .Select(pair => pair.Key).FirstOrDefault();

    private static bool IsFieldGate(Block? block) => block is BlockFenceGate or BlockFenceGateRoughHewn;

    private BlockCrop? FieldSeedCrop(ItemStack seedStack)
    {
        if (seedStack.Collectible is not ItemPlantableSeed seed || seed.Variant?["type"] is not { Length: > 0 } type
            || type == "bellpepper") return null;
        return serverApi!.World.GetBlock(seed.CodeWithPath("crop-" + type + "-1")) as BlockCrop;
    }

    private void SetFieldCargo(Entity worker, ItemStack stack, BlockPos? source = null)
    {
        ClearFoxStorageFailedTargets(worker);
        ClearFoxStorageReturnSource(worker);
        if (source != null) SetFoxStorageReturnSource(worker, source);
        worker.WatchedAttributes.SetBool(FoxStorageCommandedCarryKey, false);
        worker.WatchedAttributes.SetItemstack(FoxStorageCarryKey, stack);
        worker.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
    }

    private void ConsumeFieldCargo(Entity worker)
    {
        worker.WatchedAttributes.SetItemstack(FoxStorageCarryKey, null);
        worker.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
        ClearFoxStorageReturnSource(worker);
    }
}
