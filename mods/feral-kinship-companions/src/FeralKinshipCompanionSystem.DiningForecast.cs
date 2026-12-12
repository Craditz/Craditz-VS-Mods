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

public sealed partial class FeralKinshipCompanionSystem
{
    private enum DiningScopeKind { Pack, Work, Standalone, Outside }
    private sealed record DiningScope(DiningScopeKind Kind, BlockPos Center, double Radius);
    private sealed record DiningBoardStock(BlockPos Position, ItemStack[] Stacks);
    private sealed record DiningFoodSource(int Board, ItemStack Stack);
    private sealed record DiningDiner(string Species, DiningForecastDiner Forecast);
    private sealed record DiningSpecies(string Name, int Missing, double? ShortageHours, int[] Boards);
    private sealed record DiningForecast(DiningBoardStock[] Boards, int TotalBoards, int StockedBoards,
        int UnknownDiets, int Paused, DiningSpecies[] Species, double CheckedThrough, double DayHours);
    private sealed record CachedDiningForecast(DiningScope Scope, long Until, DiningForecast Forecast);

    private readonly Dictionary<string, CachedDiningForecast> diningForecastCache = new(StringComparer.Ordinal);

    private (string Summary, string Details)? GetDiningForecast(IServerPlayer player, BlockPos pos)
    {
        var world = serverApi!.World;
        if (player.Entity.Pos.SquareDistanceTo(pos.ToVec3d().Add(.5, .5, .5)) > 64d
            || world.BlockAccessor.GetChunkAtBlockPos(pos) == null
            || world.BlockAccessor.GetBlockEntity(pos) is not BlockEntityFeralKinshipDiningBoard
            || packRepository!.GetAmenity(pos) is not { Kind: DiningAmenityKind } amenity
            || !packRepository.SamePack(amenity.OwnerUid, player.PlayerUID)
            || world.Claims.TestAccess(player, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return null;

        DiningScope scope = ResolveDiningScope(player.PlayerUID, pos);
        if (scope.Kind == DiningScopeKind.Outside)
        {
            string outside = CompanionLang.For(player, "dining-forecast-outside");
            return (outside, outside);
        }

        string account = packRepository.PackAccount(player.PlayerUID);
        long now = world.ElapsedMilliseconds;
        if (!diningForecastCache.TryGetValue(account, out var cached) || cached.Until <= now || cached.Scope != scope)
        {
            // Keep a short shared snapshot so hovering packmates reuse the stock and diet scan.
            if (diningForecastCache.Count >= 64)
            {
                foreach (var key in diningForecastCache.Where(pair => pair.Value.Until <= now).Select(pair => pair.Key).ToArray())
                    diningForecastCache.Remove(key);
                if (diningForecastCache.Count >= 64) diningForecastCache.Clear();
            }
            cached = new CachedDiningForecast(scope, now + 1000, BuildDiningForecast(player.PlayerUID, scope));
            diningForecastCache[account] = cached;
        }
        return (FormatDiningForecast(player, pos, scope.Kind, cached.Forecast, false),
            FormatDiningForecast(player, pos, scope.Kind, cached.Forecast, true));
    }

    private DiningScope ResolveDiningScope(string uid, BlockPos pos)
    {
        bool hasCamp = TryGetStorageRoutingScope(uid, pos.dimension, null, out BlockPos? camp, out double radius, out _);
        if (hasCamp && camp != null && WithinDiningForecast(pos, camp, radius))
            return new DiningScope(DiningScopeKind.Pack, camp, radius);

        foreach (var work in packRepository!.PackOwners(uid).SelectMany(packRepository.GetWorkCartsForOwner)
                     .Where(work => work.Dimension == pos.dimension)
                     .OrderBy(work => HorizontalSquareDistance(pos.ToVec3d(), new BlockPos(work.X, work.Y, work.Z, work.Dimension))))
        {
            var center = new BlockPos(work.X, work.Y, work.Z, work.Dimension);
            double workRadius = GetOwnerWorkCartRadius(work.OwnerUid, work.Kind);
            if (WithinDiningForecast(pos, center, workRadius))
                return new DiningScope(DiningScopeKind.Work, center, workRadius);
        }
        return new DiningScope(hasCamp ? DiningScopeKind.Outside : DiningScopeKind.Standalone, pos, 0);
    }

    private static bool WithinDiningForecast(BlockPos at, BlockPos center, double radius) =>
        CompanionCampBounds.Contains(at.X, at.Z, at.dimension, center.X, center.Z, center.dimension, radius);

    private DiningForecast BuildDiningForecast(string uid, DiningScope scope)
    {
        var world = serverApi!.World;
        var boards = new List<DiningBoardStock>();
        int total = 0;
        foreach (var amenity in packRepository!.GetAmenitiesForOwner(uid))
        {
            if (!string.Equals(amenity.Kind, DiningAmenityKind, StringComparison.Ordinal)) continue;
            var at = new BlockPos(amenity.X, amenity.Y, amenity.Z, amenity.Dimension);
            if (scope.Kind == DiningScopeKind.Standalone ? !scope.Center.Equals(at) : !WithinDiningForecast(at, scope.Center, scope.Radius))
                continue;
            if (world.BlockAccessor.GetChunkAtBlockPos(at) == null)
            {
                total++;
                continue;
            }
            if (world.BlockAccessor.GetBlock(at) is not BlockFeralKinshipDiningBoard) continue;
            total++;
            if (world.BlockAccessor.GetBlockEntity(at) is not BlockEntityFeralKinshipDiningBoard board) continue;
            var meals = Enumerable.Range(0, board.Inventory.Count).Select(i => board.Inventory[i].Itemstack)
                .OfType<ItemStack>().Where(stack => stack.StackSize > 0).ToArray();
            boards.Add(new DiningBoardStock(at, meals));
        }

        // Deterministic ordering keeps an equal-distance stock choice the same
        // for every viewer in the same camp.
        var orderedBoards = boards.OrderBy(board => board.Position.X).ThenBy(board => board.Position.Z)
            .ThenBy(board => board.Position.Y).ToArray();
        var stock = orderedBoards.SelectMany((board, index) => board.Stacks.Select(stack => new DiningFoodSource(index, stack))).ToArray();
        var stockCount = stock.Select(slot => slot.Stack.StackSize).ToArray();

        int unknown = 0, paused = 0;
        var diners = new List<DiningDiner>();
        foreach (var record in packRepository.SharedRoster(uid, archived: false))
        {
            if (string.Equals(record.Status, "Dead", StringComparison.OrdinalIgnoreCase)) continue;
            bool hasWorkHome = record.HasHome && string.Equals(record.HomeType, "workcart", StringComparison.OrdinalIgnoreCase);
            if (scope.Kind == DiningScopeKind.Work
                ? !hasWorkHome || record.HomeX != scope.Center.X || record.HomeY != scope.Center.Y
                    || record.HomeZ != scope.Center.Z || record.HomeDimension != scope.Center.dimension
                : hasWorkHome) continue;

            loadedFoxes.TryGetValue(record.EntityId, out Entity? body);
            if (body != null && (!string.Equals(GetCompanionOwnerUid(body), record.OwnerUid, StringComparison.Ordinal)
                || GetDomesticationStatus(body)?.GetString(FoxIdKey) != record.FoxId)) body = null;
            if (!IsOnlineServerPlayer(world.PlayerByUid(record.OwnerUid))
                || record.Courier?.Active == true || record.BackpackDeliveryActive
                || record.Status.StartsWith("Away \u2014", StringComparison.OrdinalIgnoreCase)
                || string.Equals(record.Status, "MIA", StringComparison.OrdinalIgnoreCase)
                || (body != null ? !body.Alive || IsFoxAwayFromWorld(body) || IsFoxIncapacitated(body)
                    || body.Pos.Dimension != scope.Center.dimension
                    : record.HealthState is MortallyWoundedHealthState or RecoveringHealthState
                        || record.HasLastKnownPosition && record.LastKnownDimension != scope.Center.dimension))
            {
                paused++;
                continue;
            }

            string species = CompanionSpeciesCatalog.TryGetById(record.SpeciesId, out var profile)
                ? profile.DisplayName : GetCompanionSpeciesDisplayName(record);
            string? speciesId = body != null && TryGetCompanionSpecies(body, out var liveSpecies) ? liveSpecies.Id : profile?.Id;
            AssetLocation? code = body?.Code ?? CompanionSpeciesPresentation.ExactCode(record.EntityCode);
            var properties = body?.Properties ?? (code == null ? null : world.GetEntityType(code));
            CreatureDiet? diet = body != null ? GetCreatureDiet(body)
                : properties == null || code == null ? null
                : GetCreatureDiet(world, code, properties, speciesId, record.IsJuvenile, record.ChildAdultEntityCode);
            if (stock.Length > 0 && (code == null || diet == null))
            {
                unknown++;
                continue;
            }

            var position = body?.Pos.XYZ ?? (record.HasLastKnownPosition
                ? new Vec3d(record.LastKnownX + .5, record.LastKnownY, record.LastKnownZ + .5)
                : scope.Center.ToVec3d().Add(.5, 0, .5));
            int portions = body == null ? packRepository.GetPackTalentRank(record.OwnerUid, "better-portions")
                : GetFoxPackTalentRank(body, "better-portions");
            int metabolism = body == null ? packRepository.GetPackTalentRank(record.OwnerUid, "efficient-metabolism")
                : GetFoxPackTalentRank(body, "efficient-metabolism");
            var meals = stock.Select((slot, index) => (slot, index))
                .Where(entry => IsSuitableDiningBoardFood(world, code!, speciesId, body, entry.slot.Stack, diet!))
                .OrderBy(entry => EntryDiningDistance(position, orderedBoards[entry.slot.Board].Position))
                .Select(entry => new DiningMealOption(entry.index,
                    CompanionMealRestoration(entry.slot.Stack.Collectible.GetNutritionProperties(world, entry.slot.Stack, body), portions)))
                .ToArray();
            float level = body == null ? record.FoodStateInitialized ? record.FoodLevel : 1f : GetCompanionFoodLevel(body);
            if (!float.IsFinite(level)) level = 1f;
            diners.Add(new DiningDiner(species, new DiningForecastDiner(level, CompanionFoodDuration(metabolism), meals)));
        }

        double day = world.Calendar.HoursPerDay;
        var projection = DiningFoodForecast.Project(stockCount, diners.Select(diner => diner.Forecast).ToArray(), FoodSeekThreshold, 30 * day);
        var summaries = diners.Select((diner, i) => (diner, i)).GroupBy(entry => entry.diner.Species, StringComparer.OrdinalIgnoreCase)
            .Select(group => new DiningSpecies(group.Key, group.Count(entry => entry.diner.Forecast.Meals.Length == 0),
                group.Min(entry => projection.Shortages[entry.i]),
                group.SelectMany(entry => entry.diner.Forecast.Meals).Select(meal => stock[meal.StockIndex].Board).Distinct().ToArray()))
            .OrderBy(species => species.ShortageHours ?? double.MaxValue)
            .ThenBy(species => species.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        return new DiningForecast(orderedBoards, total, summaries.SelectMany(species => species.Boards).Distinct().Count(),
            unknown, paused, summaries, projection.CheckedThroughHours, day);
    }

    private static double EntryDiningDistance(Vec3d from, BlockPos board) =>
        from.SquareDistanceTo(board.ToVec3d().Add(.5, 0, .5));

    private static string FormatDiningForecast(IServerPlayer player, BlockPos viewed, DiningScopeKind scope,
        DiningForecast forecast, bool details)
    {
        string Text(string key, params object[] args) => CompanionLang.For(player, key, args);
        string BoardCount() => forecast.Boards.Length < forecast.TotalBoards
            ? Text("dining-forecast-partial", forecast.Boards.Length, forecast.TotalBoards)
            : Text("dining-forecast-boards", forecast.TotalBoards, forecast.StockedBoards);
        string Duration(double? hours)
        {
            double days = (hours ?? forecast.CheckedThrough) / forecast.DayHours;
            if (hours == null && days >= 1) return Text("dining-forecast-at-least", (int)Math.Floor(days));
            if (days < .5) return Text(hours == null ? "dining-forecast-beyond" : "dining-forecast-soon");
            int wholeDays = Math.Max(1, (int)Math.Round(days, MidpointRounding.AwayFromZero));
            return Text(wholeDays == 1 ? "dining-forecast-one-day" : "dining-forecast-days", wholeDays);
        }

        string name = Text(scope switch
        {
            DiningScopeKind.Work => "dining-forecast-work",
            DiningScopeKind.Standalone => "dining-forecast-standalone",
            _ => "dining-forecast-pack"
        });
        var lines = new List<string>();
        if (details)
        {
            lines.Add(Text("dining-forecast-summary", name, BoardCount()));
            foreach (var species in forecast.Species)
            {
                if (species.Missing > 0)
                {
                    string missing = Text("dining-hint-missing", species.Missing, species.Name);
                    lines.Add(species.Boards.Length == 0 ? missing : Text("dining-forecast-some-stock", missing,
                        DescribeDiningStock(player, viewed, forecast.Boards, species.Boards)));
                }
                else
                {
                    lines.Add(Text("dining-forecast-species", species.Name, Duration(species.ShortageHours),
                        DescribeDiningStock(player, viewed, forecast.Boards, species.Boards)));
                }
            }
            if (forecast.Paused > 0) lines.Add(Text("dining-forecast-paused", forecast.Paused));
        }
        else if (forecast.Species.Length > 0)
        {
            var next = forecast.Species[0];
            lines.Add(next.Missing > 0 ? Text("dining-hint-missing", next.Missing, next.Name)
                : next.ShortageHours != null ? Text("dining-forecast-next", next.Name, Duration(next.ShortageHours))
                : Text("dining-forecast-covered", Duration(null)));
            if (forecast.Species.Length > 1)
            {
                int extra = forecast.Species.Skip(1).Count(species => species.Missing > 0);
                if (extra > 0) lines.Add(Text("dining-hint-more", extra));
            }
        }
        if (!details)
        {
            lines.Add(Text("dining-forecast-summary", name, BoardCount()));
            if (forecast.Species.Length > 0 || forecast.Paused > 0)
                lines.Add(Text("dining-forecast-controls"));
        }
        if (forecast.Species.Length == 0 && forecast.UnknownDiets == 0)
            lines.Add(Text(forecast.Paused > 0 ? "dining-forecast-no-active" : "dining-hint-empty-pack"));
        if (forecast.UnknownDiets > 0) lines.Add(Text("dining-hint-unknown", forecast.UnknownDiets));
        return string.Join("\n", lines);
    }

    private static string DescribeDiningStock(IServerPlayer player, BlockPos viewed, DiningBoardStock[] boards, int[] foodBoards)
    {
        if (foodBoards.Length == 0) return CompanionLang.For(player, "dining-forecast-no-stock");
        string location;
        if (foodBoards.Any(index => boards[index].Position.Equals(viewed)))
        {
            location = CompanionLang.For(player, "dining-forecast-here");
        }
        else
        {
            var eyes = player.Entity.Pos;
            BlockPos nearest = foodBoards.Select(index => boards[index].Position)
                .MinBy(position => EntryDiningDistance(eyes.XYZ, position))!;
            double dx = nearest.X + .5 - eyes.X, dz = nearest.Z + .5 - eyes.Z;
            int blocks = Math.Max(1, (int)Math.Round(Math.Sqrt(EntryDiningDistance(eyes.XYZ, nearest))));
            if (dx * dx + dz * dz < 1 && Math.Abs(nearest.Y - eyes.Y) >= 1)
            {
                location = CompanionLang.For(player, nearest.Y > eyes.Y ? "dining-forecast-up" : "dining-forecast-down", blocks);
            }
            else
            {
                string[] directions = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
                int bearing = ((int)Math.Round(Math.Atan2(dx, -dz) * 4 / Math.PI, MidpointRounding.AwayFromZero) + 8) % 8;
                location = CompanionLang.For(player, "dining-forecast-direction", blocks, directions[bearing]);
            }
        }
        return foodBoards.Length == 1 ? location : CompanionLang.For(player, "dining-forecast-other-boards", location, foodBoards.Length - 1);
    }
}
