#nullable enable

using System;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FoxPackRecordV2
{
    [ProtoMember(209)] public bool ScavengingEnabled;
    [ProtoMember(210)] public double ScavengingRemainingSeconds;
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string ScavengingCarryKey = "feralKinshipScavengedCargo";
    private CompanionScavengingRewards? scavengingRewards;

    private static bool IsScavengingEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.Scavenging)) == true;

    internal static bool HasScavengingCargo(Entity entity) =>
        HasFoxStorageCargo(entity) && entity.WatchedAttributes.GetBool(ScavengingCarryKey);

    internal static double ScavengingAttemptChance(float wellbeing) =>
        float.IsFinite(wellbeing) && wellbeing >= 90 ? .10 + (Math.Min(wellbeing, 100) - 90) * .01 : 0;

    private bool TryGetScavengingCompanion(Entity entity, out FoxPackRecordV2? record)
    {
        record = null;
        if (serverApi == null || entity is not EntityAgent agent || packRepository?.Loaded != true
            || !IsScavengingEnabled(entity) || !entity.Alive || !IsTamedFox(entity)
            || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity) || IsCompanionJuvenile(entity)
            || IsFoxAssignedToWorkCart(entity) || HasFoxStorageJob(entity)
            || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || GetMood(entity) is "resting" or "sleepy"
            || ShouldPauseAmbientCompanionAi(agent) || !AllowsWellbeingDuty(entity, demanding: true)
            || ScavengingOwner(entity) is not IServerPlayer owner || !owner.Entity.Alive) return false;

        string id = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        if (!packRepository.TryGetRecord(id, out record) || record == null
            || record.Wellbeing is not { HasObservation: true, Version: CompanionWellbeingRules.Version } wellbeing
            || ScavengingAttemptChance(wellbeing.Value) == 0) return false;

        BlockPos? marker = GetActiveCairnPosition(owner.PlayerUID);
        return marker != null && marker.dimension == entity.Pos.Dimension
            && serverApi.World.BlockAccessor.GetBlock(marker).Code is { } code && IsPackMarkerCode(code)
            && CompanionCampBounds.Contains(entity.Pos.AsBlockPos.X, entity.Pos.AsBlockPos.Z, entity.Pos.Dimension,
                marker.X, marker.Z, marker.dimension, GetCompanionCampRadius(entity, marker));
    }

    private IServerPlayer? ScavengingOwner(Entity entity)
    {
        string uid = GetCompanionOwnerUid(entity);
        var owner = serverApi!.World.PlayerByUid(uid) as IServerPlayer;
        if (IsOnlineServerPlayer(owner)) return owner;
        if (packRepository?.SharedPack(uid) is not { } pack) return null;
        return pack.Members.Select(member => serverApi.World.PlayerByUid(member) as IServerPlayer)
            .FirstOrDefault(IsOnlineServerPlayer);
    }

    internal void TickCompanionScavenging(Entity entity, float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0
            || !TryGetScavengingCompanion(entity, out var record)) return;
        Random random = serverApi!.World.Rand;
        if (!double.IsFinite(record!.ScavengingRemainingSeconds) || record.ScavengingRemainingSeconds <= 0)
        {
            record.ScavengingRemainingSeconds = NextScavengingInterval(random);
            return;
        }
        // Count loaded, eligible ticks. Server stalls and offline time cannot create a backlog.
        record.ScavengingRemainingSeconds -= Math.Min(elapsedSeconds, 2);
        if (record.ScavengingRemainingSeconds > 0) return;
        record.ScavengingRemainingSeconds = NextScavengingInterval(random);
        if (random.NextDouble() >= ScavengingAttemptChance(record.Wellbeing!.Value)) return;

        scavengingRewards ??= new CompanionScavengingRewards(serverApi);
        var tables = scavengingRewards.AvailableTables(entity);
        int total = tables.Sum(t => t.Weight);
        if (total == 0) return;
        int roll = random.Next(total);
        ScavengingTable table = tables[0];
        foreach (ScavengingTable candidate in tables)
        {
            roll -= candidate.Weight;
            if (roll >= 0) continue;
            table = candidate;
            break;
        }

        ItemStack? stack = scavengingRewards.Roll(entity, table.Id, random, ResolveVanillaRandomizer);
        if (stack is not { StackSize: > 0, Collectible.IsMissing: false }) return;
        ClearFoxStorageReturnSource(entity);
        ClearFoxStorageFailedTargets(entity);
        entity.WatchedAttributes.SetItemstack(FoxStorageCarryKey, stack);
        entity.WatchedAttributes.SetBool(FoxStorageCommandedCarryKey, false);
        entity.WatchedAttributes.SetBool(ScavengingCarryKey, true);
        entity.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
        serverApi.World.PlaySoundAt(new AssetLocation("game:sounds/player/collect"), entity.Pos.X, entity.Pos.Y, entity.Pos.Z, range: 10);
    }

    private static double NextScavengingInterval(Random random) => 450 * (.9 + random.NextDouble() * .2);
}
