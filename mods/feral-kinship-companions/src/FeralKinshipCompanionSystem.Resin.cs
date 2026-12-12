#nullable enable

using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal sealed record CompanionResinJob(BlockPos Log, Vec3d Approach);

public sealed partial class FeralKinshipCompanionSystem
{
    private const float ResinWellbeingMinimum = 70;
    private const int ResinColumnsPerScan = 256;
    private readonly Dictionary<string, ResinSurvey> resinSurveys = new(StringComparer.Ordinal);

    private sealed class ResinSurvey
    {
        internal readonly BlockPos Cart;
        internal readonly float Radius;
        internal readonly List<(int X, int Z)> Columns = new();
        internal readonly HashSet<BlockPos> Ripe = new();
        internal int NextColumn;
        internal long NextScanAt;

        internal ResinSurvey(BlockPos cart, float radius)
        {
            Cart = cart.Copy();
            Radius = radius;
            int bound = (int)radius;
            for (int x = -bound; x <= bound; x++)
            for (int z = -bound; z <= bound; z++)
                if (x * x + z * z <= radius * radius) Columns.Add((x, z));
            Columns.Sort((a, b) => (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z));
        }
    }

    private static bool IsResinEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.Resin)) == true;

    private static bool IsRipeResinLog(Block? block) =>
        block?.Code is { Domain: "game", Path: "log-resin-pine-ud" or "log-resin-acacia-ud" };

    private bool TryGetResinCamp(Entity entity, out IServerPlayer? owner, out BlockPos? cart, out float radius)
    {
        owner = null;
        cart = null;
        radius = 0;
        if (serverApi == null || !IsResinEnabled(entity) || !entity.Alive || !IsTamedFox(entity)
            || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity) || IsCompanionJuvenile(entity)
            || HasFoxStorageJob(entity) || IsCompanionOwnerOffline(entity)
            || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || GetCompanionBlockAccessPlayer(entity) is not IServerPlayer player || !player.Entity.Alive
            || !AllowsWellbeingDuty(entity, demanding: true)) return false;

        string identity = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        if (packRepository?.Loaded != true || !packRepository.TryGetRecord(identity, out var record)
            || record?.OwnerUid != player.PlayerUID
            || record.Wellbeing is not { HasObservation: true, Version: CompanionWellbeingRules.Version } wellbeing
            || !float.IsFinite(wellbeing.Value) || wellbeing.Value < ResinWellbeingMinimum) return false;

        var marker = GetActiveCairnPosition(player.PlayerUID);
        if (marker == null || marker.dimension != entity.Pos.Dimension
            || serverApi.World.BlockAccessor.GetBlock(marker).Code is not { } code
            || !IsPackMarkerCode(code)) return false;

        owner = player;
        cart = marker;
        radius = GetCompanionCampRadius(entity, marker);
        return true;
    }

    internal bool TryPlanResinHarvest(Entity entity, out CompanionResinJob? job)
    {
        job = null;
        if (!TryGetResinCamp(entity, out var owner, out var cart, out float radius)
            || !CompanionCampBounds.Contains(entity.Pos.AsBlockPos.X, entity.Pos.AsBlockPos.Z, entity.Pos.Dimension,
                cart!.X, cart.Z, cart.dimension, radius)) return false;

        var player = owner!;
        var marker = cart!;
        if (!resinSurveys.TryGetValue(player.PlayerUID, out var survey) || !survey.Cart.Equals(marker)
            || survey.Radius != radius)
        {
            survey = new ResinSurvey(marker, radius);
            resinSurveys[player.PlayerUID] = survey;
        }
        ScanResinColumns(survey);

        var world = serverApi!.World;
        survey.Ripe.RemoveWhere(pos => !IsRipeResinLog(world.BlockAccessor.GetBlock(pos)));
        double nearest = double.MaxValue;
        foreach (var pos in survey.Ripe)
        {
            if (IsNaturalCleanupTargetBackedOff(pos) || !IsNaturalCleanupTargetAvailable(entity, pos)
                || world.Claims.TestAccess(player, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted
                || !TryGetResinApproach(entity, pos, out var approach) || approach == null) continue;
            double distance = entity.Pos.SquareDistanceTo(approach);
            if (distance >= nearest) continue;
            nearest = distance;
            job = new CompanionResinJob(pos.Copy(), approach);
        }
        return job != null;
    }

    private void ScanResinColumns(ResinSurvey survey)
    {
        var world = serverApi!.World;
        long now = world.ElapsedMilliseconds;
        if (now < survey.NextScanAt || survey.Columns.Count == 0) return;
        survey.NextScanAt = now + 600;
        var blocks = world.BlockAccessor;
        var probe = survey.Cart.Copy();
        for (int index = 0; index < Math.Min(ResinColumnsPerScan, survey.Columns.Count); index++)
        {
            var (x, z) = survey.Columns[survey.NextColumn];
            survey.NextColumn = (survey.NextColumn + 1) % survey.Columns.Count;
            probe.Set(survey.Cart.X + x, survey.Cart.Y, survey.Cart.Z + z);
            if (blocks.GetMapChunkAtBlockPos(probe) == null) continue;
            int terrain = blocks.GetTerrainMapheightAt(probe);
            int rain = blocks.GetRainMapHeightAt(probe);
            int minY = Math.Max(0, Math.Min(terrain, rain) - 4);
            int maxY = Math.Min(blocks.MapSizeY - 1, Math.Max(terrain, rain) + 3);
            for (probe.Y = minY; probe.Y <= maxY; probe.Y++)
                if (IsRipeResinLog(blocks.GetBlock(probe))) survey.Ripe.Add(probe.Copy());
        }
    }

    private bool TryGetResinApproach(Entity entity, BlockPos log, out Vec3d? approach)
    {
        approach = null;
        double best = double.MaxValue;
        foreach (var face in BlockFacing.HORIZONTALS)
        {
            var side = log.AddCopy(face);
            for (int lower = 0; lower <= 1; lower++)
            {
                var feet = side.AddCopy(0, -lower, 0);
                var point = new Vec3d(feet.X + .5, feet.InternalY, feet.Z + .5);
                double distance = entity.Pos.SquareDistanceTo(point);
                if (distance >= best || !IsValidFoxStorageApproach(entity, feet, feet.DownCopy(), point)) continue;
                best = distance;
                approach = point;
            }
        }
        return approach != null;
    }

    internal bool CanHarvestResin(Entity entity, BlockPos pos) =>
        TryGetResinCamp(entity, out var owner, out var cart, out float radius)
        && CompanionCampBounds.Contains(pos.X, pos.Z, pos.dimension, cart!.X, cart.Z, cart.dimension, radius)
        && serverApi!.World.Claims.TestAccess(owner!, pos, EnumBlockAccessFlags.Use) == EnumWorldAccessResponse.Granted
        && IsRipeResinLog(serverApi.World.BlockAccessor.GetBlock(pos));

    internal bool ReserveResinLog(Entity entity, CompanionResinJob job) =>
        CanHarvestResin(entity, job.Log) && TryReserveNaturalCleanupTarget(entity, job.Log);

    internal bool TryHarvestResin(Entity entity, CompanionResinJob job)
    {
        if (!CanHarvestResin(entity, job.Log) || entity.Pos.SquareDistanceTo(job.Approach) > 1.45 * 1.45) return false;
        return HarvestRipeResin(entity, job.Log);
    }

    private bool HarvestRipeResin(Entity entity, BlockPos log)
    {
        var world = serverApi!.World;
        var blocks = world.BlockAccessor;
        var block = blocks.GetBlock(log);
        var harvest = block.GetBehavior<BlockBehaviorHarvestable>();
        if (harvest?.harvestedStacks is not { Length: 1 } drops
            || drops[0].ResolvedItemstack?.Collectible?.Code is not { Domain: "game", Path: "resin" }
            || world.GetBlock(block.CodeWithVariant("type", "resinharvested")) is not { EntityClass: "Transient" } harvested)
            return false;
        var resin = drops[0].GetNextItemStack(1);
        if (resin?.StackSize is not > 0) return false;

        // The standard harvested block owns its native transient timer.
        blocks.SetBlock(harvested.Id, log);
        if (TryGetFoxStorage(entity, out _, resin))
        {
            ClearFoxStorageReturnSource(entity);
            ClearFoxStorageFailedTargets(entity);
            entity.WatchedAttributes.SetItemstack(FoxStorageCarryKey, resin);
            entity.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
        }
        else
        {
            world.SpawnItemEntity(resin, entity.Pos.XYZ.AddCopy(0, .2, 0));
        }
        world.PlaySoundAt(harvest.harvestingSound, log, 0, range: 12);
        RecordWellbeingDuty(entity, .25, label: "Collected tree resin");
        return true;
    }
}
