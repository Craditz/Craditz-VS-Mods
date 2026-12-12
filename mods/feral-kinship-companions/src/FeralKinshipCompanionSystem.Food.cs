#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using VintageStoryConfigMigration;

namespace FeralKinshipCompanions;

public sealed partial class FeralKinshipCompanionSystem
{
    private const double DiningBoardInteractionRadius = 3.5d;
    private const string CompanionFoodConfigFileName = "FeralKinshipCompanions.json";
    private const string BlueberryModeConfigKey = "EnableBlueberryMode";
    internal const string FoodStateInitializedKey = "feralKinshipFoodStateInitialized";
    internal const string FoodLevelKey = "feralKinshipFoodLevel";
    internal const string FoodLastUpdateTotalHoursKey = "feralKinshipFoodLastUpdateTotalHours";
    private const float FoodSeekThreshold = 0.65f;
    private const float FoodLowThreshold = 0.25f;
    private const float FoodStarvingThreshold = 0.001f;
    private const double FullFoodDurationHours = 96d;
    private const float MinimumFoodPerItem = 0.25f;
    private const float MaximumFoodPerItem = 0.65f;
    private const float SatietyForFullFoodBonus = 1600f;
    private const float FoodFeedCutoff = 1f - MinimumFoodPerItem;
    private const string DiningAmenityKind = "dining";
    private const string DiningBoardBlockPath = "packamenity-dining";
    private static readonly CreatureDiet CatsCompanionDiet = new()
    {
        FoodCategories = new[] { EnumFoodCategory.Protein }
    };
    // WolfTaming supplies no creatureDiet for adults or pups. Retain its
    // Protein foods and give both ages the same explicit plain-food roles.
    // Safety checks and plant-protein classification still apply below.
    private static readonly CreatureDiet DogsCompanionDiet = new()
    {
        FoodCategories = new[] { EnumFoodCategory.Protein },
        WeightedFoodTags = new[] { "meat", "fish", "egg", "fruit", "vegetable", "grain", "insect" }
            .Select(tag => new WeightedFoodTag { Code = tag, Weight = 1f }).ToArray()
    };
    private static readonly CreatureDiet ExactProviderDiet = new();
    private static readonly string[] CatsCompanionFoodPaths =
    {
        "bushmeat-raw",
        "redmeat-raw",
        "poultry-raw",
        "fish-raw",
        "kibble-meat-raw",
        "kibble-meat-dry",
        "petcookie-meat-perfect"
    };

    private CompanionConfig companionConfig = new();
    private bool blueberryModeEnabled;
    private readonly Dictionary<long, float> lastFoodUiLevelByEntity = new();
    private readonly CompanionFoodRouteRetry foodRouteRetry = new();

    private sealed class CompanionConfig
    {
        public bool EnableCompanionFoodSystem { get; set; } = true;
        public bool AllowCompanionDoorUse { get; set; } = false;
        public bool EnableBramble { get; set; } = true;
        public bool StfuMode { get; set; } = false;
        public bool EnableDiagnosticLogging { get; set; } = false;
        public bool EnableAutomaticNativeIdRelink { get; set; } = false;
        public bool IdleSounds { get; set; } = true;
        public float AmbientIdleSoundChanceMultiplier { get; set; } = 0.25f;
        public float AmbientIdleSoundMinCooldownSeconds { get; set; } = 60f;
        public float AmbientIdleSoundMaxCooldownSeconds { get; set; } = 120f;
        // Asset-code patterns, filtered against the individual animal's actual diet.
        public string[] FavoriteFoodCandidates { get; set; } = new[] { "*:*" };
        public float ReseedingUnlockWellbeing { get; set; } = 80f;
        public float ReseedingPauseWellbeing { get; set; } = 75f;
        public float FertilizerTargetNutrient { get; set; } = 80f;
        public float FertilizerMaxOvershoot { get; set; } = 10f;
    }

    internal bool FoodSystemEnabled => companionConfig.EnableCompanionFoodSystem;
    internal bool DoorUseEnabled => companionConfig.AllowCompanionDoorUse;
    internal bool BrambleEnabled => companionConfig.EnableBramble;
    internal bool StfuModeEnabled => companionConfig.StfuMode;
    internal bool DiagnosticLoggingEnabled => companionConfig.EnableDiagnosticLogging;
    internal bool SourceAnimalIdleVocalizationsEnabled => companionConfig.IdleSounds;
    internal bool BlueberryModeEnabled => blueberryModeEnabled;
    private void LoadCompanionFoodConfig()
    {
        if (serverApi == null)
        {
            return;
        }

        try
        {
            JsonObject? rawConfig = serverApi.LoadModConfig(CompanionFoodConfigFileName);
            blueberryModeEnabled = rawConfig?.KeyExists(BlueberryModeConfigKey) == true
                && rawConfig[BlueberryModeConfigKey].AsBool(false);
            CompanionConfig? loaded = serverApi.LoadModConfig<CompanionConfig>(
                CompanionFoodConfigFileName);
            companionConfig = loaded ?? new CompanionConfig();
            AmbientIdleSoundSettings ambient = SourceAmbientSoundSettings;
            companionConfig.AmbientIdleSoundChanceMultiplier = ambient.ChanceMultiplier;
            companionConfig.AmbientIdleSoundMinCooldownSeconds = ambient.MinSeconds;
            companionConfig.AmbientIdleSoundMaxCooldownSeconds = ambient.MaxSeconds;
            (companionConfig.ReseedingUnlockWellbeing, companionConfig.ReseedingPauseWellbeing) =
                CompanionReseeding.Thresholds(companionConfig.ReseedingUnlockWellbeing, companionConfig.ReseedingPauseWellbeing);
            if (!float.IsFinite(companionConfig.FertilizerTargetNutrient) || companionConfig.FertilizerTargetNutrient < 1 || companionConfig.FertilizerTargetNutrient > 80) companionConfig.FertilizerTargetNutrient = 80;
            if (!float.IsFinite(companionConfig.FertilizerMaxOvershoot) || companionConfig.FertilizerMaxOvershoot < 0 || companionConfig.FertilizerMaxOvershoot > 20) companionConfig.FertilizerMaxOvershoot = 10;
            IdleSoundsConfigMigration migration = IdleSoundsConfigPolicy.Migrate(
                rawConfig?.Token?.ToString());
            companionConfig.IdleSounds = migration.Enabled;
            JsonObject? normalizedRawConfig = migration.NormalizedJson == null
                ? rawConfig
                : JsonObject.FromJson(migration.NormalizedJson);
            // Store the normalized shape so an existing food-only config gains
            // new settings without changing its values or unknown keys. The
            // retired sound key is removed after its value is migrated.
            try
            {
                ConfigDefaults.StorePreservingUnknown(
                    serverApi,
                    CompanionFoodConfigFileName,
                    companionConfig,
                    normalizedRawConfig);
            }
            catch (Exception exception)
            {
                serverApi.Logger.Warning(
                    "[FeralKinshipCompanions] Loaded {0}, but could not write its normalized shape. {1}",
                    CompanionFoodConfigFileName,
                    exception.Message);
            }
        }
        catch (Exception exception)
        {
            companionConfig = new CompanionConfig();
            blueberryModeEnabled = false;
            serverApi.Logger.Error(
                "[FeralKinshipCompanions] Could not load {0}; using safe companion defaults. {1}",
                CompanionFoodConfigFileName,
                exception.Message);
        }
        serverApi.Logger.Notification(
            "[FeralKinshipCompanions] Navigation diagnostics {0} ({1}).",
            DiagnosticLoggingEnabled ? "ENABLED" : "DISABLED", CompanionFoodConfigFileName);
    }

    private void EnsureCompanionFoodState(Entity entity)
    {
        ITreeAttribute status = GetDomesticationStatus(entity, true)!;
        if (status.GetBool(FoodStateInitializedKey, false))
        {
            status.SetFloat(FoodLevelKey, Math.Clamp(status.GetFloat(FoodLevelKey, 1f), 0f, 1f));
            return;
        }

        status.SetBool(FoodStateInitializedKey, true);
        status.SetFloat(FoodLevelKey, 1f);
        status.SetDouble(FoodLastUpdateTotalHoursKey, entity.World.Calendar.TotalHours);
        MarkSocialStateDirty(entity);
    }

    private void UpdateCompanionFood(Entity entity)
    {
        EnsureCompanionFoodState(entity);
        ITreeAttribute status = GetDomesticationStatus(entity, true)!;
        double nowHours = entity.World.Calendar.TotalHours;
        double previousHours = status.GetDouble(FoodLastUpdateTotalHoursKey, nowHours);
        bool ownerOffline = IsCompanionOwnerOffline(entity);

        // Disabling hunger is intentionally a clean compatibility mode. Keep
        // the timestamp current so re-enabling cannot apply a surprise backlog.
        // An offline owner receives the same pause treatment while the loaded
        // companion continues using its ordinary AI and duties.
        if (!FoodSystemEnabled || ownerOffline || IsFoxAwayFromWorld(entity) || IsFoxIncapacitated(entity))
        {
            status.SetDouble(FoodLastUpdateTotalHoursKey, nowHours);
            if (ownerOffline)
            {
                PersistCompanionFoodState(entity, status);
            }
            return;
        }

        double elapsedHours = Math.Max(0d, nowHours - previousHours);
        if (elapsedHours <= 0d)
        {
            return;
        }

        float previousLevel = Math.Clamp(status.GetFloat(FoodLevelKey, 1f), 0f, 1f);
        double foodDurationHours = CompanionFoodDuration(GetFoxPackTalentRank(entity, "efficient-metabolism"));
        float currentLevel = Math.Clamp(
            previousLevel - (float)(elapsedHours / foodDurationHours),
            0f,
            1f);
        status.SetDouble(FoodLastUpdateTotalHoursKey, nowHours);
        status.SetFloat(FoodLevelKey, currentLevel);
        PersistCompanionFoodState(entity, status);

        string previousState = GetFoodStateLabel(previousLevel, true);
        string currentState = GetFoodStateLabel(currentLevel, true);
        bool stateChanged = !string.Equals(previousState, currentState, StringComparison.Ordinal);
        if (!lastFoodUiLevelByEntity.TryGetValue(entity.EntityId, out float lastSent)
            || stateChanged
            || Math.Abs(lastSent - currentLevel) >= 0.01f)
        {
            lastFoodUiLevelByEntity[entity.EntityId] = currentLevel;
            MarkSocialStateDirty(entity);
            SendStateToOwner(entity, string.Empty);
        }
        if (stateChanged && TryGetOwnerPlayer(entity, out IServerPlayer? owner))
        {
            string? eventId = currentLevel <= FoodStarvingThreshold
                ? (TryResolveCompanionFoodTarget(entity, out _, out _) ? null : "food.starving_no_food")
                : currentLevel < FoodLowThreshold
                    ? (TryResolveCompanionFoodTarget(entity, out _, out _) ? "food.hungry_getting_food" : "food.hungry_low_food")
                    : currentLevel < FoodSeekThreshold
                        ? (TryResolveCompanionFoodTarget(entity, out _, out _) ? "food.hungry_getting_food" : "food.hungry_no_food")
                        : null;
            if (eventId != null) EmitDialogueEvent(entity, owner!, eventId, string.Empty, CompanionDialoguePriority.Medium);
        }
    }

    private void PersistCompanionFoodState(Entity entity, ITreeAttribute status)
    {
        string foxId = status.GetString(FoxIdKey, string.Empty);
        if (packRepository?.Loaded == true
            && !string.IsNullOrWhiteSpace(foxId)
            && packRepository.TryGetRecord(foxId, out FoxPackRecordV2? record)
            && record != null)
        {
            record.FoodStateInitialized = true;
            record.FoodLevel = Math.Clamp(status.GetFloat(FoodLevelKey, 1f), 0f, 1f);
            record.FoodLastUpdateTotalHours = status.GetDouble(
                FoodLastUpdateTotalHoursKey,
                entity.World.Calendar.TotalHours);
        }
    }

    internal bool IsCompanionFoodRestricted(Entity entity)
    {
        return FoodSystemEnabled
            && !IsCompanionOwnerOffline(entity)
            && GetCompanionFoodLevel(entity) <= FoodStarvingThreshold;
    }

    internal bool IsCompanionOwnerOffline(Entity entity)
    {
        if (serverApi == null)
        {
            return false;
        }

        string ownerUid = GetCompanionOwnerUid(entity);
        return !string.IsNullOrWhiteSpace(ownerUid)
            && !IsOnlineServerPlayer(serverApi.World.PlayerByUid(ownerUid));
    }

    internal static bool IsOnlineServerPlayer(IPlayer? player) =>
        player is IServerPlayer serverPlayer
        && IsPlayingConnectionState(serverPlayer.ConnectionState);

    internal static bool IsPlayingConnectionState(EnumClientState state) =>
        state == EnumClientState.Playing;

    private void RebaseOwnerCompanionFoodClocks(string ownerUid)
    {
        if (serverApi == null
            || packRepository?.Loaded != true
            || string.IsNullOrWhiteSpace(ownerUid))
        {
            return;
        }

        double nowHours = serverApi.World.Calendar.TotalHours;
        bool changed = false;

        // Loaded entities carry their own timestamp mirror. Rebase both sides
        // so a later ledger refresh cannot restore an offline-era timestamp.
        foreach (Entity entity in loadedFoxes.Values.Where(entity =>
                     entity.Alive
                     && string.Equals(GetCompanionOwnerUid(entity), ownerUid, StringComparison.Ordinal)))
        {
            ITreeAttribute? status = GetDomesticationStatus(entity);
            if (status?.GetBool(FoodStateInitializedKey, false) != true)
            {
                continue;
            }

            status.SetDouble(FoodLastUpdateTotalHoursKey, nowHours);
            PersistCompanionFoodState(entity, status);
            changed = true;
        }

        // Unloaded companions have no tick with which to observe the owner's
        // connection state. Rebase their durable clock at both logout and
        // return so elapsed offline time is never charged on their next load.
        changed |= RebaseCompanionFoodRecords(
            packRepository.GetRecordsForOwner(ownerUid),
            nowHours) > 0;

        if (changed)
        {
            packRepository.Save();
        }
    }

    internal static int RebaseCompanionFoodRecords(
        IEnumerable<FoxPackRecordV2> records,
        double nowHours)
    {
        int changed = 0;
        foreach (FoxPackRecordV2 record in records)
        {
            if (!record.FoodStateInitialized)
            {
                continue;
            }

            record.FoodLastUpdateTotalHours = nowHours;
            changed++;
        }
        return changed;
    }

    internal static bool IsCompanionFullForHandFeed(Entity entity)
        => GetCompanionFoodLevel(entity) >= FoodFeedCutoff;

    internal static float GetCompanionFoodLevel(Entity entity)
    {
        ITreeAttribute? status = GetDomesticationStatus(entity);
        return status?.GetBool(FoodStateInitializedKey, false) == true
            ? Math.Clamp(status.GetFloat(FoodLevelKey, 1f), 0f, 1f)
            : 1f;
    }

    internal static bool ShouldCompanionSeekFood(Entity entity)
    {
        FeralKinshipCompanionSystem? system = entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
        return system?.FoodSystemEnabled == true
            && !system.IsCompanionOwnerOffline(entity)
            && GetCompanionFoodLevel(entity) < FoodSeekThreshold;
    }

    internal static string GetFoodStateLabel(float level, bool enabled)
    {
        if (!enabled) return "Food system disabled";
        level = Math.Clamp(level, 0f, 1f);
        if (level <= FoodStarvingThreshold) return "Starving — needs food";
        if (level < FoodLowThreshold) return "Very hungry";
        if (level < FoodSeekThreshold) return "Hungry";
        return "Well fed";
    }

    internal bool TryResolveCompanionFoodTarget(Entity entity, out BlockPos? diningPos, out Vec3d? target)
    {
        diningPos = null;
        target = null;
        if (!FoodSystemEnabled || !ShouldCompanionSeekFood(entity)) return false;

        foreach ((FoxPackAmenityRecord amenity, BlockEntityFeralKinshipDiningBoard dining) in
                 GetLoadedDiningBoards(entity, requireSuitableFood: true))
        {
            CompanionFoodBoardRouteKey routeKey = new(entity.EntityId,
                amenity.Dimension, amenity.X, amenity.Y, amenity.Z);
            if (foodRouteRetry.IsCoolingDown(routeKey, entity.World.ElapsedMilliseconds)) continue;
            diningPos = new BlockPos(amenity.X, amenity.Y, amenity.Z, amenity.Dimension);
            target = ResolveStandingPositionBeside(entity, diningPos);
            return target != null;
        }
        return false;
    }

    internal void RecordCompanionFoodRouteFailure(Entity entity, BlockPos diningPos)
    {
        foodRouteRetry.RecordFailure(new(entity.EntityId,
            diningPos.dimension, diningPos.X, diningPos.Y, diningPos.Z),
            entity.World.ElapsedMilliseconds);
    }

    internal bool TryResolveCompanionStarvingRestTarget(Entity entity, out Vec3d? target)
    {
        target = null;
        if (!IsCompanionFoodRestricted(entity) || serverApi == null || packRepository?.Loaded != true)
        {
            return false;
        }

        string foxId = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        FoxBedRecord? bed = packRepository.GetBedForFox(foxId);
        GetCompanionCareScope(entity, out BlockPos careCenter, out double careRadius, out _);
        if (bed != null && CompanionCampBounds.Contains(bed.X, bed.Z, bed.Dimension,
                careCenter.X, careCenter.Z, careCenter.dimension, careRadius))
        {
            BlockPos bedPos = new(bed.X, bed.Y, bed.Z, bed.Dimension);
            if (serverApi.World.BlockAccessor.GetChunkAtBlockPos(bedPos) != null
                && serverApi.World.BlockAccessor.GetBlock(bedPos).Code?.Path.StartsWith(
                    FoxBedBlockPathPrefix,
                    StringComparison.OrdinalIgnoreCase) == true)
            {
                target = ResolveStandingPositionBeside(entity, bedPos);
                if (target != null) return true;
            }
        }

        foreach ((FoxPackAmenityRecord amenity, BlockEntityFeralKinshipDiningBoard _) in
                 GetLoadedDiningBoards(entity, requireSuitableFood: false))
        {
            target = ResolveStandingPositionBeside(
                entity,
                new BlockPos(amenity.X, amenity.Y, amenity.Z, amenity.Dimension));
            if (target != null) return true;
            break;
        }

        BlockPos? cart = careCenter;
        if (cart != null && cart.dimension == entity.Pos.Dimension
            && serverApi.World.BlockAccessor.GetChunkAtBlockPos(cart) != null)
        {
            target = ResolveStandingPositionBeside(entity, cart);
            return target != null;
        }

        // A pack can temporarily have no placed structures. Starvation must
        // still suppress work, so rest safely in place until food is supplied.
        target = entity.Pos.XYZ;
        return true;
    }

    internal bool TryConsumeCompanionFood(Entity entity, BlockPos diningPos)
    {
        if (!FoodSystemEnabled || IsCompanionOwnerOffline(entity)
            || entity.Pos.Dimension != diningPos.dimension
            || !IsWithinDiningBoardInteractionRadius(entity, diningPos))
        {
            return false;
        }

        BlockEntityFeralKinshipDiningBoard? dining = EnsureDiningBoardEntity(diningPos);
        CreatureDiet? diet = GetCreatureDiet(entity);
        if (dining == null || diet == null)
        {
            return false;
        }

        if (GetCompanionFoodLevel(entity) >= FoodFeedCutoff)
        {
            return false;
        }

        for (int index = 0; index < dining.Inventory.Count; index++)
        {
            ItemSlot slot = dining.Inventory[index];
            if (slot.Empty || slot.Itemstack == null || !IsSuitableDiningBoardFood(entity, slot.Itemstack, diet))
            {
                continue;
            }

            ItemStack consumed = slot.Itemstack.Clone();
            consumed.StackSize = 1;
            if (slot.TakeOut(1) == null)
            {
                return false;
            }

            slot.MarkDirty();
            dining.MarkDirty(true);
            RestoreCompanionFoodFromStack(entity, consumed);
            foodRouteRetry.Clear(new(entity.EntityId,
                diningPos.dimension, diningPos.X, diningPos.Y, diningPos.Z));
            if (TryGetOwnerPlayer(entity, out IServerPlayer? owner))
                EmitDialogueEvent(entity, owner!, "food.eat.dining_board", string.Empty, CompanionDialoguePriority.Low);
            return true;
        }
        return false;
    }

    private void TryConsumeNearbyDiningBoardFood(Entity entity)
    {
        if (!ShouldCompanionSeekFood(entity)) return;

        foreach ((FoxPackAmenityRecord amenity, BlockEntityFeralKinshipDiningBoard _) in
                 GetLoadedDiningBoards(entity, requireSuitableFood: true))
        {
            BlockPos diningPos = new(amenity.X, amenity.Y, amenity.Z, amenity.Dimension);
            if (IsWithinDiningBoardInteractionRadius(entity, diningPos)
                && TryConsumeCompanionFood(entity, diningPos))
            {
                return;
            }
        }
    }

    private bool TryHandleDirectHandFeed(Entity entity, IServerPlayer owner, ItemSlot slot)
    {
        float levelBeforeFeeding = GetCompanionFoodLevel(entity);
        if (serverApi == null || !FoodSystemEnabled
            || !IsTamedFox(entity) || IsFoxIncapacitated(entity)
            || !IsOwner(entity, owner.PlayerUID)
            || owner.Entity == null
            || owner.Entity.Controls.Sneak
            )
        {
            return false;
        }

        // Validate the server-side actor and target before changing either
        // inventory. The normal entity interaction range is eight blocks.
        if (owner.Entity.Pos.Dimension != entity.Pos.Dimension
            || owner.Entity.Pos.SquareDistanceTo(entity.Pos) > 8d * 8d)
        {
            return false;
        }

        // Provider acceptance can transfer the last item into the mouth and
        // raise obedience/cooldown without eating it. Neither an empty hand
        // nor that cooldown proves consumption; the inventory task credits
        // hunger only when its actual consumption finishes.
        if (slot?.Itemstack == null) return false;

        ItemStack offered = slot.Itemstack.Clone();
        offered.StackSize = 1;
        CreatureDiet? diet = GetCreatureDiet(entity);
        if (diet == null
            || !IsSuitableDiningBoardFood(entity, offered, diet))
        {
            return false;
        }

        // A valid feeding attempt at an almost-full companion is handled
        // without taking food. Letting it fall through would allow PetAI's
        // separate treat/obedience route to consume the same offered item.
        // Validate the diet first so unrelated held-item uses stay untouched.
        if (GetCompanionFoodLevel(entity) >= FoodFeedCutoff)
        {
            // PetAI may already have predicted a client-side treat removal.
            // Re-send the unchanged authoritative slot on this refusal.
            slot.MarkDirty();
            return true;
        }

        // Leave the provider's own raw-food/cookie route intact, including its
        // obedience and mouth-inventory transaction. Kibble and optional foods
        // outside that route use the one-item Companion transaction below.
        if (UsesProviderMouthFeed(entity, offered)) return false;

        // PetAI may put food in its mouth slot instead of removing it. Make
        // Companion feeding authoritative: remove exactly one validated item,
        // then apply its nutrition. PreventSubsequent stops a second consumer.
        if (slot.TakeOut(1) == null) return false;
        slot.MarkDirty();
        RestoreCompanionFoodFromStack(entity, offered);
        EmitDialogueEvent(entity, owner,
            levelBeforeFeeding < FoodSeekThreshold ? "food.owner_fed_hungry" : "food.owner_fed_not_hungry",
            string.Empty, CompanionDialoguePriority.Medium);
        return true;
    }

    internal void CreditCompanionFoodFromHeldItem(Entity entity, ItemStack food)
    {
        if (!FoodSystemEnabled || IsCompanionOwnerOffline(entity) || IsFoxIncapacitated(entity)) return;
        CreatureDiet? diet = GetCreatureDiet(entity);
        if (diet == null || !IsSuitableDiningBoardFood(entity, food, diet)) return;
        RestoreCompanionFoodFromStack(entity, food);
    }

    private void RestoreCompanionFoodFromStack(Entity entity, ItemStack food)
    {
        float foodBefore = GetCompanionFoodLevel(entity);
        FoodNutritionProperties? nutrition = food.Collectible.GetNutritionProperties(entity.World, food, entity);
        RestoreCompanionFoodAmount(entity, CompanionMealRestoration(nutrition, GetFoxPackTalentRank(entity, "better-portions")));
        if (foodBefore < FoodFeedCutoff && GetCompanionFoodLevel(entity) > foodBefore)
            CreditWellbeingFavoriteFood(entity, food);
    }

    private static double CompanionFoodDuration(int metabolismRank) =>
        FullFoodDurationHours * (1d + metabolismRank * .20d);

    private static float CompanionMealRestoration(FoodNutritionProperties? nutrition, int portionsRank) =>
        Math.Clamp(MinimumFoodPerItem + Math.Max(0f, nutrition?.Satiety ?? 0f) / SatietyForFullFoodBonus,
            MinimumFoodPerItem, MaximumFoodPerItem) * (1f + portionsRank * .20f);

    private void RestoreCompanionFoodAmount(Entity entity, float amount)
    {
        EnsureCompanionFoodState(entity);
        float restored = Math.Max(0f, amount);
        restored = Math.Clamp(
            restored,
            0f,
            1f);
        ITreeAttribute status = GetDomesticationStatus(entity, true)!;
        float level = Math.Clamp(status.GetFloat(FoodLevelKey, 1f) + restored, 0f, 1f);
        status.SetFloat(FoodLevelKey, level);
        status.SetDouble(FoodLastUpdateTotalHoursKey, entity.World.Calendar.TotalHours);
        PersistCompanionFoodState(entity, status);
        lastFoodUiLevelByEntity[entity.EntityId] = level;
        MarkSocialStateDirty(entity);
        SendStateToOwner(entity, string.Empty);
    }

    private static bool IsWithinDiningBoardInteractionRadius(Entity entity, BlockPos diningPos)
    {
        // The route target is a safe standing position beside the board, not
        // the board's center. Allow the board's raised collision box while
        // excluding companions on another floor.
        double dx = entity.Pos.X - (diningPos.X + 0.5d);
        double dz = entity.Pos.Z - (diningPos.Z + 0.5d);
        if (entity.Pos.Dimension != diningPos.dimension
            || dx * dx + dz * dz > DiningBoardInteractionRadius * DiningBoardInteractionRadius
            || Math.Abs(entity.Pos.Y - diningPos.Y) > 1.5d) return false;

        // The nearby-care tick must obey the same walls and floors as a walking
        // companion. A board's own raised collision box is a valid endpoint.
        double height = Math.Clamp(entity.CollisionBox.YSize * .45d, .18d, .55d);
        BlockSelection? hit = null;
        EntitySelection? selected = null;
        entity.World.RayTraceForSelection(entity.Pos.XYZ.AddCopy(0,height,0),
            new Vec3d(diningPos.X+.5d,diningPos.InternalY+.2d,diningPos.Z+.5d),
            ref hit,ref selected,
            (pos,block) => block.GetCollisionBoxes(entity.World.BlockAccessor,pos)?.Length > 0,
            _ => false);
        return hit == null || hit.Position.Equals(diningPos);
    }

    private IEnumerable<(FoxPackAmenityRecord amenity, BlockEntityFeralKinshipDiningBoard dining)>
        GetLoadedDiningBoards(Entity entity, bool requireSuitableFood)
    {
        if (serverApi == null || packRepository?.Loaded != true)
        {
            yield break;
        }

        string ownerUid = GetCompanionOwnerUid(entity);
        CreatureDiet? diet = requireSuitableFood ? GetCreatureDiet(entity) : null;
        if (string.IsNullOrWhiteSpace(ownerUid) || (requireSuitableFood && diet == null))
        {
            yield break;
        }

        GetCompanionCareScope(entity, out BlockPos careCenter, out double careRadius, out string careScope);
        int outsideCamp = 0;
        foreach (FoxPackAmenityRecord amenity in packRepository.GetAmenitiesForOwner(ownerUid)
                     .Where(record => record.Dimension == entity.Pos.Dimension
                         && string.Equals(record.Kind, DiningAmenityKind, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(record => entity.Pos.SquareDistanceTo(DiningPosition(record))))
        {
            // Apply the same camp boundary as storage BEFORE touching another
            // camp's block entities/inventories or submitting any path searches.
            if (!IsWithinStorageRoutingScope(amenity, careCenter, careRadius))
            {
                outsideCamp++;
                continue;
            }
            BlockPos pos = new(amenity.X, amenity.Y, amenity.Z, amenity.Dimension);
            BlockEntityFeralKinshipDiningBoard? dining = EnsureDiningBoardEntity(pos);
            if (dining == null) continue;
            if (requireSuitableFood && !ContainsSuitableFood(entity, dining, diet!)) continue;
            yield return (amenity, dining);
        }
        if (outsideCamp > 0 && DiagnosticLoggingEnabled)
            LogDutyDiagnostic(entity, "food-scope", $"scope={careScope} radius={careRadius:0.0} outside-camp={outsideCamp}");
    }

    private void GetCompanionCareScope(Entity entity, out BlockPos center, out double radius, out string scope)
    {
        // A delivery-to-main-cart flag must not move a Work Cart worker's food
        // or rest assignment to another camp.
        if (TryGetStorageRoutingScope(GetCompanionOwnerUid(entity), entity.Pos.Dimension, entity,
                out BlockPos? camp, out radius, out scope, useDeliveryOverride: false) && camp != null)
        {
            center = camp;
            return;
        }

        // Keep a nearby standalone Dining Board usable before a camp is placed.
        center = entity.Pos.AsBlockPos;
        radius = GetCompanionCampRadius(entity);
        scope = $"local@{center}";
    }

    private BlockEntityFeralKinshipDiningBoard? EnsureDiningBoardEntity(BlockPos pos)
    {
        if (serverApi == null || serverApi.World.BlockAccessor.GetChunkAtBlockPos(pos) == null)
        {
            return null;
        }

        Block block = serverApi.World.BlockAccessor.GetBlock(pos);
        if (!string.Equals(block.Code?.Path, DiningBoardBlockPath, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        BlockEntityFeralKinshipDiningBoard? dining =
            serverApi.World.BlockAccessor.GetBlockEntity(pos) as BlockEntityFeralKinshipDiningBoard;
        if (dining == null && !string.IsNullOrWhiteSpace(block.EntityClass))
        {
            serverApi.World.BlockAccessor.SpawnBlockEntity(block.EntityClass, pos);
            dining = serverApi.World.BlockAccessor.GetBlockEntity(pos) as BlockEntityFeralKinshipDiningBoard;
            dining?.MarkDirty(true);
        }
        return dining;
    }

    private static bool ContainsSuitableFood(Entity entity, BlockEntityFeralKinshipDiningBoard dining, CreatureDiet diet)
    {
        for (int index = 0; index < dining.Inventory.Count; index++)
        {
            ItemSlot slot = dining.Inventory[index];
            if (!slot.Empty && slot.Itemstack != null && IsSuitableDiningBoardFood(entity, slot.Itemstack, diet)) return true;
        }
        return false;
    }

    private static bool IsSuitableDiningBoardFood(Entity entity, ItemStack stack, CreatureDiet diet)
        => IsSuitableDiningBoardFood(entity.World, entity.Code,
            TryGetCompanionSpecies(entity, out var species) ? species.Id : null, entity, stack, diet);

    private static bool IsSuitableDiningBoardFood(IWorldAccessor world, AssetLocation entityCode, string? species,
        Entity? eater, ItemStack stack, CreatureDiet diet)
    {
        if (CompanionOptionalFoodCatalog.UnsafeCodes.Contains(stack.Collectible.Code.ToString())) return false;
        string[]? tags = (stack.Collectible.GetCollectibleInterface<ICreatureDietFoodTags>()?.GetFoodTags(stack)
            ?? stack.Collectible.Attributes?["foodTags"].AsArray<string>())?.OfType<string>().ToArray();
        FoodNutritionProperties? actualNutrition = stack.Collectible.GetNutritionProperties(world, stack, eater);
        if (CompanionFoodCompatibility.IsUnsafe(stack, actualNutrition, tags)) return false;
        string[]? foodRoles = CompanionFoodCompatibility.GetTags(stack.Collectible.Code, actualNutrition);
        // Browsing POI tags describe a standing plant, not a meal made from
        // swallowing its block item (including an empty/poisonous berry bush).
        if (stack.Class == EnumItemClass.Block && actualNutrition == null
            && tags?.Length > 0 && tags.All(tag => tag is "sweetBerryBush" or "nibbleCrop")) return false;
        if (species is ("dog" or "cat")
            && stack.Collectible.Code.Path.Split('-').Any(part => part is "onion" or "garlic" or "leek" or "avocado"
                or "raisin" or "raisins"
                || part.StartsWith("macadamia", StringComparison.Ordinal)
                || part.EndsWith("grape", StringComparison.Ordinal) || part.EndsWith("grapes", StringComparison.Ordinal))) return false;
        if (diet.SkipFoodTags != null && (tags?.Any(tag => diet.SkipFoodTags.Contains(tag)) == true
            || foodRoles?.Any(tag => diet.SkipFoodTags.Contains(tag)) == true
            || foodRoles != null && stack.Collectible.Code.Path.Split('-').Any(part => diet.SkipFoodTags.Contains(part)))) return false;
        if (ReferenceEquals(diet, ExactProviderDiet))
            return CompanionProviderFoodPolicy.ExactFoodCodes.TryGetValue(entityCode.ToString(), out string[]? foods)
                && (foods.Contains(stack.Collectible.Code.ToString(), StringComparer.OrdinalIgnoreCase)
                    || (foods.Contains("feralkinshipcompanions:kibble-meat-dry", StringComparer.OrdinalIgnoreCase)
                        && (IsAuditedOptionalMeat(stack, actualNutrition)
                            || foodRoles?.Any(tag => tag is "meat" or "fish" or "egg") == true)));
        // PetAI cookies intentionally have no generic nutrition/tags. Only
        // fully baked treats map to their existing diet category/tag; dough
        // and part-baked variants never inherit this mapping.
        AssetLocation foodCode = stack.Collectible.Code;
        if (foodCode.Domain == "petai")
        {
            if (foodCode.Path == "petcookie-meat-perfect")
                return diet.Matches(EnumFoodCategory.Protein, new[] { "meat" });
            if (foodCode.Path == "petcookie-veggie-perfect")
                return diet.Matches(EnumFoodCategory.Vegetable, new[] { "vegetable" });
        }
        if (IsCatsProvider(entityCode))
        {
            AssetLocation code = stack.Collectible.Code;
            if (CatsCompanionFoodPaths.Contains(code.Path, StringComparer.OrdinalIgnoreCase)
                && ((code.Domain == "game" && code.Path is "bushmeat-raw" or "redmeat-raw" or "poultry-raw" or "fish-raw")
                    || (code.Domain == "feralkinshipcompanions" && code.Path is "kibble-meat-raw" or "kibble-meat-dry")
                    || (code.Domain == "petai" && code.Path == "petcookie-meat-perfect")))
            {
                return true;
            }

            // Cats retain their existing explicit whitelist for ordinary
            // domains. Only audited optional food contracts may pass
            // after that whitelist; never fall through to generic diet tags.
            return foodRoles?.Any(tag => tag is "meat" or "fish" or "egg") == true
                || MatchesOptionalButcheringFood(species, stack, diet) || IsAuditedOptionalMeat(stack, actualNutrition);
        }

        // Use the live stack/eater API so optional runtime nutrition classes
        // keep their own ingredient and preparation logic. Do not turn the
        // broad Protein category into a new global meat tag.
        if (foodRoles != null)
        {
            if (diet.Matches(EnumFoodCategory.NoNutrition, foodRoles)) return true;
            if (species != null)
            {
                // Dogs can share plain plant foods as well as animal protein;
                // Fox Taming foxes should share the core fox's fruit/grain foods.
                if (species == "fox" && foodRoles.Any(t => t is "fruit" or "grain")
                    || foodRoles.Contains("insect") && species is "bear" or "pig" or "raccoon" or "fox" or "chicken") return true;
            }
            // Plant Protein does not turn nuts/beans into meat for a strictly
            // animal-food provider diet, regardless of its broad category.
            if (CompanionFoodCompatibility.IsPlantProtein(stack.Collectible.Code)) return false;
        }
        if (actualNutrition?.Satiety <= 0f && tags?.Length is not > 0 && foodRoles == null) return false;
        if (diet.Matches(actualNutrition?.FoodCategory ?? (EnumFoodCategory)(-1), tags)) return true;
        // Vanilla carrots and other authored vegetables use tastyvegetable;
        // core Companion diets use vegetable. Keep the source species diet
        // intact and translate only that explicit food tag.
        if (tags?.Contains("tastyvegetable", StringComparer.OrdinalIgnoreCase) == true
            && diet.Matches(EnumFoodCategory.NoNutrition, new[] { "vegetable" })) return true;
        if (CompanionFishFoodCatalog.Codes.Contains(foodCode.ToString())
            && diet.Matches(EnumFoodCategory.NoNutrition, new[] { "fish" })) return true;
        return MatchesOptionalButcheringFood(species, stack, diet)
            || (IsAuditedOptionalMeat(stack, actualNutrition) && diet.Matches(EnumFoodCategory.NoNutrition, new[] { "meat" }));
    }

    private static bool IsAuditedOptionalMeat(ItemStack food, FoodNutritionProperties? nutrition)
        => CompanionOptionalFoodCatalog.MeatCodes.Contains(food.Collectible.Code.ToString())
            && (nutrition == null || nutrition.Health >= 0f);

    internal static bool IsCompanionFoodAccepted(Entity entity, ItemStack stack)
    {
        CreatureDiet? diet = GetCreatureDiet(entity);
        return diet != null && IsSuitableDiningBoardFood(entity, stack, diet);
    }

    private static bool MatchesOptionalButcheringFood(string? species, ItemStack stack, CreatureDiet diet)
    {
        if (diet.SkipFoodTags?.Contains("meat", StringComparer.OrdinalIgnoreCase) == true) return false;
        bool acceptsMeat = (diet.WeightedFoodTags?.Any(tag =>
                string.Equals(tag.Code, "meat", StringComparison.OrdinalIgnoreCase)) == true)
            || (diet.FoodCategories?.Contains(EnumFoodCategory.Protein) == true);
        return species != null && CompanionButcheringFoodPolicy.Matches(
                species,
                stack.Collectible.Code.Domain,
                stack.Collectible.Code.Path,
                acceptsMeat);
    }

    private static bool IsCatsProvider(AssetLocation code) =>
        string.Equals(code.Domain, "cats", StringComparison.OrdinalIgnoreCase)
        && code.Path.StartsWith("cat-", StringComparison.OrdinalIgnoreCase);

    private static CreatureDiet? GetCreatureDiet(Entity entity)
        => GetCreatureDiet(entity.World, entity.Code, entity.Properties,
            TryGetCompanionSpecies(entity, out var species) ? species.Id : null,
            IsTamedFox(entity) && IsCompanionJuvenile(entity) && GetCompanionOwnerUid(entity).Length > 0,
            GetDomesticationStatus(entity)?.GetString(ChildAdultEntityCodeKey, string.Empty) ?? string.Empty);

    private static CreatureDiet? GetCreatureDiet(IWorldAccessor world, AssetLocation entityCode, EntityProperties properties, string? species,
        bool ownedJuvenile, string adultCode)
    {
        // Cats replaces its entity AI and does not consistently expose a
        // creatureDiet attribute on every age definition (notably kittens).
        // Companions needs the diet here for Dining Board discovery and
        // consumption, so keep the Cats compatibility contract explicit.
        if (IsCatsProvider(entityCode))
        {
            return CatsCompanionDiet;
        }

        // Every owned FOTSA juvenile with a validated native growth destination
        // shares that adult's diet. This also covers nest birds which have no
        // enabled multiply behavior and therefore cannot use the breeding map.
        if (ownedJuvenile && CompanionFotsaBreedingCatalog.TryGetGrowth(entityCode, out CompanionFotsaOffspring growth))
        {
            EntityProperties? adult = world.GetEntityType(new AssetLocation(growth.AdultCode));
            if (adult?.Attributes?["creatureDiet"].AsObject<CreatureDiet>() is CreatureDiet grownDiet) return grownDiet;
            if (CompanionProviderFoodPolicy.InheritedDietJson.TryGetValue(growth.AdultCode, out string? inheritedAdult))
                return JsonObject.FromJson(inheritedAdult).AsObject<CreatureDiet>();
        }

        // Owned core juveniles use the diet of their verified companion adult form.
        // Vanilla kits otherwise keep their wild meat/egg diet even though the
        // core companion fox diet and tameable treats also support fruit.
        if (ownedJuvenile && adultCode.StartsWith("feralkinship:", StringComparison.Ordinal)
            && CompanionBreedingCatalog.TryGetForJuvenile(entityCode, out CompanionBreedingDefinition family))
        {
            var adultLocation = new AssetLocation(adultCode);
            if (family.MatchesAdultCode(adultLocation)
                && world.GetEntityType(adultLocation)?.Attributes?["creatureDiet"].AsObject<CreatureDiet>() is CreatureDiet companionDiet)
                return companionDiet;
        }

        string code = entityCode.ToString();
        if (CompanionProviderFoodPolicy.CorrectedMonitorCodes.Contains(code)) return ExactProviderDiet;
        CreatureDiet? native = properties.Attributes?["creatureDiet"].AsObject<CreatureDiet>();
        if (native != null) return native;
        if (species == "dog")
            return DogsCompanionDiet;
        if (CompanionProviderFoodPolicy.InheritedDietJson.TryGetValue(code, out string? inherited))
            return JsonObject.FromJson(inherited).AsObject<CreatureDiet>();
        if (CompanionProviderFoodPolicy.ExactFoodCodes.ContainsKey(code)) return ExactProviderDiet;

        return null;
    }

    private static bool UsesProviderMouthFeed(Entity entity, ItemStack food)
    {
        if (entity is not EntityAgent agent || agent.LeftHandItemSlot is not ItemSlotMouth
            || entity.GetBehavior("tameable") == null
            || !TryGetCompanionSpecies(entity, out CompanionSpeciesProfile profile)
            || profile.Id is not ("dog" or "cat")) return false;
        AssetLocation code = food.Collectible.Code;
        return (code.Domain == "game" && code.Path is "bushmeat-raw" or "redmeat-raw" or "poultry-raw")
            || (profile.Id == "cat" && code.Domain == "game" && code.Path == "fish-raw")
            || (code.Domain == "petai" && code.Path == "petcookie-meat-perfect");
    }

    private Vec3d? ResolveStandingPositionBeside(Entity entity, BlockPos pos)
    {
        if (serverApi == null) return null;
        return FindSafeEntityPosition(pos, entity.Properties, entity, 2, 2)
            ?? DiningPosition(pos);
    }

    private static Vec3d DiningPosition(FoxPackAmenityRecord record) => new(
        record.X + 0.5,
        record.Y + record.Dimension * BlockPos.DimensionBoundary,
        record.Z + 0.5);

    private static Vec3d DiningPosition(BlockPos pos) => new(
        pos.X + 0.5,
        pos.Y + pos.dimension * BlockPos.DimensionBoundary,
        pos.Z + 0.5);
}
