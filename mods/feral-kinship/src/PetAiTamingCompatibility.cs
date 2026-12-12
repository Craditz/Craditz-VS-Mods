using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using PetAI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace FeralKinship;

public sealed class FeralKinshipBunnyFeedingSystem : ModSystem
{
    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

    public override void StartClientSide(ICoreClientAPI api)
    {
        if (api.ModLoader.IsModEnabled("bunnypet"))
        {
            PetAiTamingCompatibility.InstallBunnyFeedingRoute();
        }
    }
}

/// <summary>
/// Applies the player-specific Kinship taming advantage without changing the
/// shared PetAI treat values for ordinary players. Perfect PetAI cookies are
/// allowed to complete a matching kinship bond in one interaction.
/// </summary>
internal static class PetAiTamingCompatibility
{
    private const string HarmonyId = "feralkinship.taming-bonus";
    private static readonly Harmony Harmony = new(HarmonyId);

    public static void Install(ICoreAPI api)
    {
        MethodInfo? method = typeof(EntityBehaviorTameable).GetMethod(
            nameof(EntityBehaviorTameable.OnInteract),
            BindingFlags.Instance | BindingFlags.Public
        );
        MethodInfo? prefix = typeof(PetAiTamingCompatibility).GetMethod(
            nameof(Prefix),
            BindingFlags.Static | BindingFlags.NonPublic
        );
        MethodInfo? postfix = typeof(PetAiTamingCompatibility).GetMethod(
            nameof(Postfix),
            BindingFlags.Static | BindingFlags.NonPublic
        );
        MethodInfo? heldForwardPostfix = typeof(PetAiTamingCompatibility).GetMethod(
            nameof(HeldFoodForwardPostfix),
            BindingFlags.Static | BindingFlags.NonPublic
        );
        MethodInfo? heldForwardPrefix = typeof(PetAiTamingCompatibility).GetMethod(
            nameof(HeldFoodForwardPrefix),
            BindingFlags.Static | BindingFlags.NonPublic
        );

        if (method == null
            || prefix == null
            || postfix == null
            || heldForwardPostfix == null
            || heldForwardPrefix == null)
        {
            api.Logger.Warning(
                "[feralkinship] Could not install the Kinship taming bonus; PetAI's tameable interaction method was not found."
            );
            return;
        }

        try
        {
            bool alreadyInstalled = Harmony.GetPatchInfo(method)?.Prefixes.Any(
                patch => string.Equals(patch.owner, HarmonyId, StringComparison.Ordinal)
            ) == true;
            if (!alreadyInstalled)
            {
                Harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(prefix),
                    postfix: new HarmonyMethod(postfix)
                );
            }

            InstallHeldFoodForwardGuard(heldForwardPrefix, heldForwardPostfix);
            InstallNativeFeedCompatibility();

            api.Logger.Notification(
                "[feralkinship] Installed the optional PetAI Kinship taming bonus."
            );
        }
        catch (Exception exception)
        {
            api.Logger.Warning(
                "[feralkinship] Could not install the Kinship taming bonus: {0}",
                exception.Message
            );
        }
    }

    private sealed class AdjustmentState
    {
        public AdjustmentState(TamingItem item, float originalProgress)
        {
            Item = item;
            OriginalProgress = originalProgress;
        }

        public TamingItem Item { get; }
        public float OriginalProgress { get; }
    }

    private sealed class HeldFoodState
    {
        public HeldFoodState(
            EntityBehaviorTameable tameable,
            ItemSlot slot,
            int stackSize,
            DomesticationLevel domesticationLevel,
            float progress)
        {
            Tameable = tameable;
            Slot = slot;
            StackSize = stackSize;
            DomesticationLevel = domesticationLevel;
            Progress = progress;
        }

        public EntityBehaviorTameable Tameable { get; }
        public ItemSlot Slot { get; }
        public int StackSize { get; }
        public DomesticationLevel DomesticationLevel { get; }
        public float Progress { get; }
    }

    private static bool Prefix(
        EntityBehaviorTameable __instance,
        EntityAgent byEntity,
        ItemSlot itemslot,
        EnumInteractMode mode,
        out AdjustmentState? __state
    )
    {
        __state = null;

        if (mode != EnumInteractMode.Interact
            || byEntity is not EntityPlayer player
            || __instance.entity is not EntityAgent animal
            || !animal.Alive
            || (__instance.DomesticationLevel != DomesticationLevel.WILD
                && __instance.DomesticationLevel != DomesticationLevel.TAMING)
            )
        {
            return true;
        }

        // PetAI's food interaction calls this behavior directly, bypassing
        // the server OnPlayerInteractEntity event. Enforce species and
        // source-domain gates before PetAI can advance domestication.
        if (FeralKinshipSystem.ShouldBlockTamingInteraction(animal, itemslot))
        {
            return false;
        }

        if (!FeralKinshipSystem.IsAcceptedTamingTreat(animal, itemslot)
            || !FeralKinshipSystem.IsMatchingKin(animal, player.Player))
        {
            if (FeralKinshipSystem.IsAcceptedTamingTreat(animal, itemslot))
            {
                FeralKinshipSystem.MarkBabyTamingTarget(animal);
            }
            return true;
        }

        FeralKinshipSystem.MarkBabyTamingTarget(animal);

        if (!string.IsNullOrEmpty(__instance.OwnerId)
            && !string.Equals(__instance.OwnerId, player.PlayerUID, StringComparison.Ordinal))
        {
            return true;
        }

        TamingItem? item = FindTamingItem(__instance, itemslot);
        if (item == null)
        {
            return true;
        }

        float originalProgress = item.Progress;
        if (FeralKinshipSystem.IsPerfectCookie(itemslot))
        {
            // PetAI checks for completion only in its TAMING branch. Moving a
            // wild entity into that branch lets its own conversion code run,
            // preserving ownership and all normal tame-variant transfer.
            if (__instance.DomesticationLevel == DomesticationLevel.WILD)
            {
                __instance.DomesticationLevel = DomesticationLevel.TAMING;
                __instance.OwnerId = player.PlayerUID;
            }

            item.Progress = 1f;
        }
        else
        {
            item.Progress = Math.Min(
                1f,
                originalProgress * FeralKinshipSystem.KinTamingProgressMultiplier
            );
        }

        __state = new AdjustmentState(item, originalProgress);
        return true;
    }

    private static void Postfix(AdjustmentState? __state)
    {
        if (__state != null)
        {
            __state.Item.Progress = __state.OriginalProgress;
        }
    }

    private static void InstallHeldFoodForwardGuard(
        MethodInfo heldForwardPrefix,
        MethodInfo heldForwardPostfix)
    {
        Type? behaviorType = typeof(EntityBehaviorTameable).Assembly.GetType(
            "PetAI.BehaviorConsiderHumanFoodForPetsToo"
        );
        MethodInfo? method = behaviorType?.GetMethod(
            "OnHeldInteractStart",
            BindingFlags.Instance | BindingFlags.Public
        );
        if (method == null)
        {
            return;
        }

        var patchInfo = Harmony.GetPatchInfo(method);
        bool prefixInstalled = patchInfo?.Prefixes.Any(
            patch => string.Equals(patch.owner, HarmonyId, StringComparison.Ordinal)
        ) == true;
        bool postfixInstalled = patchInfo?.Postfixes.Any(
            patch => string.Equals(patch.owner, HarmonyId, StringComparison.Ordinal)
        ) == true;
        if (!prefixInstalled || !postfixInstalled)
        {
            Harmony.Patch(
                method,
                prefix: prefixInstalled ? null : new HarmonyMethod(heldForwardPrefix),
                postfix: postfixInstalled ? null : new HarmonyMethod(heldForwardPostfix)
            );
        }
    }

    private static void InstallNativeFeedCompatibility()
    {
        MethodInfo? method = AccessTools.DeclaredMethod(typeof(EntityBehaviorTameable), "CheckTamingSuccess");
        if (method == null || Harmony.GetPatchInfo(method)?.Prefixes.Any(p => p.owner == HarmonyId) == true)
        {
            return;
        }

        Harmony.Patch(method,
            prefix: new HarmonyMethod(typeof(PetAiTamingCompatibility), nameof(BeforeRaccoonHandFeed)),
            postfix: new HarmonyMethod(typeof(PetAiTamingCompatibility), nameof(SyncSuccessfulFeed)),
            finalizer: new HarmonyMethod(typeof(PetAiTamingCompatibility), nameof(RestoreRaccoonMouth)));
    }

    private static void SyncSuccessfulFeed(EntityBehaviorTameable __instance, ItemSlot __1, bool __result)
    {
        if (__result && __instance.entity.Api.Side == EnumAppSide.Server
            && !FeralKinshipSystem.IsPacificationOnly(__instance.entity.Api))
        {
            // Let the active-slot interaction finish before pushing its final count.
            __instance.entity.World.RegisterCallback(_ => __1.MarkDirty(), 0);
        }
    }

    internal static void InstallBunnyFeedingRoute()
    {
        MethodInfo? method = AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.OnHeldUseStart));
        if (method == null || Harmony.GetPatchInfo(method)?.Prefixes.Any(p => p.owner == HarmonyId) == true)
        {
            return;
        }

        Harmony.Patch(method, prefix: new HarmonyMethod(typeof(PetAiTamingCompatibility), nameof(BeforeBunnyHeldUse)));
    }

    private static bool BeforeBunnyHeldUse(ItemSlot __0, EntityAgent __1, BlockSelection? __2,
        EntitySelection? __3, EnumHandInteract __4, ref EnumHandHandling __6)
    {
        if (__1 is not EntityPlayer player || player.Api.Side != EnumAppSide.Client
            || FeralKinshipSystem.IsPacificationOnly(player.Api)
            || __4 != EnumHandInteract.HeldItemInteract || __2 != null || player.Controls.Sneak
            || __3?.Entity is not EntityAgent target || !target.Alive || target.Code is not { } code
            || (code.Domain != "bunnypet"
                && !(code.Domain == "game" && code.Path.StartsWith("hare-", StringComparison.Ordinal)))
            || player.Pos.Dimension != target.Pos.Dimension || player.Pos.SquareDistanceTo(target.Pos) > 64
            || target.GetBehavior<EntityBehaviorTameable>() is not { } tameable
            || (!string.IsNullOrEmpty(tameable.OwnerId) && tameable.OwnerId != player.PlayerUID)
            || FindTamingItem(tameable, __0) == null)
        {
            return true;
        }

        // Use the native entity click for feeding instead of starting to use the food.
        __6 = EnumHandHandling.NotHandled;
        return false;
    }

    private static void BeforeRaccoonHandFeed(EntityBehaviorTameable __instance, ItemSlot __1, out ItemSlot? __state)
    {
        __state = null;
        if (__instance.entity is not EntityAgent animal
            || animal.Code?.Domain != "game"
            || !animal.Code.Path.StartsWith("raccoon-", StringComparison.Ordinal)
            || animal.LeftHandItemSlot is not ItemSlotMouth { Empty: true } mouth
            || __instance.DomesticationLevel is not (DomesticationLevel.WILD or DomesticationLevel.TAMING)
            || !FeralKinshipSystem.IsAcceptedTamingTreat(animal, __1))
        {
            return;
        }

        // PetAI's ordinary hand-feed transaction consumes the treat directly
        // when there is no mouth slot. Keep the raccoon's honey and berry
        // pickup rules and restore its inventory as soon as the feed returns.
        __state = mouth;
        animal.LeftHandItemSlot = new DummySlot();
    }

    private static void RestoreRaccoonMouth(EntityBehaviorTameable __instance, ItemSlot? __state)
    {
        if (__state != null && __instance.entity is EntityAgent animal)
        {
            animal.LeftHandItemSlot = __state;
        }
    }

    private static void HeldFoodForwardPrefix(
        ItemSlot slot,
        EntityAgent byEntity,
        EntitySelection entitySel,
        out HeldFoodState? __state)
    {
        __state = null;
        Entity? target = entitySel?.Entity;
        if (target is not EntityAgent agent
            || !agent.Alive
            || byEntity is not EntityPlayer
            || target.GetBehavior<EntityBehaviorTameable>() is not EntityBehaviorTameable tameable
            || !FeralKinshipSystem.IsHeldFoodTamingGuardEligible(target, slot))
        {
            return;
        }

        __state = new HeldFoodState(
            tameable,
            slot,
            slot?.Itemstack?.StackSize ?? 0,
            tameable.DomesticationLevel,
            tameable.DomesticationProgress
        );
    }

    private static void HeldFoodForwardPostfix(
        HeldFoodState? __state,
        ref EnumHandling handling)
    {
        if (__state == null)
        {
            return;
        }

        // PetAI's forwarding behavior invokes Tameable.OnInteract and then
        // continues through the held item's normal use path. Only suppress
        // that later path when PetAI actually accepted this guarded treat.
        int remaining = __state.Slot?.Itemstack?.StackSize ?? 0;
        bool consumed = remaining < __state.StackSize
            || __state.Tameable.DomesticationLevel != __state.DomesticationLevel
            || __state.Tameable.DomesticationProgress > __state.Progress;
        if (consumed)
        {
            // PetAI can decrement a stack through TakeOut without marking
            // the server slot dirty. Keep stacks greater than one in sync
            // before suppressing the normal edible-item path.
            HeldFoodState state = __state;
            state.Slot?.MarkDirty();
            handling = EnumHandling.PreventSubsequent;
        }
    }

    private static TamingItem? FindTamingItem(EntityBehaviorTameable tameable, ItemSlot slot)
    {
        string domain = slot?.Itemstack?.Collectible?.Code?.Domain ?? string.Empty;
        string path = slot?.Itemstack?.Collectible?.Code?.Path ?? string.Empty;
        if (string.IsNullOrEmpty(domain) || string.IsNullOrEmpty(path))
        {
            return null;
        }

        return tameable.treatList.Find(item =>
            string.Equals(item.Domain, domain, StringComparison.OrdinalIgnoreCase)
            && (item.Name.EndsWith("*", StringComparison.Ordinal)
                ? path.StartsWith(item.Name[..^1], StringComparison.OrdinalIgnoreCase)
                : string.Equals(item.Name, path, StringComparison.OrdinalIgnoreCase))
        );
    }
}
