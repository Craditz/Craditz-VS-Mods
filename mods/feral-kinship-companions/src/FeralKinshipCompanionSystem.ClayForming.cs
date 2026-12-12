#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal sealed class CompanionClayProject(BlockEntityClayForm form, int recipeId)
{
    internal BlockPos Position { get; } = form.Pos.Copy();
    internal WeakReference<BlockEntityClayForm> Form { get; } = new(form);
    internal int RecipeId { get; } = recipeId;
}

internal sealed record CompanionClayJob(CompanionClayProject Project, BlockPos Source, int Slot,
    Vec3d SourceApproach, Vec3d FormApproach);

public sealed partial class FeralKinshipCompanionSystem
{
    private const string ClayCarryKey = "feralKinshipClayCarry";
    private const int ClayLumpVoxels = 25;
    private const int ClayFormSize = 16;
    private const int ClayMinimumWellbeing = 75;
    private static readonly MethodInfo? RefreshClayForm = AccessTools.Method(typeof(BlockEntityClayForm), "RegenMeshForNextLayer");
    private readonly Dictionary<string, CompanionClayProject> clayProjects = new(StringComparer.Ordinal);

    private static bool IsClayFormingEnabled(Entity entity) =>
        GetDomesticationStatus(entity)?.GetBool(CompanionDuty.OptionKey(CompanionDuty.ClayForming)) == true;

    internal void RememberClayProject(IServerPlayer owner, BlockEntityClayForm form)
    {
        if (serverApi == null || RefreshClayForm == null || form.GetType() != typeof(BlockEntityClayForm)
            || form.BaseMaterial is not { } clay || form.SelectedRecipe is not { Ingredient: { } ingredient } recipe
            || !ingredient.SatisfiesAsIngredient(clay) || !IsNearVoxelWorkpiece(owner.Entity, form.Pos, 5)
            || !CanPlayerModifyBlock(owner, form.Pos)) return;

        clayProjects[owner.PlayerUID] = new CompanionClayProject(form, recipe.RecipeId);
    }

    private bool TryGetClayProject(Entity entity, out CompanionClayProject? project, out BlockEntityClayForm? form)
    {
        project = null;
        form = null;
        if (serverApi == null || !IsClayFormingEnabled(entity) || !entity.Alive || !IsTamedFox(entity)
            || IsFoxIncapacitated(entity) || IsFoxAwayFromWorld(entity) || IsCompanionJuvenile(entity)
            || IsFoxAssignedToWorkCart(entity) || HasFoxCommandedStorageJob(entity) || IsCompanionOwnerOffline(entity)
            || GetCompanionActivityMode(entity) != CompanionActivityMode.AtEase
            || GetCompanionBlockAccessPlayer(entity) is not IServerPlayer owner || !owner.Entity.Alive
            || !clayProjects.TryGetValue(owner.PlayerUID, out project)) return false;

        if (!project.Form.TryGetTarget(out form)
            || !ReferenceEquals(serverApi.World.BlockAccessor.GetBlockEntity(project.Position), form)
            || form.SelectedRecipe?.RecipeId != project.RecipeId)
        {
            clayProjects.Remove(owner.PlayerUID);
            return false;
        }

        if (!form.CanWorkCurrent || !IsNearVoxelWorkpiece(owner.Entity, project.Position, 5)
            || !CanPlayerModifyBlock(owner, project.Position) || !AllowsWellbeingDuty(entity, demanding: true)) return false;

        string id = GetDomesticationStatus(entity)?.GetString(FoxIdKey, string.Empty) ?? string.Empty;
        return packRepository?.Loaded == true && packRepository.TryGetRecord(id, out var record)
            && record?.OwnerUid == owner.PlayerUID
            && record.Wellbeing is { HasObservation: true, Version: CompanionWellbeingRules.Version } wellbeing
            && float.IsFinite(wellbeing.Value) && wellbeing.Value >= ClayMinimumWellbeing;
    }

    internal bool TryPlanClayForming(Entity entity, out CompanionClayJob? job)
    {
        job = null;
        if (HasFoxStorageCargo(entity) || !TryGetClayProject(entity, out var project, out var form)
            || !HasFullClayBatch(form!.Voxels, form.SelectedRecipe.Voxels)
            || !IsNearVoxelWorkpiece(entity, project!.Position, 12)
            || !TryGetFoxStorageApproachTarget(entity, project.Position, out var workApproach)
            || workApproach == null) return false;

        double bestDistance = double.MaxValue;
        foreach (var record in packRepository!.GetAmenitiesForOwner(GetCompanionOwnerUid(entity)))
        {
            var source = new BlockPos(record.X, record.Y, record.Z, record.Dimension);
            if (!TryGetDutySupply(entity, source, out var container)
                || !TryGetFoxStorageApproachTarget(entity, source, out var sourceApproach)
                || sourceApproach == null) continue;

            double distance = entity.Pos.SquareDistanceTo(sourceApproach) + sourceApproach.SquareDistanceTo(workApproach);
            if (distance >= bestDistance) continue;
            for (int index = 0; index < container!.Inventory.Count; index++)
            {
                var slot = container.Inventory[index];
                if (slot?.Itemstack is not { } stack || !CompanionFertilizer.SupportedSourceSlot(slot)
                    || !MatchesFormClay(stack, form) || !StorageRoutingAccepts(record, stack)) continue;
                bestDistance = distance;
                job = new CompanionClayJob(project, source, index, sourceApproach, workApproach);
                break;
            }
        }
        return job != null;
    }

    internal bool CanContinueClayForming(Entity entity, CompanionClayJob job) =>
        TryGetClayProject(entity, out var project, out _) && ReferenceEquals(project, job.Project);

    internal bool TryTakeClayLump(Entity entity, CompanionClayJob job)
    {
        if (HasFoxStorageCargo(entity) || entity.Pos.SquareDistanceTo(job.SourceApproach) > 4
            || !TryGetClayProject(entity, out var project, out var form) || !ReferenceEquals(project, job.Project)
            || !HasFullClayBatch(form!.Voxels, form.SelectedRecipe.Voxels)
            || !TryGetDutySupply(entity, job.Source, out var source) || job.Slot >= source!.Inventory.Count) return false;

        var slot = source.Inventory[job.Slot];
        if (slot?.Itemstack is not { } stack || !CompanionFertilizer.SupportedSourceSlot(slot) || !MatchesFormClay(stack, form)
            || !StorageRoutingAccepts(packRepository!.GetAmenity(job.Source)!, stack)) return false;

        // Detach the real lump and establish cargo before notifying the container.
        ItemStack carried;
        if (stack.StackSize == 1)
        {
            carried = stack;
            slot.Itemstack = null;
        }
        else carried = slot.TakeOut(1);
        entity.WatchedAttributes.SetItemstack(FoxStorageCarryKey, carried);
        entity.WatchedAttributes.SetBool(ClayCarryKey, true);
        entity.WatchedAttributes.SetBool(FoxStorageCommandedCarryKey, false);
        SetFoxStorageReturnSource(entity, job.Source);
        entity.WatchedAttributes.MarkPathDirty(FoxStorageCarryKey);
        entity.WatchedAttributes.MarkPathDirty(ClayCarryKey);
        try
        {
            slot.MarkDirty();
            (source as BlockEntity)?.MarkDirty();
        }
        catch (Exception error)
        {
            serverApi!.Logger.Warning("[FeralKinshipCompanions] Clay pickup notification failed: {0}", error);
        }
        return true;
    }

    internal bool TryPlaceClayLump(Entity entity, CompanionClayJob job)
    {
        var attributes = entity.WatchedAttributes;
        var carried = attributes.GetItemstack(FoxStorageCarryKey);
        if (!attributes.GetBool(ClayCarryKey) || carried?.StackSize != 1
            || !IsNearVoxelWorkpiece(entity, job.Project.Position, 2.5)
            || !TryGetClayProject(entity, out var project, out var form) || !ReferenceEquals(project, job.Project)
            || !MatchesFormClay(carried, form!) || !HasFullClayBatch(form!.Voxels, form.SelectedRecipe.Voxels)) return false;

        // The server rechecks the live mask immediately before both sides of the transfer.
        // The carried lump pays for the batch directly, leaving vanilla's voxel balance intact.
        AddClayBatch(form.Voxels, form.SelectedRecipe.Voxels);
        attributes.SetItemstack(FoxStorageCarryKey, null);
        attributes.RemoveAttribute(ClayCarryKey);
        ClearFoxStorageReturnSource(entity);
        attributes.MarkPathDirty(FoxStorageCarryKey);
        attributes.MarkPathDirty(ClayCarryKey);
        RefreshClayForm!.Invoke(form, null);
        form.MarkDirty(redrawOnClient: true);
        serverApi!.World.PlaySoundAt(new AssetLocation("game:sounds/player/clayform.ogg"), form.Pos, 0, range: 8);
        RecordWellbeingDuty(entity, .25, label: "Helped with clay forming");
        return true;
    }

    internal bool TryReturnClayLump(Entity entity, CompanionClayJob job) =>
        entity.WatchedAttributes.GetBool(ClayCarryKey)
        && entity.Pos.SquareDistanceTo(job.SourceApproach) <= 4
        && TryReturnFoxStorageCargoToSource(entity);

    private static bool MatchesFormClay(ItemStack? stack, BlockEntityClayForm form) =>
        stack is { StackSize: > 0, Collectible: ItemClay } && form.BaseMaterial?.Collectible?.Code == stack.Collectible.Code;

    internal static bool HasFullClayBatch(bool[,,] voxels, bool[,,] recipe)
    {
        for (int axis = 0; axis < 3; axis++)
            if (voxels.GetLength(axis) != ClayFormSize || recipe.GetLength(axis) != ClayFormSize) return false;
        int missing = 0;
        for (int y = 0; y < ClayFormSize; y++)
        for (int x = 0; x < ClayFormSize; x++)
        for (int z = 0; z < ClayFormSize; z++)
            if (recipe[x, y, z] && !voxels[x, y, z] && ++missing > ClayLumpVoxels) return true;
        return false;
    }

    private static void AddClayBatch(bool[,,] voxels, bool[,,] recipe)
    {
        int added = 0;
        for (int y = 0; y < ClayFormSize; y++)
        for (int x = 0; x < ClayFormSize; x++)
        for (int z = 0; z < ClayFormSize; z++)
        {
            if (!recipe[x, y, z] || voxels[x, y, z]) continue;
            voxels[x, y, z] = true;
            if (++added == ClayLumpVoxels) return;
        }
    }
}

[HarmonyPatch(typeof(BlockEntityClayForm), nameof(BlockEntityClayForm.OnReceivedClientPacket))]
internal static class CompanionClayRecipeSelectionPatch
{
    private static void Prefix(BlockEntityClayForm __instance, IPlayer player, int packetid, out bool __state) =>
        __state = player is IServerPlayer && packetid == (int)EnumClayFormingPacket.SelectRecipe
            && __instance.SelectedRecipe == null;

    private static void Postfix(BlockEntityClayForm __instance, IPlayer player, bool __state)
    {
        if (__state && player is IServerPlayer owner)
            owner.Entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>()?.RememberClayProject(owner, __instance);
    }
}
