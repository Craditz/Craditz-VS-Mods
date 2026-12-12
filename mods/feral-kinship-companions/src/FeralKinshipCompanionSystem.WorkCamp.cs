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

internal sealed record WorkCampPayment(BlockPos Position, int Slot, int Count, int Id, EnumItemClass Class, bool CartSlot);
internal sealed record WorkCampJob(BlockEntityFeralKinshipWorkCart Cart, WorkCampStep Step, BlockPos Target,
    Vec3d Approach, int ExpectedBlock, Block? Building, WorkCampPayment[] Payments,
    Vec3d[] SupplyStops, BlockPos? FlowerSource = null);

public sealed partial class FeralKinshipCompanionSystem
{
    internal void SendWorkCampAction(FoxWorkCartAssignmentStatePacket state, int action) =>
        clientChannel?.SendPacket(new FoxWorkCartAssignmentRequestPacket {
            X = state.X, Y = state.Y, Z = state.Z, Dimension = state.Dimension, CampAction = action
        });

    private void RememberCampSite(BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record)
    {
        if (cart.Camp.Radius > 0 || !WorkCartCampState.Supported(record.Kind)) return;
        cart.Camp.Radius = GetActiveWorkCartRadius(record);
        string path = serverApi!.World.BlockAccessor.GetBlock(cart.Pos).Code.Path;
        // Quarry excavation follows world south. Its shelter belongs on the other side.
        cart.Camp.Facing = record.Kind is "quarrying" or "field" ? 0 : path.Split('-').Last() switch {
            "east" => 1, "south" => 2, "west" => 3, _ => 0
        };
        cart.MarkDirty(true);
    }

    private void ApplyWorkCampAction(BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record, int action)
    {
        if (!WorkCartCampState.Supported(record.Kind) || action is < 1 or > 4
            || (action is 2 or 3 && record.Kind != "quarrying")) return;
        RememberCampSite(cart, record);
        var camp = cart.Camp;
        switch (action)
        {
            case 1:
                camp.Strict = !camp.Strict;
                if (camp.Strict && !camp.ChoseStrict)
                {
                    camp.ChoseStrict = true;
                    if (record.Kind == "quarrying") { camp.Fence = true; camp.Torches = true; }
                }
                break;
            case 2: camp.Fence = !camp.Fence; break;
            case 3: camp.Torches = !camp.Torches; break;
        }
        camp.NextPlan = 0;
        camp.Status = camp.Strict ? "Checking camp layout." : "Modular work camp.";
        cart.MarkDirty(true);
    }

    internal static bool IsCampTrunk(ItemStack? stack) => stack?.Block is BlockGenericTypedContainerTrunk
        && stack.Collectible.Code.Domain == "game" && stack.Attributes.GetString("type", "normal-generic") == "normal-generic";

    private static bool CampWallMaterial(ItemStack stack) => stack.Block is { Code: { Domain: "game" } code } block
        && BlockFacing.ALLFACES.All(face => block.SideSolid[face.Index])
        && (code.Path.StartsWith("planks-", StringComparison.Ordinal)
            || code.Path.StartsWith("cobblestone-", StringComparison.Ordinal));

    private static bool CampNatural(Block block) => AiTaskFeralKinshipMowGrass.IsMowableGrass(block)
        || block.Code?.Domain == "game" && block.BlockMaterial switch
    {
        EnumBlockMaterial.Soil or EnumBlockMaterial.Sand or EnumBlockMaterial.Gravel => true,
        EnumBlockMaterial.Stone => block.Code.Path.StartsWith("rock-", StringComparison.Ordinal),
        _ => false,
    };

    private bool CampWorker(Entity fox, out BlockEntityFeralKinshipWorkCart? cart, out FoxWorkCartRecord? record)
    {
        cart = null;
        if (serverApi == null || !TryGetAssignedWorkCart(fox, false, out record, out var pos)
            || pos == null || record == null || !WorkCartCampState.Supported(record.Kind)
            || EnsureWorkCartTools(pos) is not { } resolved
            || !(resolved.Camp.Strict || record.Kind == "quarrying" && (resolved.Camp.Fence || resolved.Camp.Torches))
            || !CanUseOtherWorkCrew(fox, resolved) || HasFoxStorageCargo(fox)
            || fox.WatchedAttributes.GetItemstack(QuarryCarryKey) is { StackSize: > 0 }
            || IsCompanionBedtime(fox)) { record = null; return false; }
        if (record.Kind is "quarrying" or "mining")
        {
            if (record.Kind == "quarrying" ? resolved.Quarry.Enabled : resolved.Mining.Enabled)
                ReviewQuarrySweep(fox, resolved, serverApi.World.ElapsedMilliseconds);
        }
        else if (TryGetOtherWorkCrew(fox, out _, out _))
            ReviewOtherWorkCrew(fox, resolved, record);
        if (resolved.QuarrySweep.Phase is QuarrySweepPhase.Sweeping or QuarrySweepPhase.Closing) return false;
        cart = resolved;
        return true;
    }

    internal bool TryPlanWorkCampJob(Entity fox, out WorkCampJob? job)
    {
        job = null;
        if (!CampWorker(fox, out var cart, out var record) || cart == null || record == null) return false;
        var camp = cart.Camp;
        long now = serverApi!.World.ElapsedMilliseconds;
        if (camp.NextPlan > now || camp.Worker != 0 && camp.Lease > now) return false;
        var tasks = fox.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.ActiveTasksBySlot;
        if (tasks?.Any(task => task is AiTaskFeralKinshipQuarry or AiTaskFeralKinshipLogging
            or AiTaskFeralKinshipFetchDroppedItem or AiTaskFeralKinshipFieldWork) == true) return false;
        camp.Worker = 0;
        camp.NextPlan = now + 1250;
        RememberCampSite(cart, record);
        if (camp.Radius <= 0 || !AllowsWellbeingDuty(fox, demanding: true)) return false;

        string issue = "";
        var blocks = serverApi.World.BlockAccessor;
        bool hasOutputTrunk = false;
        if (camp.Strict)
        {
            BlockPos trunk = camp.Position(cart.Pos, WorkCartCampState.Trunk);
            if (!camp.HasPlacedTrunk || blocks.GetBlockEntity(trunk) is not IBlockEntityContainer)
            {
                job = PlanCampStep(fox, cart, WorkCartCampState.Trunk, ref issue);
                SetCampStatus(cart, issue.Length > 0 ? issue : "Placing the supply trunk.");
                return job != null;
            }

            hasOutputTrunk = HasCampOutputTrunk(cart, record);
            if (!camp.Built.Contains(WorkCartCampState.Output.Key))
            {
                string chestIssue = "";
                job = PlanCampStep(fox, cart, WorkCartCampState.Output, ref chestIssue);
                if (job != null) return true;
                if (!hasOutputTrunk && !camp.Established) issue = chestIssue;
            }
            if (CampInventory(fox, cart, trunk, false)?.Any(slot => slot.CanTake() && IsCampTrunk(slot.Itemstack)) == true)
            {
                string storageIssue = "";
                job = PlanCampSteps(fox, cart, WorkCartCampState.StorageTrunks(record.Kind, camp.Facing), ref storageIssue, out _);
                if (job != null) return true;
                if (storageIssue.Length != 0) issue = storageIssue;
            }
        }

        // Replace only an original managed torch that has gone out in place.
        var lights = CampLights(cart, record.Kind).ToArray();
        foreach (var light in lights)
        {
            var target = CampTarget(cart, light);
            Block current = blocks.GetBlock(target);
            if (!camp.ManagedLights.Contains(light.Key) || IsManagedCampTorch(current, "lit")) continue;
            if (!IsManagedCampTorch(current, "burnedout") && !IsManagedCampTorch(current, "extinct"))
            {
                camp.ManagedLights.Remove(light.Key);
                cart.MarkDirty(true);
                continue;
            }
            job = PlanCampStep(fox, cart, light, ref issue);
            if (job != null) return true;
        }

        bool coreDone = true;
        if (camp.Strict && !camp.Established)
        {
            bool underground = WorkCartCampState.BelowGround(record.Kind);
            IEnumerable<WorkCampStep> structure = underground ? WorkCartCampState.Digout() : WorkCartCampState.Shelter();
            if (underground)
            {
                var steps = structure.ToArray();
                while (camp.ExcavationStage <= 12)
                {
                    var slice = steps.Where(step => step.Stage == camp.ExcavationStage);
                    job = PlanCampSteps(fox, cart, slice, ref issue, out bool finished);
                    if (job != null) return true;
                    if (!finished) { coreDone = false; break; }
                    camp.ExcavationStage++;
                    cart.MarkDirty();
                }
            }
            else
            {
                job = PlanCampSteps(fox, cart, structure, ref issue, out coreDone);
                if (job != null) return true;
            }
            if (coreDone)
            {
                var furnishings = WorkCartCampState.Furnishings(underground)
                    .Where(step => !hasOutputTrunk || step.Kind != WorkCampAction.Output);
                job = PlanCampSteps(fox, cart, furnishings, ref issue, out coreDone);
                if (job != null) return true;
            }
            if (coreDone)
            {
                camp.Established = true;
                cart.MarkDirty(true);
            }
        }

        if (camp.Fence && record.Kind == "quarrying" && cart.Quarry.Started)
        {
            job = PlanCampSteps(fox, cart, CampQuarryFence(cart), ref issue, out _);
            if (job != null) return true;
        }
        job = PlanCampSteps(fox, cart, lights, ref issue, out _);
        if (job != null) return true;

        if (camp.Strict && camp.Established)
        {
            bool underground = WorkCartCampState.BelowGround(record.Kind);
            job = PlanCampDoors(fox, cart, underground, ref issue);
            if (job != null) return true;
            AssignSpareCampBeds(cart, record, underground);
            string annexIssue = "";
            job = PlanCampAnnexes(fox, cart, record, underground, ref annexIssue);
            if (job != null) return true;
            if (annexIssue.Length != 0) issue = annexIssue;

            string decorationIssue = "";
            if (!underground)
            {
                job = PlanCampSteps(fox, cart, WorkCartCampState.RoofCourses(), ref decorationIssue, out _);
                if (job != null) return true;
            }
            job = PlanCampSteps(fox, cart, CampAnnexFinishes(camp, underground), ref decorationIssue, out _);
            if (job != null) return true;
            job = PlanCampSteps(fox, cart, WorkCartCampState.Decorations(underground), ref decorationIssue, out _);
            if (job != null) return true;
        }

        if (camp.Strict && camp.Established && !camp.Built.Contains(WorkCartCampState.Flower.Key))
        {
            // Optional decor stays out of material requests and never holds up normal work.
            job = PlanCampFlower(fox, cart);
            if (job != null) return true;
        }
        SetCampStatus(cart, issue.Length > 0 ? issue : camp.Strict
            ? camp.Established ? "Camp built." : "Preparing the camp."
            : "Quarry safety improvements up to date.");
        return false;
    }

    private WorkCampJob? PlanCampSteps(Entity fox, BlockEntityFeralKinshipWorkCart cart,
        IEnumerable<WorkCampStep> steps, ref string issue, out bool finished)
    {
        finished = true;
        foreach (var step in steps)
        {
            if (cart.Camp.Built.Contains(step.Key)) continue;
            var target = CampTarget(cart, step);
            if (step.Kind == WorkCampAction.Excavate && serverApi!.World.BlockAccessor.GetChunkAtBlockPos(target) != null
                && serverApi.World.BlockAccessor.GetBlockId(target) == 0
                && !serverApi.World.BlockAccessor.GetBlock(target, BlockLayersAccess.Fluid).IsLiquid()
                && CanCompanionModifyBlock(fox, target))
            {
                cart.Camp.Built.Add(step.Key);
                cart.MarkDirty();
                continue;
            }
            finished = false;
            var work = PlanCampStep(fox, cart, step, ref issue);
            if (work != null) return work;
        }
        return null;
    }

    private static IEnumerable<WorkCampStep> CampQuarryFence(BlockEntityFeralKinshipWorkCart cart)
    {
        var quarry = cart.Quarry;
        int minX = quarry.MinX - cart.Pos.X - 1, maxX = quarry.MaxX - cart.Pos.X + 1;
        int minZ = quarry.MinZ - cart.Pos.Z - 1, maxZ = quarry.MaxZ - cart.Pos.Z + 1;
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            if (x != minX && x != maxX && z != minZ && z != maxZ) continue;
            if (z == minZ && Math.Abs(x + cart.Pos.X - quarry.OriginX) <= 1) continue;
            yield return new(WorkCampAction.Fence, x, quarry.SurfaceY + 1 - cart.Pos.Y, z, -1);
        }
    }

    private static IEnumerable<WorkCampStep> CampLights(BlockEntityFeralKinshipWorkCart cart, string kind)
    {
        if (kind == "quarrying" && cart.Camp.Torches && cart.Quarry.Started)
        {
            var q = cart.Quarry;
            int left = q.MinX - cart.Pos.X - (cart.Camp.Fence ? 2 : 1);
            int right = q.MaxX - cart.Pos.X + (cart.Camp.Fence ? 2 : 1);
            int front = q.MinZ - cart.Pos.Z - 1, back = q.MaxZ - cart.Pos.Z + 1;
            int y = q.SurfaceY + 1 - cart.Pos.Y;
            foreach (int x in new[] { left, right })
            foreach (int z in new[] { front, back })
                yield return new(WorkCampAction.Torch, x, y, z, -1);
            yield return new(WorkCampAction.Torch, -2, y, front - 1, -1);
            yield return new(WorkCampAction.Torch, 2, y, front - 1, -1);
        }
        else if (cart.Camp.Strict && kind != "quarrying")
        {
            foreach (var at in WorkCartCampState.EntryLights) yield return at;
        }
        if (cart.Camp.Strict)
            yield return WorkCartCampState.BelowGround(kind)
                ? new(WorkCampAction.Torch, -3, -5, 13)
                : new(WorkCampAction.Torch, 3, 0, 11);
        if (!cart.Camp.Strict) yield break;
        bool underground = WorkCartCampState.BelowGround(kind);
        for (int annex = 1; annex <= cart.Camp.AnnexesStarted; annex++)
            if (WorkCartCampState.AnnexBeds(underground, annex).All(bed => cart.Camp.Built.Contains(bed.Key)))
                yield return WorkCartCampState.AnnexLight(underground, annex);
    }

    private static bool IsManagedCampTorch(Block block, string state) => block.Code?.Domain == "game"
        && block.Code.Path == "torch-basic-" + state + "-up";

    private WorkCampJob? PlanCampStep(Entity fox, BlockEntityFeralKinshipWorkCart cart, WorkCampStep step, ref string issue)
    {
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var camp = cart.Camp;
        if (camp.RetryAfter.GetValueOrDefault(step.Key) > world.ElapsedMilliseconds) return null;
        var target = CampTarget(cart, step);
        var current = blocks.GetBlock(target);
        bool relight = step.Kind == WorkCampAction.Torch && camp.ManagedLights.Contains(step.Key)
            && (IsManagedCampTorch(current, "extinct") || IsManagedCampTorch(current, "burnedout"));
        if (step.Kind == WorkCampAction.Roof)
        {
            if (!TryCampApproach(fox, target, out var roofApproach)
                || CampRoofCourse(cart, step).Any(piece => !CanBuildCampRoof(fox, cart, piece.At, piece.Prop))) return null;
            return new(cart, step, target, roofApproach!, current.Id, null, [], []);
        }
        if (!CampSiteSafe(fox, cart, step, target, current, relight, out string reason))
        { if (issue.Length == 0) issue = $"{reason} at {target.X}, {target.Y}, {target.Z}."; return null; }
        BlockPos? second = step.Kind switch
        {
            WorkCampAction.Trunk or WorkCampAction.StorageTrunk => CampTrunkOtherHalf(cart, step, target),
            WorkCampAction.Flap => camp.Position(cart.Pos, step with { X = step.X + 1 }),
            _ => null
        };
        if (!TryCampApproach(fox, target, out var approach, second))
        { if (issue.Length == 0) issue = $"No clear access to camp work at {target.X}, {target.Y}, {target.Z}."; return null; }

        List<WorkCampPayment> payments = new();
        List<Vec3d> stops = new();
        Block? building = null;
        string missing = "";
        if (step.Kind == WorkCampAction.Trunk)
        {
            ItemSlot slot = cart.Tools[WorkCartAxeInventory.CampTrunkSlot];
            if (slot.Itemstack is { } stack && IsCampTrunk(stack))
            {
                building = world.GetBlock(new AssetLocation("game:trunk-north"));
                payments.Add(new(cart.Pos.Copy(), WorkCartAxeInventory.CampTrunkSlot, 1, stack.Id, stack.Class, true));
                if (TryGetFoxStorageApproachTarget(fox, cart.Pos, out var stop) && stop != null) stops.Add(stop);
            }
            else missing = "Put a trunk in the cart's trunk slot.";
        }
        else if (step.Kind == WorkCampAction.Excavate && current.BlockMaterial == EnumBlockMaterial.Stone)
        {
            int tier = current.GetRequiredMiningTier(world, target);
            if (FindCampPick(fox, cart, tier) == null) missing = "Put a usable pickaxe in the supply trunk for rock.";
            else if (TryGetFoxStorageApproachTarget(fox, camp.Position(cart.Pos, WorkCartCampState.Trunk), out var stop)
                && stop != null) stops.Add(stop);
        }
        else if (step.Kind == WorkCampAction.Torch)
        {
            building = world.GetBlock(new AssetLocation("game:torch-basic-lit-up"));
            if (!relight && (!FindCampMaterials(fox, cart, stack => stack.Collectible.Code.ToString() == "game:stick", 1, payments, stops, out _)
                || !FindCampMaterials(fox, cart, stack => stack.Collectible.Code.ToString() == "game:drygrass", 2, payments, stops, out _)))
                missing = "Need 1 stick and 2 dry grass per torch.";
        }
        else if (step.Kind == WorkCampAction.Fence)
        {
            if (!FindCampFence(fox, cart, payments, stops, out building))
                missing = "Need 6 matching stones per fence section. Stairs and supports come first.";
        }
        else if (step.Kind == WorkCampAction.Flap)
            building = world.GetBlock(new AssetLocation($"feralkinshipcompanions:campfoxflap-2-0-0-{camp.FlapSide}"));
        else if (step.Kind == WorkCampAction.Decor)
            building = world.GetBlock(new AssetLocation("feralkinshipcompanions", CampPropCodes[step.Stage - WorkCartCampState.TableDecorStage]));
        else if (step.Kind == WorkCampAction.Planks && step.Stage == WorkCartCampState.WindowDecorStage)
            building = world.GetBlock(new AssetLocation("feralkinshipcompanions:glass-plain"));
        else if (step.Kind != WorkCampAction.Excavate)
        {
            System.Func<ItemStack, bool> match = step.Kind switch
            {
                WorkCampAction.Planks => CampWallMaterial,
                WorkCampAction.Stair => stack => stack.Block is BlockStairs && stack.Collectible.Code.Path.StartsWith("plankstairs-", StringComparison.Ordinal),
                WorkCampAction.Bed => stack => stack.Block?.Code is { Domain: "feralkinshipcompanions" } bed && bed.Path.StartsWith("foxbed-", StringComparison.Ordinal),
                WorkCampAction.Dining => stack => stack.Block?.Code.ToString() == "feralkinshipcompanions:packamenity-dining",
                WorkCampAction.StorageTrunk => IsCampTrunk,
                WorkCampAction.Output => stack => stack.Block?.Code is { Domain: "game" } chest && chest.Path.StartsWith("chest-", StringComparison.Ordinal),
                _ => _ => false,
            };
            if (!FindCampMaterials(fox, cart, match, 1, payments, stops, out var supply))
                missing = step.Kind switch {
                    WorkCampAction.Planks => "Put plank or full cobblestone blocks in the supply trunk for the walls.",
                    WorkCampAction.Stair => "Put wooden stair blocks in the supply trunk for the entrance.",
                    WorkCampAction.Bed => "Put companion beds in the supply trunk.",
                    WorkCampAction.Dining => "Put a dining board in the supply trunk.",
                    WorkCampAction.StorageTrunk => "Put another trunk in the supply trunk for General storage.",
                    _ => "Put a chest or an extra trunk in the supply trunk for work output."
                };
            else if (supply?.Block is { } block)
                building = step.Kind == WorkCampAction.Stair
                    ? world.GetBlock(new AssetLocation($"game:plankstairs-{block.Variant["wood"]}-up-{camp.StairSide}-free"))
                    : step.Kind == WorkCampAction.StorageTrunk
                        ? world.GetBlock(new AssetLocation("game", $"trunk-{camp.FlapSide}"))
                        : block;
        }
        if (missing.Length > 0 || step.Kind != WorkCampAction.Excavate && building?.Id is not > 0)
        {
            if (issue.Length == 0) issue = missing.Length > 0 ? missing : "A camp building block is unavailable.";
            return null;
        }
        return new(cart, step, target, approach!, current.Id, building, payments.ToArray(), stops.Distinct().ToArray());
    }

    private static BlockPos? CampTrunkOtherHalf(BlockEntityFeralKinshipWorkCart cart, WorkCampStep step, BlockPos root) =>
        step.Kind switch
        {
            WorkCampAction.Trunk => root.AddCopy(1, 0, 0),
            WorkCampAction.StorageTrunk => CampTarget(cart, step with { X = step.X + 1 }),
            _ => null
        };

    private static bool CampTrunkInstalled(IBlockAccessor blocks, BlockPos root, BlockPos otherHalf)
        => blocks.GetBlock(root) is BlockGenericTypedContainerTrunk trunk
            && FoxStorageRouting.IsSupportedStorageTarget(trunk, blocks.GetBlockEntity(root))
            && blocks.GetBlock(otherHalf) is IMultiblockOffset part
            && part.GetControlBlockPos(otherHalf).Equals(root);

    private bool HasCampOutputTrunk(BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record)
    {
        var blocks = serverApi!.World.BlockAccessor;
        foreach (var step in WorkCartCampState.StorageTrunks(record.Kind, cart.Camp.Facing))
        {
            if (!cart.Camp.Built.Contains(step.Key)) continue;
            var at = CampTarget(cart, step);
            var storage = packRepository!.GetAmenity(at);
            if (storage?.OwnerUid == record.OwnerUid && IsStorageRoutingEnabled(storage)
                && CampTrunkInstalled(blocks, at, CampTrunkOtherHalf(cart, step, at)!)) return true;
        }
        return false;
    }
}
