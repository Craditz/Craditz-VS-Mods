using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

internal static class FeverstoneCompanionHooks
{
    private const string BehaviorType = "FeverstoneWilds.Commands.FSWildsBehavior";
    private const int CommandPacketId = 8610;

    internal static void Install(Harmony harmony, ICoreServerAPI api)
    {
        if (!api.ModLoader.IsModEnabled(FeverstoneCompanions.Domain)) return;
        var behavior = AccessTools.TypeByName(BehaviorType);
        if (behavior == null) return;
        var copy = AccessTools.Method(behavior, "CopyState", new[] { typeof(Entity), typeof(Entity) });
        if (copy != null)
            harmony.Patch(copy, postfix: new HarmonyMethod(typeof(FeverstoneCompanionHooks), nameof(CopyGrowth)));
        else api.Logger.Warning("[Companions] Feverstone native growth hook was unavailable.");
        var release = AccessTools.DeclaredMethod(behavior, "TryReleaseOwnership", new[] { typeof(string) });
        if (release != null)
            harmony.Patch(release, postfix: new HarmonyMethod(typeof(FeverstoneCompanionHooks), nameof(ClearReleasedOwner)));
        // Use the Companion task filter for admitted animals. Feverstone's
        // filter recognizes task names and otherwise blocks Companion combat.
        PatchPrefix(harmony, api, behavior, "ShouldAllowTask", nameof(UseCompanionTaskFilter));
        PatchPrefix(harmony, api, behavior, nameof(EntityBehavior.OnReceivedClientPacket), nameof(HandleNativeCommand));
        PatchPrefix(harmony, api, behavior, nameof(EntityBehavior.OnInteract), nameof(BlockClaimedCrouchOnServer));
    }

    internal static void InstallClient(Harmony harmony, ICoreClientAPI api)
    {
        if (!api.ModLoader.IsModEnabled(FeverstoneCompanions.Domain)) return;
        var behavior = AccessTools.TypeByName(BehaviorType);
        if (behavior == null) return;
        PatchPrefix(harmony, api, behavior, nameof(EntityBehavior.OnInteract), nameof(RouteClaimedInteraction));
        PatchPrefix(harmony, api, behavior, nameof(EntityBehavior.GetInfoText), nameof(ShowNativeControlInfo));
    }

    private static void PatchPrefix(Harmony harmony, ICoreAPI api, System.Type behavior, string method, string prefix)
    {
        var target = AccessTools.DeclaredMethod(behavior, method);
        if (target != null) harmony.Patch(target, prefix: new HarmonyMethod(typeof(FeverstoneCompanionHooks), prefix));
        else api.Logger.Warning("[Companions] Feverstone hook was unavailable: {0}", method);
    }

    private static void CopyGrowth(Entity __0, Entity __1)
    {
        if (!FeverstoneCompanions.IsJuvenile(__0.Code)) return;
        Entity next = __1;
        __0.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>()
            .TryPrepareCompanionAdult(__0, ref next, feverstoneGrowth: true);
    }

    private static void ClearReleasedOwner(EntityBehavior __instance, string ownerUid, bool __result)
    {
        if (__result) FeverstoneCompanions.ClearReleasedPetAiOwner(__instance.entity, ownerUid);
    }

    private static bool UseCompanionTaskFilter(EntityBehavior __instance, ref bool __result)
    {
        if (!FeverstoneCompanions.IsManaged(__instance.entity)) return true;
        __result = true;
        return false;
    }

    private static bool HandleNativeCommand(EntityBehavior __instance, int packetid, byte[] data, ref EnumHandling handled)
    {
        if (packetid != CommandPacketId || data == null || data.Length == 0
            || data[0] is 41 or 50 or 51 || !FeverstoneCompanions.IsManaged(__instance.entity)) return true;
        handled = EnumHandling.PreventSubsequent;
        return false;
    }

    private static bool RouteClaimedInteraction(EntityBehavior __instance, EntityAgent byEntity, ItemSlot itemslot,
        EnumInteractMode mode, ref EnumHandling handled)
    {
        if (__instance.entity.Api.Side != EnumAppSide.Client || byEntity is not EntityPlayer player
            || !IsClaimedCrouch(__instance.entity, player, itemslot, mode)) return true;
        // At the native command hook, the seat and equipment behaviors have
        // not claimed the click yet. Plain clicks still reach those behaviors.
        if (handled == EnumHandling.PassThrough
            && __instance.entity.GetBehavior<EntityBehaviorFeralKinshipFoxSocial>()?.TryOpenFeverstoneJournal(player) == true)
            handled = EnumHandling.PreventSubsequent;
        return false;
    }

    private static bool BlockClaimedCrouchOnServer(EntityBehavior __instance, EntityAgent byEntity, ItemSlot itemslot,
        EnumInteractMode mode, ref EnumHandling handled)
    {
        if (__instance.entity.Api.Side != EnumAppSide.Server
            || !IsClaimedCrouch(__instance.entity, byEntity, itemslot, mode)) return true;
        handled = EnumHandling.PreventSubsequent;
        return false;
    }

    private static bool IsClaimedCrouch(Entity target, EntityAgent byEntity, ItemSlot? slot, EnumInteractMode mode) =>
        mode == EnumInteractMode.Interact && !byEntity.Controls.CtrlKey
        && (byEntity.Controls.ShiftKey || byEntity.Controls.Sneak)
        && slot?.Empty != false && FeverstoneCompanions.IsManaged(target);

    private static bool ShowNativeControlInfo(EntityBehavior __instance) =>
        !FeverstoneCompanions.IsManaged(__instance.entity);
}
