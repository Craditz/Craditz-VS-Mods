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
    private const string RuinDiscardKey = "feralKinshipRuinExcavationDrop";
    private const string RuinStructuralDropKey = "feralKinshipRuinStructuralDrop";
    private readonly Dictionary<string, RuinSurvey> ruinSurveys = new(StringComparer.Ordinal);
    private int ruinSurveyOffset;

    internal void SendFoxWorkCartRuins(FoxWorkCartAssignmentStatePacket state, bool enabled, bool takeBlocks)
        => clientChannel?.SendPacket(new FoxWorkCartAssignmentRequestPacket
        { X = state.X, Y = state.Y, Z = state.Z, Dimension = state.Dimension,
            SetRuins = true, RuinsEnabled = enabled, RuinsTakeBlocks = takeBlocks });

    private sealed class RuinSite
    {
        internal string Id = "";
        internal Cuboidi Bounds = null!;
        internal readonly List<BlockPos> Loot = new();
        internal readonly List<BlockPos> Structure = new();
        internal readonly List<BlockPos> Cover = new();
    }
    private sealed class RuinSurvey
    {
        internal BlockPos Cart = null!;
        internal float Radius;
        internal List<RuinSite> Sites = new();
        internal IEnumerator<(RuinSite Site, BlockPos Pos)>? Scan;
        internal long RefreshAt;
        internal bool Complete;
    }

    private bool AssignedToRuins(Entity fox) => packRepository?.GetWorkCartForFox(
        GetDomesticationStatus(fox)?.GetString(FoxIdKey, "") ?? "")?.Kind == "ruins";

    private static bool IsRecordedRuin(GeneratedStructure structure)
    {
        if (structure.Location == null) return false;
        string kind = structure.Code?.Split('/').LastOrDefault() ?? "";
        // These native abandoned-cache/translocator records contain ruin loot
        // but their generator codes do not include the word 'ruin'.
        return kind is "buriedtreasurechest" or "gates" or "arcticsupplies"
            || (structure.Code?.Contains("ruin", StringComparison.OrdinalIgnoreCase) ?? false)
            || (structure.Group?.Contains("ruin", StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private RuinSurvey SurveyRuins(FoxWorkCartRecord record)
    {
        BlockPos pos = new(record.X, record.Y, record.Z, record.Dimension);
        float radius = GetOwnerWorkCartRadius(record.OwnerUid, record.Kind);
        string key = WorkCartPositionKey(pos);
        long now = serverApi!.World.ElapsedMilliseconds;
        if (ruinSurveys.TryGetValue(key, out var previous)
            && Math.Abs(previous.Radius - radius) < .01 && (!previous.Complete || now < previous.RefreshAt)) return previous;
        previous?.Scan?.Dispose();
        RuinSurvey survey = new() { Cart = pos, Radius = radius, RefreshAt = now + 60000 };
        ruinSurveys[key] = survey;
        // Native overworld structures do not identify equivalent positions in
        // other dimensions. Never apply an overworld record to another world.
        if (pos.dimension == 0)
        {
            int r = (int)Math.Ceiling(radius);
            HashSet<string> seen = new(StringComparer.Ordinal);
            serverApi.World.BlockAccessor.WalkStructures(
                new BlockPos(pos.X - r, 0, pos.Z - r, 0),
                new BlockPos(pos.X + r, serverApi.World.BlockAccessor.MapSizeY - 1, pos.Z + r, 0), structure =>
                {
                    if (!IsRecordedRuin(structure) || survey.Sites.Count >= 64) return;
                    var b = structure.Location;
                    double nearestX = Math.Clamp(pos.X + .5, b.X1, b.X2);
                    double nearestZ = Math.Clamp(pos.Z + .5, b.Z1, b.Z2);
                    if ((nearestX - pos.X - .5) * (nearestX - pos.X - .5)
                        + (nearestZ - pos.Z - .5) * (nearestZ - pos.Z - .5) > radius * radius) return;
                    string id = $"{structure.Code}|{b.X1},{b.Y1},{b.Z1}:{b.X2},{b.Y2},{b.Z2}";
                    if (seen.Add(id)) survey.Sites.Add(new RuinSite { Id = id, Bounds = b.Clone() });
                });
        }
        survey.Scan = RuinSurveyCells(survey).GetEnumerator();
        return survey;
    }

    private IEnumerable<(RuinSite, BlockPos)> RuinSurveyCells(RuinSurvey survey)
    {
        foreach (var site in survey.Sites)
        {
            var b = site.Bounds;
            int radius = (int)Math.Ceiling(survey.Radius);
            for (int x = Math.Max(b.X1 - 2, survey.Cart.X - radius); x <= Math.Min(b.X2 + 2, survey.Cart.X + radius); x++)
            for (int z = Math.Max(b.Z1 - 2, survey.Cart.Z - radius); z <= Math.Min(b.Z2 + 2, survey.Cart.Z + radius); z++)
            {
                var surface = new BlockPos(x, survey.Cart.Y, z, survey.Cart.dimension);
                if (!InsideRuinRadius(survey, surface)) continue;
                // Survey the actual generated volume first, including buried
                // containers. A single surface probe supplies exploratory soil.
                for (int y = Math.Max(1, b.Y1 - 1); y <= Math.Min(serverApi!.World.BlockAccessor.MapSizeY - 2, b.Y2 + 2); y++)
                    yield return (site, new BlockPos(x, y, z, surface.dimension));
                surface.Y = serverApi!.World.BlockAccessor.GetRainMapHeightAt(surface);
                yield return (site, surface);
            }
        }
    }

    private void MaintainRuinsCarts()
    {
        if (serverApi == null || packRepository?.Loaded != true) return;
        var carts = packRepository.GetAllWorkCarts().Where(c => c.Kind == "ruins" && c.AssignedFoxIds.Count > 0).ToArray();
        HashSet<string> active = new(StringComparer.Ordinal);
        int budget = 384;
        int start = carts.Length == 0 ? 0 : ruinSurveyOffset++ % carts.Length;
        for (int i = 0; i < carts.Length; i++)
        {
            var record = carts[(start + i) % carts.Length];
            var pos = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            var cart = EnsureWorkCartTools(pos);
            if (cart == null) continue;
            string key = WorkCartPositionKey(pos); active.Add(key);
            var survey = SurveyRuins(record);
            int share = Math.Min(budget, Math.Max(32, 384 / Math.Max(1, carts.Length)));
            while (share-- > 0 && budget-- > 0 && !survey.Complete)
            {
                if (survey.Scan?.MoveNext() != true) { survey.Complete = true; survey.RefreshAt = serverApi.World.ElapsedMilliseconds + 60000; survey.Scan?.Dispose(); survey.Scan = null; break; }
                var (site, at) = survey.Scan.Current;
                if (serverApi.World.BlockAccessor.GetChunkAtBlockPos(at) == null) continue;
                Block block = serverApi.World.BlockAccessor.GetBlock(at);
                if (block.Id == 0) continue;
                if (IsRuinLoot(block, at)) { if (site.Loot.Count < 1024 && !site.Loot.Contains(at)) site.Loot.Add(at); }
                else if (RuinSoft(block)) { if (site.Cover.Count < 2048 && !site.Cover.Contains(at)) site.Cover.Add(at); }
                else if (RuinSalvage(block, at) && site.Bounds.Contains(at.X, at.Y, at.Z))
                { if (site.Structure.Count < 4096 && !site.Structure.Contains(at)) site.Structure.Add(at); }
            }
            if (!cart.Ruins.Enabled) cart.Ruins.Status = "Ruin work paused.";
            else if (survey.Sites.Count == 0) cart.Ruins.Status = "No natively recorded ruin sites in range.";
            else if (!survey.Complete) cart.Ruins.Status = $"Surveying {survey.Sites.Count} recorded ruin site(s).";
            else if (cart.Ruins.Inspections.Count(p => p.Value.Visits == 15 && p.Value.Digs >= 12) >= survey.Sites.Count
                && survey.Sites.All(s => s.Loot.All(p => !IsRuinLoot(serverApi.World.BlockAccessor.GetBlock(p), p))))
                cart.Ruins.Status = "Inspection complete; no further reachable loot found. Periodically checking for changes.";
            cart.MarkDirty(true);
        }
        foreach (var stale in ruinSurveys.Keys.Where(k => !active.Contains(k)).ToArray())
        { ruinSurveys[stale].Scan?.Dispose(); ruinSurveys.Remove(stale); }
    }

    private static bool InsideRuinRadius(RuinSurvey survey, BlockPos at)
    {
        double dx = at.X - survey.Cart.X, dz = at.Z - survey.Cart.Z;
        return at.dimension == survey.Cart.dimension && dx * dx + dz * dz <= survey.Radius * survey.Radius;
    }
    private static bool InRuinArea(RuinSite site, BlockPos at, int margin = 2) => at.X >= site.Bounds.X1 - margin
        && at.X <= site.Bounds.X2 + margin && at.Z >= site.Bounds.Z1 - margin && at.Z <= site.Bounds.Z2 + margin
        && at.Y >= site.Bounds.Y1 - 1;

    private bool IsRuinLoot(Block block, BlockPos at) => block is BlockLootVessel
        || block.Code?.Path.StartsWith("bonysoil", StringComparison.Ordinal) == true
        || RuinInventory(at) != null;

    private InventoryBase? RuinInventory(BlockPos at)
    {
        if (serverApi == null) return null;
        var be = serverApi.World.BlockAccessor.GetBlockEntity(at);
        if (be is BlockEntityGenericTypedContainer typed && typed.isPerPlayer) return null;
        if (be?.Block?.Code?.Domain == "feralkinshipcompanions") return null;
        return (be as IBlockEntityContainer)?.Inventory as InventoryBase;
    }
    private static bool RuinSoft(Block b) => b.EntityClass == null && b.BlockMaterial is
        EnumBlockMaterial.Soil or EnumBlockMaterial.Sand or EnumBlockMaterial.Gravel or EnumBlockMaterial.Snow
        or EnumBlockMaterial.Plant or EnumBlockMaterial.Leaves;
    private bool RuinSalvage(Block b, BlockPos at)
    {
        if (b.Id == 0 || b.IsLiquid() || b.Code?.Domain == "feralkinshipcompanions"
            || b.BlockMaterial is EnumBlockMaterial.Air or EnumBlockMaterial.Mantle or EnumBlockMaterial.Meta) return false;
        var entity = serverApi!.World.BlockAccessor.GetBlockEntity(at);
        if (entity is BlockEntityGenericTypedContainer typed && typed.isPerPlayer) return false;
        // Containers are handled by the loot path. Chiseled blocks, clutter,
        // doors and other non-container entities still use native breaking.
        return entity is not IBlockEntityContainer;
    }
    private bool RuinNeedsPick(Block b, BlockPos at) => b is not BlockLootVessel
        && b.GetBlockMaterial(serverApi!.World.BlockAccessor, at) is EnumBlockMaterial.Stone or EnumBlockMaterial.Ore
            or EnumBlockMaterial.Brick or EnumBlockMaterial.Ceramic or EnumBlockMaterial.Metal or EnumBlockMaterial.Ice;

    private bool TryRuinsWorker(Entity fox, out BlockEntityFeralKinshipWorkCart? cart, out RuinSurvey? survey, bool hauling = false)
    {
        cart = null; survey = null;
        if (serverApi == null || !fox.Alive || !IsTamedFox(fox) || IsCompanionJuvenile(fox)
            || IsFoxAwayFromWorld(fox) || IsFoxIncapacitated(fox) || HasFoxCommandedStorageJob(fox)
            || !AllowsWellbeingDuty(fox, demanding: !hauling) || ShouldFoxSeekDenShelter(fox)
            || GetCompanionActivityMode(fox) != CompanionActivityMode.AtEase
            || !TryGetAssignedWorkCart(fox, false, out var record, out var pos, false)
            || record?.Kind != "ruins" || pos == null || IsCartRescuePaused(fox, pos)) return false;
        cart = EnsureWorkCartTools(pos);
        if (cart?.Ruins.Enabled != true) return false;
        survey = SurveyRuins(record);
        return true;
    }

    private bool RuinUseAllowed(Entity fox, BlockPos at)
    {
        var owner = GetCompanionBlockAccessPlayer(fox);
        return owner != null && serverApi!.World.Claims.TestAccess(owner, at, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted;
    }

    private bool RuinBlockSafe(Entity fox, RuinSurvey survey, BlockPos at, bool breaking)
    {
        if (serverApi == null || !InsideRuinRadius(survey, at)
            || serverApi.World.BlockAccessor.GetChunkAtBlockPos(at) == null || !RuinUseAllowed(fox, at)
            || breaking && !CanCompanionModifyBlock(fox, at)) return false;
        double dx = at.X - survey.Cart.X, dz = at.Z - survey.Cart.Z;
        if (dx * dx + dz * dz < 9 || serverApi.World.BlockAccessor.GetBlock(at, BlockLayersAccess.Fluid).IsLiquid()) return false;
        if (!breaking) return true;
        return !serverApi.World.GetEntitiesAround(at.ToVec3d().Add(.5, 1, .5), .8f, 1.4f,
            e => e.Alive && e is EntityAgent && Math.Abs(e.Pos.X - at.X - .5) < .8
                && Math.Abs(e.Pos.Z - at.Z - .5) < .8 && e.Pos.Y >= at.Y + .5 && e.Pos.Y < at.Y + 2.5).Any();
    }

    private bool RuinApproach(Entity fox, BlockPos at, out Vec3d? approach)
    {
        double eye = Math.Min(1, fox.Properties.SpawnCollisionBox.YSize * .65);
        return TryGetNaturalCleanupApproachTarget(fox, at, out approach,
            p => !(Math.Abs(p.X - at.X - .5) < .8 && Math.Abs(p.Z - at.Z - .5) < .8)
                && new[] { (0d, 0d), (-.4, 0d), (.4, 0d), (0d, -.4), (0d, .4) }
                    .All(offset => MiningLineClear(p.AddCopy(offset.Item1, eye, offset.Item2), at)));
    }

    private bool TryCreateRuinsPlan(Entity fox, out FoxStoragePlan? plan)
    {
        plan = null;
        if (HasFoxStorageCargo(fox) || !TryRuinsWorker(fox, out var cart, out var survey) || cart == null || survey == null) return false;
        if (!TryGetFoxStorage(fox, out var storage) || storage == null)
        { cart.Ruins.Status = "Waiting for available storage."; return false; }
        if (!TryGetOtherWorkCrew(fox, out _, out var record) || record == null
            || !CanStartOtherWorkCrewProduction(fox, cart, record)) return false;
        foreach (var site in survey.Sites.OrderBy(s => s.Bounds.ShortestDistanceFrom((int)fox.Pos.X, (int)fox.Pos.Y, (int)fox.Pos.Z)))
        {
            foreach (var loot in site.Loot.Where(p => IsRuinLoot(serverApi.World.BlockAccessor.GetBlock(p), p))
                .OrderBy(p => fox.Pos.SquareDistanceTo(p.ToVec3d())).Take(128))
            {
                Block b = serverApi.World.BlockAccessor.GetBlock(loot);
                if (!IsRuinLoot(b, loot)) continue;
                if (!RuinUseAllowed(fox, loot) || !CanCompanionModifyBlock(fox, loot)) continue;
                if (TryRuinBlockPlan(fox, cart, survey, site, loot, "loot", storage, out plan)) return true;
                // Known buried loot drives a real descending access route.
                foreach (var cut in RuinAccessCells(fox, survey, loot).Distinct()
                    .Where(p => serverApi.World.BlockAccessor.GetBlockId(p) != 0).OrderByDescending(p => p.Y).Take(512))
                    if (TryRuinBlockPlan(fox, cart, survey, site, cut, "access", storage, out plan))
                    { plan!.RuinGoal = loot.Copy(); return true; }
            }
            var inspection = RuinInspectionFor(cart, site.Id);
            if (survey.Complete && !site.Cover.Any(RuinExplorable)) inspection.Digs = 12;
            // Even a completely empty ruin receives four physical inspection
            // visits and up to twelve exploratory cuts, once per placed cart.
            if (inspection.Digs < 12)
            {
                foreach (var cover in site.Cover.Where(RuinExplorable)
                    .OrderBy(p => fox.Pos.SquareDistanceTo(p.ToVec3d())).Take(96))
                    if (TryRuinBlockPlan(fox, cart, survey, site, cover, "explore", storage, out plan)) return true;
            }
            if (inspection.Visits != 15)
            {
                var b = site.Bounds;
                (int X, int Z)[] corners = { (b.X1 - 1, b.Z1 - 1), (b.X2 + 1, b.Z1 - 1), (b.X1 - 1, b.Z2 + 1), (b.X2 + 1, b.Z2 + 1) };
                for (int i = 0; i < corners.Length; i++)
                {
                    if ((inspection.Visits & (1 << i)) != 0) continue;
                    var at = new BlockPos(corners[i].X, b.Y1, corners[i].Z, cart.Pos.dimension);
                    at.Y = serverApi.World.BlockAccessor.GetRainMapHeightAt(at) + 1;
                    if (!RuinBlockSafe(fox, survey, at, false) || !TryGetNaturalCleanupApproachTarget(fox, at, out var approach) || approach == null) continue;
                    if (!TryReserveNaturalCleanupTarget(fox, at)) continue;
                    plan = RuinPlan(fox, cart, site, at, approach, storage, "inspect"); plan.RuinVisit = 1 << i; return true;
                }
            }
            if (cart.Ruins.TakeBlocks)
            {
                foreach (var structural in site.Structure.Where(p => RuinSalvage(serverApi.World.BlockAccessor.GetBlock(p), p))
                    .OrderByDescending(p => p.Y).ThenBy(p => fox.Pos.SquareDistanceTo(p.ToVec3d())).Take(128))
                    if (TryRuinBlockPlan(fox, cart, survey, site, structural, "salvage", storage, out plan)) return true;
            }
        }
        if (survey.Complete) cart.Ruins.Status = "No accessible work right now; checking claims, approaches, storage and pickaxes as the site changes.";
        return TryCreateOtherWorkCrewPickup(fox, cart, record, out plan, idle: true);
    }

    // Buried ground below intact masonry is not an exploratory cut. Keep
    // permission and temporary approach failures pending; only physical cover
    // determines whether the finite exploration budget has been exhausted.
    private bool RuinExplorable(BlockPos at)
    {
        var accessor = serverApi!.World.BlockAccessor;
        if (!RuinSoft(accessor.GetBlock(at))) return false;
        var above = accessor.GetBlock(at.UpCopy());
        return above.Id == 0 || RuinSoft(above);
    }

    internal bool TryTakeRuinDroppedItem(Entity fox, FoxStoragePlan plan)
    {
        if (HasFoxStorageCargo(fox) || !CanContinueRuinPlan(fox, plan)
            || !droppedItemReservations.TryGetValue(plan.ItemEntityId, out long worker) || worker != fox.EntityId
            || serverApi!.World.GetEntityById(plan.ItemEntityId) is not EntityItem item
            || !CompanionNavigation.CanReachDroppedItem(fox, item) || item.Itemstack == null
            || !AllowsWellbeingCargo(fox, item.Itemstack)
            || CompanionPickupPolicy.IsCorpse(item.Itemstack.Collectible?.GetType())
            || !CanFoxStorageAcceptStack(plan.StoragePos, item.Itemstack)) return false;
        var taken = item.Slot.TakeOutWhole();
        if (taken == null || taken.StackSize <= 0) return false;
        UpdateDroppedItemEntity(item);
        droppedItemReservations.Remove(item.EntityId);
        SetRuinsCargo(fox, taken);
        return true;
    }

    private static RuinInspection RuinInspectionFor(BlockEntityFeralKinshipWorkCart cart, string id)
    {
        if (!cart.Ruins.Inspections.TryGetValue(id, out var inspection)) cart.Ruins.Inspections[id] = inspection = new();
        return inspection;
    }

    private IEnumerable<BlockPos> RuinAccessCells(Entity fox, RuinSurvey survey, BlockPos loot)
    {
        int head = Math.Max(2, (int)Math.Ceiling(fox.Properties.SpawnCollisionBox.YSize));
        foreach (var d in new[] { (X: -1, Z: 0), (X: 1, Z: 0), (X: 0, Z: -1), (X: 0, Z: 1) }
            .OrderBy(d => fox.Pos.SquareDistanceTo(loot.ToVec3d().Add(d.X * 8, 4, d.Z * 8))))
        {
            for (int step = 1; step <= 48; step++)
            {
                var feet = new BlockPos(loot.X + d.X * step, loot.Y + step - 1, loot.Z + d.Z * step, loot.dimension);
                if (!InsideRuinRadius(survey, feet)) break;
                int surface = serverApi!.World.BlockAccessor.GetRainMapHeightAt(feet);
                for (int lateral = -1; lateral <= 1; lateral++)
                for (int dy = 0; dy < head; dy++) yield return feet.AddCopy(d.Z * lateral, dy, d.X * lateral);
                if (feet.Y > surface) break;
            }
        }
    }

    private FoxStoragePlan RuinPlan(Entity fox, BlockEntityFeralKinshipWorkCart cart, RuinSite site, BlockPos at,
        Vec3d approach, BlockPos storage, string action) => new()
    {
        RuinTarget = at.Copy(), RuinBlockId = serverApi!.World.BlockAccessor.GetBlockId(at), RuinCartPos = cart.Pos.Copy(),
        RuinSiteId = site.Id, RuinAction = action, ItemTarget = approach, StoragePos = storage,
        StorageTarget = GetFoxStorageApproachTarget(fox, storage), MoveSpeed = .022f
    };

    private bool TryRuinBlockPlan(Entity fox, BlockEntityFeralKinshipWorkCart cart, RuinSurvey survey, RuinSite site,
        BlockPos at, string action, BlockPos storage, out FoxStoragePlan? plan)
    {
        plan = null;
        if (!RuinBlockSafe(fox, survey, at, true) || IsNaturalCleanupTargetBackedOff(at) || !IsNaturalCleanupTargetAvailable(fox, at)) return false;
        Block b = serverApi!.World.BlockAccessor.GetBlock(at);
        if (b.Id == 0 || b.IsLiquid()) return false;
        var inventory = RuinInventory(at);
        if (action == "loot")
        {
            if (!IsRuinLoot(b, at)) return false;
            if (inventory != null && (inventory.TakeLocked || inventory.openedByPlayerGUIds.Count > 0)) return false;
            var item = inventory?.FirstOrDefault(s => !s.Empty && s.CanTake());
            if (item?.Itemstack != null)
            {
                if (!AllowsWellbeingCargo(fox, item.Itemstack)
                    || !TryGetFoxStorage(fox, out var destination, item.Itemstack, excludedStoragePositions: new[] { at }) || destination == null) return false;
                storage = destination;
            }
        }
        else if (action == "salvage")
        { if (!cart.Ruins.TakeBlocks || !site.Bounds.Contains(at.X, at.Y, at.Z) || !RuinSalvage(b, at)) return false; }
        else if (!RuinSoft(b) && (action != "access" || !RuinSalvage(b, at))) return false;
        if (action == "explore" && !RuinExplorable(at)) return false;
        if (!RuinApproach(fox, at, out var approach) || approach == null || !TryReserveNaturalCleanupTarget(fox, at)) return false;
        plan = RuinPlan(fox, cart, site, at, approach, storage!, action);
        if (inventory == null && RuinNeedsPick(b, at))
        {
            plan.RuinToolIndex = cart.Tools.Reserve(plan, b.GetRequiredMiningTier(serverApi.World, at));
            if (plan.RuinToolIndex < 0)
            { ReleaseNaturalCleanupTarget(fox, at); plan = null; cart.Ruins.Status = "Waiting for a suitable pickaxe."; return false; }
        }
        var selection = new BlockSelection { Position = at, Block = b, Face = BlockFacing.UP };
        double speed = plan.RuinToolIndex < 0 ? 1 : cart.Tools[plan.RuinToolIndex].Itemstack!.Collectible.GetMiningSpeed(
            cart.Tools[plan.RuinToolIndex].Itemstack!, selection, b, GetCompanionBlockAccessPlayer(fox));
        plan.RuinWorkMs = (long)(1000 * Math.Clamp(b.GetResistance(serverApi.World.BlockAccessor, at) / Math.Max(.1, speed), .8, 20));
        cart.Ruins.Status = action == "loot" ? "Recovering ruin loot." : action == "salvage" ? "Salvaging ruin blocks." : "Excavating and inspecting a recorded ruin.";
        return true;
    }

    internal bool CanContinueRuinPlan(Entity fox, FoxStoragePlan plan)
    {
        if (!TryRuinsWorker(fox, out var cart, out var survey, hauling: plan.RuinAction == "pickup") || cart == null || survey == null
            || plan.RuinCartPos?.Equals(cart.Pos) != true) return false;
        if (plan.RuinAction == "pickup")
            return serverApi!.World.GetEntityById(plan.ItemEntityId) is EntityItem item && item.Alive
                && RuinBlockSafe(fox, survey, item.Pos.AsBlockPos, false)
                && survey.Sites.Any(s => InRuinArea(s, item.Pos.AsBlockPos, 4))
                && (cart.Ruins.TakeBlocks || !item.Attributes.GetBool(RuinDiscardKey) && !item.Attributes.GetBool(RuinStructuralDropKey));
        var at = plan.RuinTarget;
        if (at == null || !survey.Sites.Any(s => s.Id == plan.RuinSiteId)
            || !RuinBlockSafe(fox, survey, at, plan.RuinAction != "inspect")
            || !naturalCleanupReservations.TryGetValue(NaturalCleanupKey(at), out long worker) || worker != fox.EntityId) return false;
        if (plan.RuinAction == "inspect") return true;
        if (plan.RuinGoal != null && (!RuinUseAllowed(fox, plan.RuinGoal) || !CanCompanionModifyBlock(fox, plan.RuinGoal))) return false;
        Block b = serverApi!.World.BlockAccessor.GetBlock(at);
        if (b.Id != plan.RuinBlockId) return false;
        if (plan.RuinAction == "salvage" && !cart.Ruins.TakeBlocks) return false;
        if (plan.RuinAction == "explore" && !RuinExplorable(at)) return false;
        var inventory = RuinInventory(at);
        if (plan.RuinAction == "loot" && !IsRuinLoot(b, at)) return false;
        if (inventory != null && (inventory.TakeLocked || inventory.openedByPlayerGUIds.Count > 0)) return false;
        return !RuinNeedsPick(b, at) || inventory != null || plan.RuinToolIndex >= 0
            && cart.Tools.Owns(plan.RuinToolIndex, plan)
            && cart.Tools.IsUsableTool(cart.Tools[plan.RuinToolIndex], b.GetRequiredMiningTier(serverApi.World, at));
    }

    internal void ReleaseRuinPlan(Entity fox, FoxStoragePlan plan)
    {
        ReleaseNaturalCleanupTarget(fox, plan.RuinTarget);
        if (plan.RuinCartPos != null) EnsureWorkCartTools(plan.RuinCartPos)?.Tools.Release(plan);
    }

    internal bool ExecuteRuinPlan(Entity fox, FoxStoragePlan plan)
    {
        if (HasFoxStorageCargo(fox) || !CanContinueRuinPlan(fox, plan) || plan.RuinTarget == null
            || fox.Pos.SquareDistanceTo(plan.ItemTarget) > 2.2 * 2.2) return false;
        var cart = EnsureWorkCartTools(plan.RuinCartPos!)!;
        var at = plan.RuinTarget;
        if (plan.RuinAction == "inspect")
        { RuinInspectionFor(cart, plan.RuinSiteId).Visits |= plan.RuinVisit; cart.MarkDirty(true); return false; }
        if (!MiningLineClear(fox.Pos.XYZ.AddCopy(0, Math.Min(1, fox.Properties.SpawnCollisionBox.YSize * .65), 0), at)
            || fox.Pos.SquareDistanceTo(at.ToVec3d().Add(.5, .5, .5)) > 3.5 * 3.5)
        {
            MarkNaturalCleanupTargetFailed(fox, at, "ruin-reach-obstructed");
            cart.Ruins.Status = "Clearing the approach before returning to blocked loot.";
            return false;
        }
        var inventory = RuinInventory(at);
        if (inventory != null)
        {
            var slot = inventory.FirstOrDefault(s => !s.Empty && s.CanTake());
            if (slot != null)
            {
                if (!TryGetFoxStorage(fox, out _, slot.Itemstack, excludedStoragePositions: new[] { at }) || !RuinUseAllowed(fox, at)) return false;
                var taken = slot.TakeOutWhole(); if (taken == null) return false;
                slot.MarkDirty(); serverApi!.World.BlockAccessor.GetBlockEntity(at)?.MarkDirty(true);
                SetRuinsCargo(fox, taken); cart.Ruins.LootTrips++;
                // Empty chest pickup uses the normal native break. No synthetic
                // chest is supplied when its drop definition returns nothing.
                if (inventory.Empty && CanCompanionModifyBlock(fox, at)) BreakRuinBlock(fox, cart, plan, true);
                cart.MarkDirty(true); return true;
            }
            BreakRuinBlock(fox, cart, plan, true);
        }
        else
        {
            if (!TryGetFoxStorage(fox, out _)) return false;
            bool loot = plan.RuinAction == "loot";
            BreakRuinBlock(fox, cart, plan, loot || cart.Ruins.TakeBlocks);
            cart.Ruins.Excavated++;
            if (plan.RuinAction == "salvage") cart.Ruins.Salvaged++;
            if (plan.RuinAction == "explore") RuinInspectionFor(cart, plan.RuinSiteId).Digs++;
            if (loot && HasFoxStorageCargo(fox)) cart.Ruins.LootTrips++;
        }
        cart.MarkDirty(true);
        AwardDutyExperience(fox, 2, exertion: 1.5);
        return HasFoxStorageCargo(fox);
    }

    private void SetRuinsCargo(Entity fox, ItemStack stack)
    {
        ClearFoxStorageReturnSource(fox); ClearFoxStorageFailedTargets(fox);
        fox.WatchedAttributes.SetItemstack(FoxStorageCarryKey, stack); fox.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
    }

    private void BreakRuinBlock(Entity fox, BlockEntityFeralKinshipWorkCart cart, FoxStoragePlan plan, bool collect)
    {
        var at = plan.RuinTarget!;
        // Recheck at the mutation boundary, including the empty-chest follow-up.
        if (!CanContinueRuinPlan(fox, plan) || !CanCompanionModifyBlock(fox, at) || !RuinUseAllowed(fox, at)) return;
        var owner = GetCompanionBlockAccessPlayer(fox);
        if (owner?.Entity == null) return;
        var b = serverApi!.World.BlockAccessor.GetBlock(at);
        if (RuinInventory(at) is InventoryBase inventory && !inventory.Empty) return;
        var center = at.ToVec3d().Add(.5, .5, .5);
        var before = serverApi.World.GetEntitiesAround(center, 4, 4, e => e is EntityItem).Select(e => e.EntityId).ToHashSet();
        if (plan.RuinToolIndex >= 0)
        {
            var slot = cart.Tools[plan.RuinToolIndex];
            slot.Itemstack!.Collectible.OnBlockBrokenWith(serverApi.World, owner.Entity, slot,
                new BlockSelection { Block = b, Position = at, Face = BlockFacing.UP }); slot.MarkDirty();
        }
        else b.OnBlockBroken(serverApi.World, at, owner);
        SyncCartWorkBlock(at);
        foreach (var item in serverApi.World.GetEntitiesAround(center, 4, 4,
            e => e is EntityItem drop && drop.Alive && drop.Itemstack?.StackSize > 0 && !before.Contains(e.EntityId)).OfType<EntityItem>())
        {
            item.Attributes.SetBool(RuinDiscardKey, !collect);
            item.Attributes.SetBool(RuinStructuralDropKey, plan.RuinAction is not "loot");
            if (!collect || HasFoxStorageCargo(fox) || !RuinUseAllowed(fox, item.Pos.AsBlockPos)
                || !TryGetFoxStorage(fox, out _, item.Itemstack)) continue;
            var taken = item.Slot.TakeOutWhole(); if (taken == null) continue;
            UpdateDroppedItemEntity(item); SetRuinsCargo(fox, taken);
        }
    }
}
