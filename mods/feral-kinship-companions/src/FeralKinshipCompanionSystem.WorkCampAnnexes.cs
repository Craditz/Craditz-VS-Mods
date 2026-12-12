
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private WorkCampJob? PlanCampAnnexes(Entity fox, BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record,
        bool underground, ref string issue)
    {
        var camp = cart.Camp;
        int wanted = WorkCartCampState.WantedAnnexes(record.Kind, record.AssignedFoxIds.Count, camp.AnnexesStarted);
        for (int annex = 1; annex <= wanted; annex++)
        {
            var beds = WorkCartCampState.AnnexBeds(underground, annex);
            if (beds.All(bed => camp.Built.Contains(bed.Key))) continue;

            if (annex > camp.AnnexesStarted && !CanStartCampAnnex(fox, cart, underground, annex, out string reason))
            {
                issue = reason;
                break;
            }

            if (underground)
            {
                foreach (var slice in WorkCartCampState.AnnexSpace(true, annex).GroupBy(step => step.Z))
                {
                    var dig = PlanCampSteps(fox, cart, slice, ref issue, out bool finished);
                    if (!finished) return dig;
                }
            }
            else
            {
                var shell = PlanCampSteps(fox, cart, WorkCartCampState.AnnexShell(annex), ref issue, out bool finished);
                if (!finished) return shell;
            }

            var door = WorkCartCampState.AnnexDoor(underground, annex);
            if (!camp.Built.Contains(door.Key)) return PlanCampStep(fox, cart, door, ref issue);
            var furnish = PlanCampSteps(fox, cart, beds, ref issue, out bool furnished);
            if (!furnished) return furnish;
        }
        return null;
    }

    private IEnumerable<WorkCampStep> CampAnnexFinishes(WorkCartCampState camp, bool underground)
    {
        for (int annex = 1; annex <= camp.AnnexesStarted; annex++)
        {
            if (!WorkCartCampState.AnnexBeds(underground, annex).All(bed => camp.Built.Contains(bed.Key))) continue;
            if (!underground)
                foreach (var step in WorkCartCampState.AnnexRoof(annex)) yield return step;
        }
    }

    private bool CanStartCampAnnex(Entity fox, BlockEntityFeralKinshipWorkCart cart, bool underground, int annex, out string issue)
    {
        var blocks = serverApi!.World.BlockAccessor;
        var space = WorkCartCampState.AnnexSpace(underground, annex).ToArray();
        if (!underground)
        {
            int front = WorkCartCampState.AnnexStart(false, annex);
            for (int x = -1; x <= 0; x++)
            for (int y = 0; y <= 1; y++)
            {
                var at = CampTarget(cart, new WorkCampStep(WorkCampAction.Flap, x, y, front - 1));
                Block existing = blocks.GetBlock(at);
                if (blocks.GetChunkAtBlockPos(at) == null || (existing.Id != 0
                    && (!BlockFeralKinshipLargeFlap.Describe(existing, out var part) || !part.Camp)))
                {
                    issue = "Bedroom addition needs a clear opening at the back of camp.";
                    return false;
                }
            }
        }
        foreach (var cell in space)
        {
            var at = CampTarget(cart, cell);
            Block existing = blocks.GetBlock(at);
            var check = underground ? cell : cell with { Kind = WorkCampAction.Planks, Y = 3 };
            // Pretend above-ground cells are ceiling steps while surveying empty volume.
            // Their actual placement still goes through the normal support check.
            if (!CampSiteSafe(fox, cart, check, at, existing, false, out string reason))
            {
                issue = $"Bedroom addition blocked at {at.X}, {at.Y}, {at.Z}. {reason}.";
                return false;
            }
            if (!underground && cell.Y == 0 && !SolidCampAnnexBoundary(at.DownCopy()))
            {
                issue = "Bedroom addition needs level ground behind the camp.";
                return false;
            }
        }
        if (underground && !CampAnnexEnclosed(cart, space))
        {
            issue = "Bedroom addition needs a solid floor, roof and walls in the dugout.";
            return false;
        }
        issue = "";
        return true;
    }

    private bool CampAnnexEnclosed(BlockEntityFeralKinshipWorkCart cart, WorkCampStep[] space)
    {
        var positions = space.Select(cell => CampTarget(cart, cell)).ToHashSet();
        var entrance = WorkCartCampState.AnnexDoor(true, space[0].Annex);
        for (int x = entrance.X; x <= entrance.X + 1; x++)
        for (int y = entrance.Y; y <= entrance.Y + 1; y++)
            positions.Add(CampTarget(cart, entrance with { X = x, Y = y, Z = entrance.Z - 1 }));
        return space.SelectMany(cell => BlockFacing.ALLFACES.Select(face => CampTarget(cart, cell).AddCopy(face)))
            .Where(pos => !positions.Contains(pos)).Distinct().All(SolidCampAnnexBoundary);
    }

    private bool SolidCampAnnexBoundary(BlockPos pos)
    {
        var blocks = serverApi!.World.BlockAccessor;
        return blocks.GetChunkAtBlockPos(pos) != null
            && !blocks.GetBlock(pos, BlockLayersAccess.Fluid).IsLiquid()
            && BlockFacing.ALLFACES.All(face => blocks.GetBlock(pos).SideSolid[face.Index]);
    }

    private void AssignSpareCampBeds(BlockEntityFeralKinshipWorkCart cart, FoxWorkCartRecord record, bool underground)
    {
        var camp = cart.Camp;
        if (camp.BedRoster != null && camp.BedRoster.SequenceEqual(record.AssignedFoxIds)) return;
        camp.BedRoster = record.AssignedFoxIds.ToArray();

        var ownedBeds = packRepository!.GetBedsForOwner(record.OwnerUid);
        var alreadyAssigned = ownedBeds.Select(bed => bed.FoxId).ToHashSet(StringComparer.Ordinal);
        var waiting = new Queue<string>(record.AssignedFoxIds.Where(id => !alreadyAssigned.Contains(id)));
        if (waiting.Count == 0) return;

        var steps = WorkCartCampState.Furnishings(underground).Where(step => step.Kind == WorkCampAction.Bed)
            .Concat(Enumerable.Range(1, camp.AnnexesStarted).SelectMany(annex => WorkCartCampState.AnnexBeds(underground, annex)));
        bool changed = false;
        var blocks = serverApi!.World.BlockAccessor;
        foreach (var step in steps)
        {
            if (waiting.Count == 0) break;
            if (!camp.Built.Contains(step.Key)) continue;
            BlockPos at = CampTarget(cart, step);
            FoxBedRecord? bed = packRepository.GetBed(at);
            if (bed?.OwnerUid != record.OwnerUid || !string.IsNullOrEmpty(bed.FoxId)
                || !string.IsNullOrEmpty(bed.BrambleOwnerUid) || blocks.GetChunkAtBlockPos(at) == null
                || blocks.GetBlock(at).Code?.Domain != "feralkinshipcompanions"
                || !blocks.GetBlock(at).Code.Path.StartsWith("foxbed-", StringComparison.Ordinal)) continue;
            if (packRepository.TryAssignBed(record.OwnerUid, at, waiting.Dequeue(), out _)) changed = true;
        }
        if (changed) packRepository.Save();
    }
}
