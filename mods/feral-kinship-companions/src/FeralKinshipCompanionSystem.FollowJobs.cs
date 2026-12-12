#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private const string FollowJobsMaskKey = "feralKinshipFollowJobsMask";
    private const int FollowJobsScansPerSecond = 8;
    private const int FollowJobsMaxBlockReads = 2048;
    private const int FollowJobsRecentLimit = 64;
    private const int FollowJobsRecipientDistance = 48;

    private readonly record struct FollowSighting(FollowJob Job, string Group, Vec3d Position, int Dimension, bool Exact = false);
    private sealed class FollowSightingHistory
    {
        internal long NextAlert;
        internal long NextThreat;
        internal long LastAlert;
        internal readonly List<(FollowSighting Sighting, long Until)> Recent = new();
    }

    private sealed class FollowJobSurvey
    {
        internal long NextEntities;
        internal long NextRuins;
        internal long NextBlockSweep;
        internal BlockPos? Origin;
        internal int Mask;
        internal int RangeRank;
        internal int Column;
    }

    private static readonly (int X, int Z, int DistanceSquared)[] FollowJobColumns =
        (from x in Enumerable.Range(-FollowJobs.LargestBlockRange - 1, 2 * FollowJobs.LargestBlockRange + 3)
         from z in Enumerable.Range(-FollowJobs.LargestBlockRange - 1, 2 * FollowJobs.LargestBlockRange + 3)
         let distance = x * x + z * z
         where distance <= (FollowJobs.LargestBlockRange + 1) * (FollowJobs.LargestBlockRange + 1)
         orderby distance
         select (x, z, distance)).ToArray();
    private static readonly int[] FollowJobVerticalOffsets =
        new[] { 0 }.Concat(Enumerable.Range(1, 12).SelectMany(offset => new[] { -offset, offset })).ToArray();

    private readonly List<Entity> followJobScouts = new();
    private readonly Dictionary<long, FollowJobSurvey> followJobSurveys = new();
    private readonly Dictionary<string, FollowSightingHistory> followJobHistory = new(StringComparer.Ordinal);
    private readonly Dictionary<int, FollowJob?> followBlockClasses = new();
    private long followJobsTickListenerId;
    private long nextFollowJobsRoster;
    private int followJobsRosterIndex;

    private static int GetFollowJobsMask(Entity animal) =>
        (GetDomesticationStatus(animal)?.GetInt(FollowJobsMaskKey) ?? 0) & FollowJobs.All;

    private void SetFollowJob(Entity animal, IServerPlayer player, string? request)
    {
        if (IsCompanionJuvenile(animal) || string.IsNullOrEmpty(request) || request.Length > 32) return;
        int split = request.IndexOf(':');
        if (split <= 0) return;
        int option = Array.FindIndex(FollowJobs.Options, entry => entry.Key == request[..split]);
        string value = request[(split + 1)..];
        if (option < 0 || value is not ("on" or "off")) return;

        int mask = GetFollowJobsMask(animal);
        int changed = value == "on" ? mask | (1 << option) : mask & ~(1 << option);
        if (mask != changed)
        {
            GetDomesticationStatus(animal, true)!.SetInt(FollowJobsMaskKey, changed);
            MarkSocialStateDirty(animal);
            RegisterFoxInPack(animal);
            packRepository?.Save();
            followJobSurveys.Remove(animal.EntityId);
            nextFollowJobsRoster = 0;
        }
        SendState(animal, player, string.Empty);
    }

    private static bool CanScoutWhileFollowing(Entity animal) =>
        animal.Alive && !animal.Teleporting && !IsFoxAwayFromWorld(animal) && !IsFoxIncapacitated(animal)
        && !IsCompanionJuvenile(animal) && !IsCompanionTransportBusy(animal)
        && !IsExpeditionDeparturePending(animal) && GetCompanionActivityMode(animal) == CompanionActivityMode.Follow;

    private IServerPlayer? GetFollowJobsRecipient(Entity animal) =>
        serverApi?.World.PlayerByUid(GetCompanionFollowPlayerUid(animal)) is IServerPlayer player
        && player.ConnectionState == EnumClientState.Playing
        && player.Entity is { Alive: true } watcher
        && watcher.Pos.Dimension == animal.Pos.Dimension
        && animal.Pos.SquareDistanceTo(watcher.Pos) <= FollowJobsRecipientDistance * FollowJobsRecipientDistance
            ? player : null;

    private void TickFollowJobs()
    {
        if (serverApi == null || packRepository?.Loaded != true || serverChannel == null) return;
        long now = serverApi.World.ElapsedMilliseconds;
        if (now >= nextFollowJobsRoster)
        {
            nextFollowJobsRoster = now + 1000;
            followJobScouts.Clear();
            foreach (Entity animal in loadedFoxes.Values)
            {
                if (GetFollowJobsMask(animal) != 0 && CanScoutWhileFollowing(animal)) followJobScouts.Add(animal);
            }
            var ids = followJobScouts.Select(animal => animal.EntityId).ToHashSet();
            foreach (long id in followJobSurveys.Keys.Where(id => !ids.Contains(id)).ToArray()) followJobSurveys.Remove(id);
            foreach (string uid in followJobHistory.Where(pair => now - pair.Value.LastAlert >= 240000)
                         .Select(pair => pair.Key).ToArray()) followJobHistory.Remove(uid);
        }
        if (followJobScouts.Count == 0) return;
        if (followJobsRosterIndex >= followJobScouts.Count) followJobsRosterIndex = 0;
        Entity scout = followJobScouts[followJobsRosterIndex++];
        int mask = GetFollowJobsMask(scout);
        if (mask == 0 || !CanScoutWhileFollowing(scout) || GetFollowJobsRecipient(scout) is not IServerPlayer recipient) return;
        int rank = GetFoxPerkRank(scout, FollowJobs.RangeTalent);

        if (!followJobSurveys.TryGetValue(scout.EntityId, out FollowJobSurvey? survey))
        {
            survey = new FollowJobSurvey();
            followJobSurveys.Add(scout.EntityId, survey);
        }

        followJobHistory.TryGetValue(recipient.PlayerUID, out FollowSightingHistory? history);
        bool ordinaryAlertReady = history == null || now >= history.NextAlert;
        if ((mask & FollowJobs.AnimalJobs) != 0 && now >= survey.NextEntities
            && (ordinaryAlertReady || FollowJobs.Enabled(mask, FollowJob.Enemies) && now >= (history?.NextThreat ?? 0)))
        {
            survey.NextEntities = now + 750;
            FollowSighting? entity = FindFollowEntity(scout, mask, rank, ordinaryAlertReady, history, now);
            if (entity is FollowSighting occurrence)
            {
                SendFollowSighting(scout, recipient, occurrence, now);
                return;
            }
        }
        if (!ordinaryAlertReady) return;
        if (FollowJobs.Enabled(mask, FollowJob.Ruins) && now >= survey.NextRuins)
        {
            survey.NextRuins = now + 2500;
            FollowSighting? ruin = FindFollowRuin(scout, mask, rank, history, now);
            if (ruin is FollowSighting occurrence)
            {
                SendFollowSighting(scout, recipient, occurrence, now);
                return;
            }
        }
        if ((mask & FollowJobs.BlockJobs) != 0 && FindFollowBlock(scout, mask, rank, survey, history, now) is FollowSighting block)
            SendFollowSighting(scout, recipient, block, now);
    }

    private FollowSighting? FindFollowEntity(Entity scout, int mask, int rank, bool ordinaryAlertReady, FollowSightingHistory? history, long now)
    {
        var point = scout.Pos;
        double range = Math.Max(
            FollowJobs.Enabled(mask, FollowJob.WildAnimals) ? FollowJobs.Radius(mask, FollowJob.WildAnimals, rank) : 0,
            FollowJobs.Enabled(mask, FollowJob.Enemies) || FollowJobs.Enabled(mask, FollowJob.WildKin)
                ? FollowJobs.Radius(mask, FollowJob.Enemies, rank) : 0);
        string kin = FollowJobs.Enabled(mask, FollowJob.WildKin)
            ? FollowJobs.SpeciesKey(CompanionSpeciesPresentation.ExactCode(
                CompanionSpeciesPresentation.SourceCode(scout.Properties, scout.Code?.ToString())) ?? scout.Code,
                GetCompanionSpecies(scout))
            : string.Empty;

        FollowSighting? best = null;
        double nearest = double.MaxValue;
        foreach (Entity trial in scout.World.GetEntitiesAround(point.XYZ, (float)range, 9f))
        {
            if (trial is not EntityAgent animal || trial is EntityPlayer || !trial.Alive || trial.EntityId == scout.EntityId
                || trial.Pos.Dimension != point.Dimension || trial.Code == null || IsTamedOrBeingTamed(trial)
                || trial.Code.Path.StartsWith("trainingdummy", StringComparison.Ordinal)
                || trial.Code.Path.StartsWith("locust-hacked", StringComparison.Ordinal)) continue;

            bool enemy = IsKnownHostile(trial) || IsPredator(trial);
            string species = FollowJobs.SpeciesKey(trial.Code);
            double dx = trial.Pos.X - point.X, dy = trial.Pos.Y - point.Y, dz = trial.Pos.Z - point.Z;
            FollowJob job;
            if (enemy && FollowJobs.InRange(mask, FollowJob.Enemies, rank, dx, dy, dz))
            {
                if (now < (history?.NextThreat ?? 0)) continue;
                job = FollowJob.Enemies;
            }
            else if (!ordinaryAlertReady) continue;
            else if (kin.Length > 0 && kin == species && FollowJobs.InRange(mask, FollowJob.WildKin, rank, dx, dy, dz))
                job = FollowJob.WildKin;
            else if ((trial.Tags.Overlaps(animalTag) || !enemy && trial.HasBehavior<EntityBehaviorHarvestable>())
                && FollowJobs.InRange(mask, FollowJob.WildAnimals, rank, dx, dy, dz))
                job = FollowJob.WildAnimals;
            else continue;

            var sighting = FollowAnimalSighting(animal, species, job);
            double distance = dx * dx + dy * dy + dz * dz;
            if (IsRecentSighting(history, sighting, now) || !BetterFollowSighting(best, job, distance, nearest)) continue;
            best = sighting;
            nearest = distance;
        }
        return best;
    }

    private static FollowSighting FollowAnimalSighting(EntityAgent animal, string species, FollowJob job)
    {
        bool grouped = animal.HerdId != 0;
        string key = "animal:" + (grouped ? species + ":" + animal.HerdId : species);
        return new FollowSighting(job, key, animal.Pos.XYZ, animal.Pos.Dimension, grouped);
    }

    private static bool BetterFollowSighting(FollowSighting? current, FollowJob job, double distance, double bestDistance)
    {
        int Priority(FollowJob option) => option == FollowJob.Enemies ? 0 : option == FollowJob.WildKin ? 1 : 2;
        return current == null || Priority(job) < Priority(current.Value.Job)
            || Priority(job) == Priority(current.Value.Job) && distance < bestDistance;
    }

    private bool ShouldMergeFollowThreatWithEarlyWarning(Entity scout, Entity predator, long now)
    {
        if (predator is not EntityAgent agent || !CanScoutWhileFollowing(scout)
            || GetFollowJobsRecipient(scout) is not IServerPlayer recipient) return false;
        int mask = GetFollowJobsMask(scout);
        if (!FollowJobs.Enabled(mask, FollowJob.Enemies)) return false;
        var sighting = FollowAnimalSighting(agent, FollowJobs.SpeciesKey(predator.Code), FollowJob.Enemies);
        return IsRecentSighting(followJobHistory.GetValueOrDefault(recipient.PlayerUID), sighting, now)
            || FollowJobs.InRange(mask, FollowJob.Enemies, GetFoxPerkRank(scout, FollowJobs.RangeTalent),
                predator.Pos.X - scout.Pos.X, predator.Pos.Y - scout.Pos.Y, predator.Pos.Z - scout.Pos.Z);
    }

    private FollowSighting? FindFollowRuin(Entity scout, int mask, int rank, FollowSightingHistory? history, long now)
    {
        var point = scout.Pos;
        if (point.Dimension != 0) return null;
        int range = (int)Math.Ceiling(FollowJobs.Radius(mask, FollowJob.Ruins, rank));
        double nearest = double.MaxValue;
        FollowSighting? best = null;
        var blocks = scout.World.BlockAccessor;
        BlockPos origin = point.AsBlockPos;
        blocks.WalkStructures(
            new BlockPos(origin.X - range, Math.Max(0, origin.Y - 10), origin.Z - range, 0),
            new BlockPos(origin.X + range, Math.Min(blocks.MapSizeY - 1, origin.Y + 10), origin.Z + range, 0),
            structure =>
            {
                if (!IsRecordedRuin(structure) || structure.Code?.EndsWith("buriedtreasurechest", StringComparison.Ordinal) == true) return;
                var bounds = structure.Location;
                var position = new Vec3d(Math.Clamp(point.X, bounds.X1, bounds.X2),
                    Math.Clamp(point.Y, bounds.Y1, bounds.Y2), Math.Clamp(point.Z, bounds.Z1, bounds.Z2));
                double dx = position.X - point.X, dy = position.Y - point.Y, dz = position.Z - point.Z;
                double distance = dx * dx + dy * dy + dz * dz;
                if (distance >= nearest || !FollowJobs.InRange(mask, FollowJob.Ruins, rank, dx, dy, dz)) return;
                if (dx * dx + dz * dz < 4)
                    position.Set((bounds.X1 + bounds.X2) * .5, position.Y, (bounds.Z1 + bounds.Z2) * .5);
                var sighting = new FollowSighting(FollowJob.Ruins,
                    $"ruin:{structure.Code}:{bounds.X1},{bounds.Y1},{bounds.Z1}", position, 0, true);
                if (IsRecentSighting(history, sighting, now)) return;
                best = sighting;
                nearest = distance;
            });
        return best;
    }

    private FollowSighting? FindFollowBlock(Entity scout, int mask, int rank, FollowJobSurvey survey, FollowSightingHistory? history, long now)
    {
        BlockPos current = scout.Pos.AsBlockPos;
        if (survey.Origin is not BlockPos center || survey.Mask != mask || survey.RangeRank != rank || center.dimension != current.dimension
            || HorizontalDistanceSquared(center.X - current.X, center.Z - current.Z) > 64 || Math.Abs(center.Y - current.Y) > 4)
        {
            survey.Origin = center = current.Copy();
            survey.Mask = mask;
            survey.RangeRank = rank;
            survey.Column = 0;
            survey.NextBlockSweep = 0;
        }
        if (now < survey.NextBlockSweep) return null;

        double maxRadius = 0;
        int maxHeight = 0;
        for (int i = (int)FollowJob.Flint; i < FollowJobs.Options.Length; i++)
        {
            if (!FollowJobs.Enabled(mask, (FollowJob)i)) continue;
            maxRadius = Math.Max(maxRadius, FollowJobs.Radius(mask, (FollowJob)i, rank));
            maxHeight = Math.Max(maxHeight, FollowJobs.Options[i].Height);
        }
        double maxColumnDistance = (maxRadius + 1) * (maxRadius + 1);
        long deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 600;
        int reads = 0;
        var blocks = scout.World.BlockAccessor;
        var pos = center.Copy();
        while (survey.Column < FollowJobColumns.Length && reads < FollowJobsMaxBlockReads)
        {
            var offset = FollowJobColumns[survey.Column];
            if (offset.DistanceSquared > maxColumnDistance) break;
            survey.Column++;
            pos.X = center.X + offset.X;
            pos.Z = center.Z + offset.Z;
            foreach (int height in FollowJobVerticalOffsets)
            {
                if (Math.Abs(height) > maxHeight) break;
                pos.Y = center.Y + height;
                if (pos.Y < 1 || pos.Y >= blocks.MapSizeY - 1) continue;
                reads++;
                int blockId = blocks.GetBlockId(pos);
                if (blockId == 0) continue;
                if (!followBlockClasses.TryGetValue(blockId, out FollowJob? option))
                {
                    option = FollowJobs.BlockJob(scout.World.GetBlock(blockId));
                    followBlockClasses.Add(blockId, option);
                }
                if (option is not FollowJob job || !FollowJobs.InRange(mask, job, rank,
                        pos.X + .5 - scout.Pos.X, pos.Y - scout.Pos.Y, pos.Z + .5 - scout.Pos.Z))
                    continue;
                var sighting = new FollowSighting(job, "block:" + job,
                    new Vec3d(pos.X + .5, pos.InternalY + .5, pos.Z + .5), pos.dimension);
                if (!IsRecentSighting(history, sighting, now) && IsFollowBlockExposed(blocks, pos, job))
                {
                    // Continue the sweep at the next column so one large patch
                    // cannot repeatedly occupy the beginning of the search.
                    return sighting;
                }
            }
            if (Stopwatch.GetTimestamp() >= deadline) return null;
        }
        if (survey.Column == FollowJobColumns.Length || FollowJobColumns[survey.Column].DistanceSquared > maxColumnDistance)
        {
            survey.Column = 0;
            survey.NextBlockSweep = now + 1200;
        }
        return null;
    }

    private static bool IsFollowBlockExposed(IBlockAccessor blocks, BlockPos position, FollowJob job)
    {
        if (job == FollowJob.WildCrops && blocks.GetBlock(position.DownCopy()) is BlockFarmland) return false;
        BlockPos above = position.UpCopy();
        if (job is FollowJob.Copper or FollowJob.Tin)
        {
            if (position.dimension != 0 || position.Y < blocks.GetTerrainMapheightAt(position)) return false;
            if (above.Y < blocks.GetRainMapHeightAt(position)
                && blocks.GetLightLevel(above, EnumLightLevelType.OnlySunLight) == 0) return false;
            return !blocks.GetBlock(above).SideSolid[BlockFacing.DOWN.Index];
        }
        if (!blocks.GetBlock(above).SideSolid[BlockFacing.DOWN.Index]) return true;
        return BlockFacing.HORIZONTALS.Any(side =>
            !blocks.GetBlock(position.AddCopy(side)).SideSolid[side.Opposite.Index]);
    }

    private static bool IsRecentSighting(FollowSightingHistory? history, FollowSighting candidate, long now)
    {
        if (history == null) return false;
        return history.Recent.Any(entry => entry.Until > now && entry.Sighting.Dimension == candidate.Dimension
            && entry.Sighting.Group == candidate.Group
            && (candidate.Job != FollowJob.Enemies || entry.Sighting.Job == FollowJob.Enemies)
            && (candidate.Exact || entry.Sighting.Position.SquareDistanceTo(candidate.Position) <= 64));
    }

    private void SendFollowSighting(Entity animal, IServerPlayer player, FollowSighting sighting, long now)
    {
        if (!followJobHistory.TryGetValue(player.PlayerUID, out FollowSightingHistory? history))
        {
            history = new FollowSightingHistory();
            followJobHistory.Add(player.PlayerUID, history);
        }
        history.LastAlert = now;
        history.NextAlert = now + 5000;
        if (sighting.Job == FollowJob.Enemies) history.NextThreat = now + 2500;
        history.Recent.RemoveAll(entry => entry.Until <= now);
        if (history.Recent.Count >= FollowJobsRecentLimit) history.Recent.RemoveAt(0);
        history.Recent.Add((sighting, now + (sighting.Job == FollowJob.Enemies ? 45000 : 180000)));

        var point = player.Entity.Pos;
        string direction = FollowJobs.Direction(sighting.Position.X - point.X,
            sighting.Position.Y - point.InternalY, sighting.Position.Z - point.Z);
        string bearing = CompanionLang.For(player, "follow-direction-" + direction);
        string name = CompanionLang.For(player, "follow-find-" + FollowJobs.Options[(int)sighting.Job].Key);
        serverChannel!.SendPacket(new CompanionThoughtPacket
        {
            TargetEntityId = animal.EntityId,
            Text = CompanionLang.For(player, "follow-alert-bubble", name, bearing),
            DurationMs = 4200,
            Priority = sighting.Job == FollowJob.Enemies ? 95 : 55,
            SemanticGroup = "follow-job",
            ExpiresAtUtcMs = UtcNowMs() + 8500
        }, player);
        player.SendMessage(GlobalConstants.GeneralChatGroup,
            CompanionLang.For(player, "follow-alert-chat", GetFoxDisplayName(animal), name, bearing),
            EnumChatType.Notification);
    }
}
