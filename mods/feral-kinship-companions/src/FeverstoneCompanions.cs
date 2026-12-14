using System;
using System.Linq;
using Vintagestory.API.Config;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal static partial class FeverstoneCompanions
{
    internal const string Domain = "feverstonewilds";
    internal const string StatusPath = "feralKinshipFeverstoneCompanion";
    internal const string MoveModeKey = "fswCompanionMoveMode";
    private const string NativeNameKey = "fswCompanionName";
    private const string NativeOwnerKey = "fswCompanionOwnerUid";
    internal const string NativeRecoveryMessage = "Use Feverstone Wilds to recover this animal. The Pack Ledger keeps its original body and equipment.";

    private const CompanionCapabilities Capabilities = CompanionCapabilities.Social
        | CompanionCapabilities.Mood | CompanionCapabilities.Talents | CompanionCapabilities.Dens
        | CompanionCapabilities.PackStructures | CompanionCapabilities.Cargo | CompanionCapabilities.PetCommands;

    internal static bool Supports(AssetLocation? code) => code?.Domain == Domain
        && CompanionSpeciesCatalog.TryGetByTameEntityCode(code, out _);

    internal static bool IsJuvenile(AssetLocation? code) => code?.Domain == Domain && JuvenileCodes.Contains(code.Path);

    internal static bool IsManaged(Entity entity) => GetOwner(entity).Length > 0;

    internal static bool IsTamedDirewolf(AssetLocation? code) =>
        code?.Domain == Domain && code.Path is ("tame-direwolf-male" or "tame-direwolf-female" or "tame-direwolf-pup");

    internal static void AddAdultDirewolfTaming(ICoreAPI api, EntityProperties properties)
    {
        if (api.Side != EnumAppSide.Server || !api.ModLoader.IsModEnabled("petai")
            || properties.Code.Domain != Domain || properties.Code.Path is not ("direwolf-male" or "direwolf-female")
            || properties.Server?.BehaviorsAsJsonObj is not { } behaviors
            || behaviors.Any(behavior => behavior["code"].AsString() == "tameable")) return;

        var target = new AssetLocation(Domain, "tame-" + properties.Code.Path);
        if (api.World.GetEntityType(target) == null) return;
        // An empty treat list keeps the adult route specific to PetAI's Magic Bone.
        properties.Server.BehaviorsAsJsonObj = behaviors.Append(JsonObject.FromJson($$"""
            {"code":"tameable","tameEntityCode":"{{target}}","size":"medium","treat":[]}
            """)).ToArray();
    }

    internal static bool IsNativeRecord(FoxPackRecordV2 record) =>
        record.EntityCode?.StartsWith(Domain + ":", StringComparison.Ordinal) == true;

    internal static string GetOwner(Entity entity)
    {
        if (!Supports(entity.Code)) return string.Empty;
        var attributes = entity.WatchedAttributes;
        string owner = attributes.GetString(NativeOwnerKey, string.Empty);
        string vanillaOwner = attributes.GetTreeAttribute("ownedby")?.GetString("uid", string.Empty) ?? string.Empty;
        if (string.IsNullOrEmpty(owner) || (!string.IsNullOrEmpty(vanillaOwner) && vanillaOwner != owner))
            return string.Empty;
        var petAi = attributes.GetTreeAttribute("domesticationstatus");
        if (petAi?.GetString("domesticationLevel") == "DOMESTICATED"
            && petAi.GetString("owner", string.Empty) is { Length: > 0 } petOwner && owner != petOwner)
            return string.Empty;
        return owner;
    }

    internal static void AdoptPetAiDirewolfOwner(Entity entity)
    {
        if (!IsTamedDirewolf(entity.Code) || !entity.Alive || entity.Api is not ICoreServerAPI api) return;
        var attributes = entity.WatchedAttributes;
        if (!string.IsNullOrEmpty(attributes.GetString(NativeOwnerKey))) return;
        var petAi = attributes.GetTreeAttribute("domesticationstatus");
        if (petAi?.GetString("domesticationLevel") != "DOMESTICATED"
            || petAi.GetString("owner") is not { Length: > 0 } owner) return;

        var ownership = attributes.GetTreeAttribute("ownedby") ?? new TreeAttribute();
        if (ownership.GetString("uid") is { Length: > 0 } previousOwner && previousOwner != owner) return;
        string name = api.World.PlayerByUid(owner)?.PlayerName
            ?? ownership.GetString("name") ?? api.PlayerData.GetPlayerDataByUid(owner)?.LastKnownPlayername ?? owner;
        ownership.SetString("uid", owner);
        ownership.SetString("name", name);
        attributes.SetAttribute("ownedby", ownership);
        attributes.MarkPathDirty("ownedby");
        attributes.SetString(NativeOwnerKey, owner);
        attributes.MarkPathDirty(NativeOwnerKey);
        attributes.SetString("fswCompanionOwnerName", name);
        attributes.MarkPathDirty("fswCompanionOwnerName");
    }

    internal static void ClearReleasedPetAiOwner(Entity entity, string owner)
    {
        if (!IsTamedDirewolf(entity.Code)) return;
        var petAi = entity.WatchedAttributes.GetTreeAttribute("domesticationstatus");
        if (petAi?.GetString("owner") != owner) return;
        petAi.RemoveAttribute("owner");
        entity.WatchedAttributes.MarkPathDirty("domesticationstatus");
    }

    internal static ITreeAttribute? GetStatus(Entity entity, bool create)
    {
        var attributes = entity.WatchedAttributes;
        var status = attributes.GetTreeAttribute(StatusPath);
        string owner = GetOwner(entity);
        if (string.IsNullOrEmpty(owner)) return null;
        if (status?.GetString("owner") == owner) return status;
        if (!create || entity.World.Side != EnumAppSide.Server) return null;

        // Gear belongs to the native animal. Companion progression belongs to
        // the player who enrolled it and stays with that owner's ledger entry.
        status = new TreeAttribute();
        status.SetString("owner", owner);
        status.SetString("domesticationLevel", "DOMESTICATED");
        status.SetBool(FeralKinshipCompanionSystem.JuvenileKey, IsJuvenile(entity.Code));
        attributes.SetAttribute(StatusPath, status);
        attributes.MarkPathDirty(StatusPath);
        return status;
    }

    internal static bool IsRiddenOrCarried(Entity entity) =>
        entity.GetInterface<IMountable>()?.Seats?.Any(seat => seat.Passenger != null) == true
        || entity.WatchedAttributes.GetBool("fswGriffonCarried");

    internal static bool MovementUnavailable(Entity entity) =>
        IsRiddenOrCarried(entity) || entity.WatchedAttributes.GetBool("feverstonewilds:isFlying");

    internal static string NativeActivity(Entity entity) => entity.WatchedAttributes.GetInt(MoveModeKey) switch
    {
        0 => CompanionActivityMode.Follow,
        1 => CompanionActivityMode.Rest,
        _ => CompanionActivityMode.AtEase
    };

    internal static void DisableNativeFollow(Entity entity)
    {
        if (entity.WatchedAttributes.GetInt(MoveModeKey) == 2) return;
        // The native behavior also recalls companions from its tick, outside task AI.
        entity.WatchedAttributes.SetInt(MoveModeKey, 2);
        entity.WatchedAttributes.MarkPathDirty(MoveModeKey);
    }

    internal static bool IsDefaultNameTag(Entity entity, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || !string.IsNullOrWhiteSpace(entity.WatchedAttributes.GetString(NativeNameKey))) return false;
        string key = $"{Domain}:item-creature-{entity.Code.Path}";
        if (name == Lang.GetMatching(key)) return true;
        if (IsTamedDirewolf(entity.Code)
            && name == Lang.GetMatching($"{Domain}:item-creature-{entity.Code.Path["tame-".Length..]}")) return true;
        string gender = entity.WatchedAttributes.GetString("fswGriffonGender", "");
        return entity.Code.Path.StartsWith("griffon-", StringComparison.Ordinal)
            && (name is "Tamed Griffon Cub" or "Tamed Juvenile Griffon" or "Tamed Adolescent Griffon"
                or "Griffon Juvenile" or "Griffon Adolescent"
                || entity.Code.Path == "griffon-cub-tamed" && gender is ("male" or "female")
                    && name == Lang.GetMatching($"{key}-{gender}"));
    }

    internal static void WriteNativeName(Entity entity, string name)
    {
        entity.WatchedAttributes.SetString(NativeNameKey, name);
        entity.WatchedAttributes.MarkPathDirty(NativeNameKey);
    }

    internal static bool HasNativeBagSlots(Entity entity)
    {
        if (!Supports(entity.Code)) return false;
        var behaviors = entity.Properties.Server?.BehaviorsAsJsonObj ?? entity.Properties.Client?.BehaviorsAsJsonObj;
        return behaviors?.Where(behavior => behavior["code"].AsString() == "rideableaccessories")
            .SelectMany(behavior => behavior["wearableSlots"].AsArray() ?? Array.Empty<JsonObject>())
            .SelectMany(slot => slot["forCategoryCodes"].AsArray<string>() ?? Array.Empty<string>())
            .Any(category => category?.Contains("bag", StringComparison.OrdinalIgnoreCase) == true) == true;
    }

    private static (int Index, ItemSlot Slot, CollectibleBehaviorHeldBag Bag)[] GetBags(Entity entity)
    {
        var inventory = entity.GetBehavior<EntityBehaviorAttachable>()?.Inventory;
        if (inventory == null) return Array.Empty<(int, ItemSlot, CollectibleBehaviorHeldBag)>();
        return Enumerable.Range(0, inventory.Count)
            .Select(index => (Index: index, Slot: inventory[index],
                Bag: inventory[index].Itemstack?.Collectible.GetCollectibleBehavior<CollectibleBehaviorHeldBag>(true)))
            .Where(entry => entry.Bag != null)
            .Select(entry => (entry.Index, entry.Slot, entry.Bag!)).ToArray();
    }

    internal static bool BagOpen(Entity entity) => GetBags(entity).Any(entry =>
        entry.Bag.getContainerWorkspace(entry.Index, entity)?.WrapperInv?.openedByPlayerGUIds.Any() == true);

    internal static bool HasBag(Entity entity) => GetBags(entity).Length > 0;

    internal static InventoryGeneric? GetCargo(Entity entity)
    {
        var equipment = entity.GetBehavior<EntityBehaviorAttachable>();
        if (equipment == null) return null;
        var slots = GetBags(entity).SelectMany(entry =>
        {
            var workspace = entry.Bag.getOrCreateContainerWorkspace(entry.Index, entity, equipment.storeInv);
            if (workspace.WrapperInv?.openedByPlayerGUIds.Any() != true)
                workspace.TryLoadInv(entry.Slot, entry.Index, entity);
            return workspace.WrapperInv?.ToArray() ?? Array.Empty<ItemSlot>();
        }).ToArray();
        return slots.Length == 0 ? null
            : new InventoryGeneric(slots.Length, "feverstone-companion-cargo-" + entity.EntityId, entity.Api, (index, _) => slots[index]);
    }

    internal static bool OpenNativeBag(Entity entity, EntityPlayer player)
    {
        var equipment = entity.GetBehavior<EntityBehaviorAttachable>();
        var entry = GetBags(entity).FirstOrDefault();
        if (equipment == null || entry.Bag == null) return false;
        entry.Bag.getOrCreateContainerWorkspace(entry.Index, entity, equipment.storeInv)
            .OnInteract(entry.Slot, entry.Index, entity, player, null!);
        return true;
    }
}
