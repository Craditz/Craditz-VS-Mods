#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace FeralKinshipCompanions;

internal sealed class WorkCartFieldState
{
    public const int Forage = 1;
    public const int Farm = 2;
    public const int DefaultForage = 15;
    public int Mode { get; set; } = Forage;
    public int Gather { get; set; } = DefaultForage;
    public float Radius { get; set; }
    public int GroundY { get; set; }
    public bool Gate { get; set; }
    public int CutSurveyed { get; set; }
    public int Graded { get; set; }
    public int Built { get; set; }
    public float Water { get; set; }
    public Dictionary<string, int> Fill { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> BedSeeds { get; set; } = new(StringComparer.Ordinal);
    public string Status { get; set; } = "";

    internal FieldLayout? Layout => Radius > 0 ? layout ??= new FieldLayout(Radius) : null;
    internal float PreviewRadius;
    internal int PreviewY;
    internal bool PreviewGate;
    internal long PreviewUntil;
    internal long Worker;
    internal long WorkerLease;
    internal long NextMaintenance;
    internal int MaintenanceIndex;
    internal int CareTurn;
    private FieldLayout? layout;

    internal string Save() => JsonSerializer.Serialize(this);

    internal static WorkCartFieldState Load(string value)
    {
        if (string.IsNullOrEmpty(value)) return new();
        try { return JsonSerializer.Deserialize<WorkCartFieldState>(value) ?? new(); }
        catch (JsonException) { return new(); }
    }
}

internal sealed class FieldLayout
{
    internal const int Perimeter = 3;
    internal const int BedSpacing = 6;
    internal readonly (int X, int Z)[] Columns;
    internal readonly (int X, int Z)[] Fence;
    internal readonly (int X, int Z)[] Beds;
    internal readonly (int X, int Z) Entrance;
    private readonly HashSet<(int, int)> bedSet;

    internal FieldLayout(float radius)
    {
        Columns = Circle(radius);
        var interior = Circle(Math.Max(1, radius - Perimeter)).ToHashSet();
        Fence = interior.Where(p => Enumerable.Range(-1, 3).Any(dx =>
            Enumerable.Range(-1, 3).Any(dz => !interior.Contains((p.X + dx, p.Z + dz)))))
            .OrderBy(p => p.X).ThenBy(p => p.Z).ToArray();
        Entrance = Fence.Where(p => p.X == 0 && p.Z > 0).MinBy(p => p.Z);
        Beds = interior.Except(Fence).Where(p => p.X % BedSpacing != 0 && p.Z % BedSpacing != 0
                && Math.Abs(p.X) > 1 && Math.Abs(p.Z) > 1)
            .OrderBy(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) / BedSpacing)
            .ThenBy(p => BedKey(p.X, p.Z), StringComparer.Ordinal).ThenBy(p => p.X).ThenBy(p => p.Z).ToArray();
        bedSet = Beds.ToHashSet();
    }

    internal bool IsBed(int dx, int dz) => bedSet.Contains((dx, dz));
    internal static string BedKey(int dx, int dz) =>
        $"{(dx < 0 ? -1 : 1) * (1 + (Math.Abs(dx) - 1) / BedSpacing)},{(dz < 0 ? -1 : 1) * (1 + (Math.Abs(dz) - 1) / BedSpacing)}";

    internal static (int X, int Z)[] Circle(float radius)
    {
        int edge = (int)radius;
        var result = new List<(int X, int Z)>();
        for (int x = -edge; x <= edge; x++)
        for (int z = -edge; z <= edge; z++)
            if (x * x + z * z <= radius * radius) result.Add((x, z));
        return result.OrderBy(p => p.X * p.X + p.Z * p.Z).ThenBy(p => p.X).ThenBy(p => p.Z).ToArray();
    }
}
