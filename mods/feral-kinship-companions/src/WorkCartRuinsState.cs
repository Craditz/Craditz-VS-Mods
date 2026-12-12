#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using Vintagestory.API.Datastructures;

namespace FeralKinshipCompanions;

internal sealed class WorkCartRuinsState
{
    public bool Enabled { get; set; } = true;
    public bool TakeBlocks { get; set; }
    public int LootTrips { get; set; }
    public int Excavated { get; set; }
    public int Salvaged { get; set; }
    public Dictionary<string, RuinInspection> Inspections { get; set; } = new(StringComparer.Ordinal);
    public string Status { get; set; } = "Surveying recorded ruin sites.";
    internal string Save() => JsonSerializer.Serialize(this);
    internal static WorkCartRuinsState Load(string text)
    {
        try
        {
            var state = JsonSerializer.Deserialize<WorkCartRuinsState>(text) ?? new();
            state.Inspections ??= new(StringComparer.Ordinal);
            return state;
        }
        catch (JsonException) { return new(); }
    }
}

internal sealed class RuinInspection
{
    public int Visits { get; set; }
    public int Digs { get; set; }
}
