#nullable enable

using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal sealed class CompanionKnappingProject(BlockEntityKnappingSurface surface, int recipeId, long nextChipAt)
{
    internal BlockPos Position { get; } = surface.Pos.Copy();
    internal WeakReference<BlockEntityKnappingSurface> Surface { get; } = new(surface);
    internal int RecipeId { get; } = recipeId;
    internal long NextChipAt { get; set; } = nextChipAt;
    internal Dictionary<string, (int Limit, int Used)> ChipsByCompanion { get; } = new(StringComparer.Ordinal);
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const int KnappingOwnerRange = 5;
    private const int KnappingCompanionRange = 8;
    private readonly Dictionary<string, CompanionKnappingProject> knappingProjects = new(StringComparer.Ordinal);

    private static bool IsKnappingEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.Knapping)) == true;

    internal void RememberKnappingProject(IServerPlayer owner, BlockEntityKnappingSurface surface)
    {
        if (serverApi == null || surface.BaseMaterial is not { } material
            || surface.SelectedRecipe is not { Ingredient: { } ingredient } recipe || !ingredient.SatisfiesAsIngredient(material)
            || !IsNearVoxelWorkpiece(owner.Entity, surface.Pos, KnappingOwnerRange)
            || !CanPlayerModifyBlock(owner, surface.Pos)) return;

        long firstChipAt = serverApi.World.ElapsedMilliseconds;
        knappingProjects[owner.PlayerUID] = new CompanionKnappingProject(surface, recipe.RecipeId, firstChipAt);
    }

    private int NextKnappingDelay() => 4000 + serverApi!.World.Rand.Next(2001);

    private static bool IsNearVoxelWorkpiece(Entity entity, BlockPos position, double range) =>
        entity.Pos.Dimension == position.dimension
        && entity.Pos.SquareDistanceTo(new Vec3d(position.X + .5, position.InternalY, position.Z + .5)) <= range * range;

    private bool TryGetKnappingSurface(Entity entity, out CompanionKnappingProject? project,
        out BlockEntityKnappingSurface? surface, out (string CompanionId, int Limit, int Used) budget)
    {
        project = null;
        surface = null;
        budget = default;
        if (serverApi == null || !IsKnappingEnabled(entity) || !entity.Alive || !IsTamedFox(entity)
            || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity) || IsCompanionJuvenile(entity)
            || IsFoxAssignedToWorkCart(entity) || HasFoxStorageCargo(entity) || HasFoxCommandedStorageJob(entity)
            || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || !AllowsWellbeingDuty(entity, demanding: true)
            || GetCompanionBlockAccessPlayer(entity) is not IServerPlayer owner || !owner.Entity.Alive
            || !knappingProjects.TryGetValue(owner.PlayerUID, out project)) return false;

        var position = project.Position;
        if (!project.Surface.TryGetTarget(out surface))
        {
            knappingProjects.Remove(owner.PlayerUID);
            return false;
        }

        if (!IsNearVoxelWorkpiece(owner.Entity, position, KnappingOwnerRange)
            || !IsNearVoxelWorkpiece(entity, position, KnappingCompanionRange)
            || !CanPlayerModifyBlock(owner, position)) return false;

        var blocks = serverApi.World.BlockAccessor;
        if (!ReferenceEquals(blocks.GetBlockEntity(position), surface)
            || surface.SelectedRecipe?.RecipeId != project.RecipeId)
        {
            knappingProjects.Remove(owner.PlayerUID);
            return false;
        }

        string companionId = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        if (companionId.Length == 0) return false;
        if (project.ChipsByCompanion.TryGetValue(companionId, out var used))
        {
            budget = (companionId, used.Limit, used.Used);
            return used.Used < used.Limit;
        }

        if (packRepository?.Loaded != true || !packRepository.TryGetRecord(companionId, out var record)
            || record?.OwnerUid != owner.PlayerUID
            || record.Wellbeing is not { HasObservation: true, Version: CompanionWellbeingRules.Version } wellbeing)
            return false;

        budget = (companionId, GetKnappingChipLimit(wellbeing.Value), 0);
        return budget.Limit > 0;
    }

    internal static int GetKnappingChipLimit(float wellbeing) =>
        float.IsFinite(wellbeing) ? (int)((Math.Clamp((double)wellbeing, 20d, 100d) - 20d) / 10d) : 0;

    internal bool TryPlanKnapping(Entity entity, out CompanionKnappingProject? project, out Vec3d? approach)
    {
        approach = null;
        return TryGetKnappingSurface(entity, out project, out var surface, out _)
            && serverApi!.World.ElapsedMilliseconds >= project!.NextChipAt
            && TrySelectKnappingWaste(surface!.Voxels, surface.SelectedRecipe!.Voxels, null, out _, out _)
            && TryGetFoxStorageApproachTarget(entity, project.Position, out approach);
    }

    internal bool CanContinueKnapping(Entity entity, CompanionKnappingProject project) =>
        TryGetKnappingSurface(entity, out var current, out _, out _)
        && ReferenceEquals(project, current) && serverApi!.World.ElapsedMilliseconds >= project.NextChipAt;

    internal bool TryChipKnappingSurface(Entity entity, CompanionKnappingProject project)
    {
        if (!TryGetKnappingSurface(entity, out var current, out var surface, out var budget) || !ReferenceEquals(project, current)
            || serverApi!.World.ElapsedMilliseconds < project.NextChipAt
            || !IsNearVoxelWorkpiece(entity, project.Position, 2.5)
            || !TrySelectKnappingWaste(surface!.Voxels, surface.SelectedRecipe!.Voxels, serverApi.World.Rand,
                out int x, out int z)) return false;

        // Companion strikes never invoke vanilla's connected-waste cleanup or output delivery.
        // Selection and mutation share the server tick with player strikes and other helpers.
        surface.Voxels[x, z] = false;
        project.ChipsByCompanion[budget.CompanionId] = (budget.Limit, budget.Used + 1);
        project.NextChipAt = serverApi.World.ElapsedMilliseconds + NextKnappingDelay();
        surface.RegenMeshAndSelectionBoxes();
        surface.MarkDirty(redrawOnClient: true);

        var pos = project.Position;
        var sound = new AssetLocation(serverApi.World.Rand.Next(2) == 0 ? "game:sounds/player/knap1" : "game:sounds/player/knap2");
        serverApi.World.PlaySoundAt(sound, pos.X + (x + .5) / 16, pos.InternalY, pos.Z + (z + .5) / 16,
            randomizePitch: true, range: 12);
        RecordWellbeingDuty(entity, .1, label: "Helped with knapping");
        return true;
    }

    internal static bool TrySelectKnappingWaste(bool[,] present, bool[,,] pattern, Random? random, out int x, out int z)
    {
        x = z = 0;
        if (pattern.GetLength(0) != present.GetLength(0) || pattern.GetLength(1) != 1
            || pattern.GetLength(2) != present.GetLength(1)) return false;

        int wasteCount = 0;
        bool hasRequiredVoxel = false;
        for (int column = 0; column < present.GetLength(0); column++)
        for (int row = 0; row < present.GetLength(1); row++)
        {
            if (pattern[column, 0, row])
            {
                if (!present[column, row]) return false;
                hasRequiredVoxel = true;
            }
            else if (present[column, row])
            {
                wasteCount++;
                if (random == null || random.Next(wasteCount) == 0)
                {
                    x = column;
                    z = row;
                }
            }
        }

        return hasRequiredVoxel && wasteCount >= 2;
    }
}

[HarmonyPatch(typeof(BlockEntityKnappingSurface), nameof(BlockEntityKnappingSurface.OnReceivedClientPacket))]
internal static class CompanionKnappingRecipeSelectionPatch
{
    private static void Prefix(BlockEntityKnappingSurface __instance, IPlayer player, int packetid, out bool __state)
    {
        __state = player is IServerPlayer && packetid == (int)EnumClayFormingPacket.SelectRecipe
            && __instance.SelectedRecipe == null;
    }

    private static void Postfix(BlockEntityKnappingSurface __instance, IPlayer player, bool __state)
    {
        if (__state && player is IServerPlayer owner)
            owner.Entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>()?.RememberKnappingProject(owner, __instance);
    }
}
