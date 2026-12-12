using System;
using System.Collections.Generic;
using System.Text.Json;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

internal enum WorkCampAction { Trunk, Excavate, Stair, Planks, Bed, Dining, Output, Fence, Torch, Flower, Flap, Decor, Roof, StorageTrunk }

internal readonly record struct WorkCampStep(WorkCampAction Kind, int X, int Y, int Z, int Stage = 0, int Annex = 0)
{
    internal string Key => $"{(int)Kind}:{X}:{Y}:{Z}";
}

internal sealed class WorkCartCampState
{
    internal const int StorageTrunkCount = 3;
    internal const int DoorTrimStage = 20;
    internal const int WindowDecorStage = 21;
    internal const int TableDecorStage = 22;
    internal const int ChairDecorStage = 23;
    internal const int PostDecorStage = 24;
    internal const int PlanterDecorStage = 25;
    public bool Strict { get; set; }
    public bool ChoseStrict { get; set; }
    public bool Fence { get; set; }
    public bool Torches { get; set; }
    public float Radius { get; set; }
    public int Facing { get; set; }
    public int ExcavationStage { get; set; }
    public bool HasPlacedTrunk { get; set; }
    public bool Established { get; set; }
    public int AnnexesStarted { get; set; }
    public HashSet<string> Built { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> ManagedLights { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> Edited { get; set; } = new(StringComparer.Ordinal);
    public string Status { get; set; } = "";
    internal long Worker, Lease, NextPlan;
    internal string[]? BedRoster;
    internal int FlowerColumn;
    internal readonly Dictionary<string, long> RetryAfter = new(StringComparer.Ordinal);

    internal string Save() => JsonSerializer.Serialize(this);

    internal static WorkCartCampState Load(string text)
    {
        if (string.IsNullOrEmpty(text)) return new();
        try { return JsonSerializer.Deserialize<WorkCartCampState>(text) ?? new(); }
        catch (JsonException) { return new(); }
    }

    // The local positive Z axis leads out the back of the cart.
    internal BlockPos Position(BlockPos origin, WorkCampStep at) => Facing switch
    {
        1 => origin.AddCopy(at.Z, at.Y, at.X),
        2 => origin.AddCopy(-at.X, at.Y, at.Z),
        3 => origin.AddCopy(-at.Z, at.Y, -at.X),
        _ => origin.AddCopy(at.X, at.Y, -at.Z)
    };

    internal string StairSide => Facing switch { 1 => "west", 2 => "north", 3 => "east", _ => "south" };
    internal string FlapSide => Facing switch { 1 => "east", 2 => "south", 3 => "west", _ => "north" };

    internal static bool BelowGround(string kind) => kind is "logging" or "field";

    internal static bool Supported(string kind) => kind is "quarrying" or "mining" or "logging" or "field" or "digging" or "ruins";

    internal static WorkCampStep Trunk => new(WorkCampAction.Trunk, 4, 0, 1);
    internal static WorkCampStep Output => new(WorkCampAction.Output, -4, 0, 1);
    internal static WorkCampStep Flower => new(WorkCampAction.Flower, -3, 0, 1);
    internal static WorkCampStep[] EntryLights => [new(WorkCampAction.Torch, -2, 0, 1), new(WorkCampAction.Torch, 2, 0, 1)];

    internal static IEnumerable<WorkCampStep> Digout()
    {
        // Each terrace is reachable from the preceding terrace. The two
        // rooms open off a three-block corridor under intact surface soil.
        for (int z = 2; z <= 6; z++)
        {
            int floor = -z + 1;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = floor + 3; y >= floor; y--)
                    yield return new(WorkCampAction.Excavate, x, y, z, z - 2);
                yield return new(WorkCampAction.Stair, x, floor, z, z - 2);
            }
        }
        for (int z = 7; z <= 14; z++)
        for (int x = z <= 8 ? -1 : -4; x <= (z <= 8 ? 1 : 4); x++)
        for (int y = -3; y >= -5; y--)
        {
            // Two side rooms with a wall at the midpoint and three-wide openings.
            if (z == 11 && Math.Abs(x) > 1) continue;
            yield return new(WorkCampAction.Excavate, x, y, z, z - 2);
        }
    }

    internal static IEnumerable<WorkCampStep> Shelter()
    {
        for (int z = 5; z <= 12; z++)
        for (int x = -4; x <= 4; x++)
        for (int y = 0; y <= 3; y++)
        {
            bool doorway = z is 5 or 12 && Math.Abs(x) <= 1 && y < 3;
            if (!doorway && (Math.Abs(x) == 4 || z is 5 or 12 || y == 3))
                yield return new(WorkCampAction.Planks, x, y, z,
                    Math.Abs(x) == 4 && (z is 7 or 10) && y == 1 ? WindowDecorStage : 0);
        }
    }

    internal static IEnumerable<WorkCampStep> Furnishings(bool underground)
    {
        int y = underground ? -5 : 0;
        yield return new(WorkCampAction.Bed, -3, y, underground ? 10 : 8);
        yield return new(WorkCampAction.Bed, 3, y, underground ? 10 : 8);
        yield return new(WorkCampAction.Dining, 3, y, underground ? 13 : 10);
        yield return Output;
    }

    internal static IEnumerable<WorkCampStep> Doors(bool underground)
    {
        if (underground) yield return new(WorkCampAction.Flap, -1, -5, 8);
        else
        {
            yield return new(WorkCampAction.Flap, -1, 0, 5);
            yield return new(WorkCampAction.Flap, -1, 0, 12);
        }
    }

    internal static IEnumerable<WorkCampStep> DoorTrim(WorkCampStep door)
    {
        for (int y = 0; y < 3; y++)
            yield return new(WorkCampAction.Planks, door.X + 2, door.Y + y, door.Z, DoorTrimStage);
        yield return new(WorkCampAction.Planks, door.X, door.Y + 2, door.Z, DoorTrimStage);
        yield return new(WorkCampAction.Planks, door.X + 1, door.Y + 2, door.Z, DoorTrimStage);
    }


    internal static IEnumerable<WorkCampStep> Decorations(bool underground)
    {
        int y = underground ? -5 : 0;
        yield return new(WorkCampAction.Decor, -3, y, underground ? 12 : 9, TableDecorStage);
        yield return new(WorkCampAction.Decor, -2, y, underground ? 13 : 8, ChairDecorStage);
        if (underground) yield break;

        foreach (int x in new[] { -4, 4 })
        for (int height = 0; height < 3; height++)
            yield return new(WorkCampAction.Decor, x, height, 4, PostDecorStage);
        foreach (int x in new[] { -3, 3 })
            yield return new(WorkCampAction.Decor, x, 0, 4, PlanterDecorStage);
    }

    internal static IEnumerable<WorkCampStep> RoofCourses()
    {
        for (int z = 4; z <= 13; z++) yield return new(WorkCampAction.Roof, -5, 0, z);
    }

    internal static int BedLimit(string kind) => kind is "mining" or "quarrying" ? 6 : 4;

    internal static int WantedAnnexes(string kind, int assigned, int started)
        => Math.Clamp(Math.Max(started, (assigned - 1) / 2), 0, (BedLimit(kind) - 2) / 2);

    internal static int AnnexStart(bool underground, int annex) => (underground ? 15 : 13) + 5 * (annex - 1);

    internal static IEnumerable<WorkCampStep> AnnexSpace(bool underground, int annex)
    {
        int start = AnnexStart(underground, annex);
        for (int z = start; z < start + 5; z++)
        {
            bool doorway = underground && z == start;
            for (int x = doorway ? -1 : -3; x <= (doorway ? 0 : 3); x++)
            for (int y = underground ? doorway ? -4 : -3 : 3; y >= (underground ? -5 : 0); y--)
                yield return new(WorkCampAction.Excavate, x, y, z, Annex: annex);
        }
    }

    internal static IEnumerable<WorkCampStep> AnnexShell(int annex)
    {
        int rear = AnnexStart(false, annex) + 4;
        foreach (var cell in AnnexSpace(false, annex))
        {
            bool backDoor = cell.Z == rear && cell.X is -1 or 0;
            if (backDoor && cell.Y < 2) continue;
            if (cell.Y != 3 && Math.Abs(cell.X) != 3 && cell.Z != rear) continue;
            int stage = backDoor && cell.Y == 2 ? DoorTrimStage
                : Math.Abs(cell.X) == 3 && cell.Z == rear - 2 && cell.Y == 1 ? WindowDecorStage
                : 0;
            yield return cell with { Kind = WorkCampAction.Planks, Stage = stage };
        }
    }

    internal static WorkCampStep AnnexDoor(bool underground, int annex)
        => new(WorkCampAction.Flap, -1, underground ? -5 : 0,
            AnnexStart(underground, annex) + (underground ? 0 : 4), Annex: annex);

    internal static IEnumerable<WorkCampStep> AnnexBeds(bool underground, int annex)
    {
        int z = AnnexStart(underground, annex) + 2;
        int y = underground ? -5 : 0;
        yield return new(WorkCampAction.Bed, -2, y, z, Annex: annex);
        yield return new(WorkCampAction.Bed, 2, y, z, Annex: annex);
    }

    internal static WorkCampStep AnnexLight(bool underground, int annex)
        => new(WorkCampAction.Torch, 2, underground ? -5 : 0, AnnexStart(underground, annex) + 3, Annex: annex);

    internal static IEnumerable<WorkCampStep> AnnexRoof(int annex)
    {
        int start = AnnexStart(false, annex);
        for (int z = start + 1; z <= start + 5; z++)
            yield return new(WorkCampAction.Roof, -4, 0, z, Annex: annex);
    }

    internal static IEnumerable<WorkCampStep> StorageTrunks(string kind, int facing)
    {
        // The Quarry always digs toward world +Z, independent of cart orientation.
        int side = kind == "quarrying" && facing == 3 ? 6 : -7;
        int spacing = kind == "quarrying" && facing == 2 ? -2 : 2;
        for (int i = 0; i < StorageTrunkCount; i++)
            yield return new(WorkCampAction.StorageTrunk, side, 0, 1 + spacing * i);
    }
}
