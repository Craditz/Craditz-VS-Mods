#nullable enable
using System;
using System.Linq;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

// On FotSA aurochs the seat handles the click before the companion journal.
// Skip only the unsaddled owner interaction and let the other behaviors run.
[HarmonyPatch(typeof(EntityBehaviorSeatable), nameof(EntityBehaviorSeatable.OnInteract))]
internal static class CompanionAurochsSeatPatch
{
    private static bool Prefix(EntityBehaviorSeatable __instance, EntityAgent __0, ItemSlot __1, EnumInteractMode __3)
    {
        if (__3 != EnumInteractMode.Interact || __1?.Empty != true || __0 is not EntityPlayer player
            || player.MountedOn != null || player.Controls.CtrlKey || !player.Alive) return true;

        Entity animal = __instance.entity;
        if (animal.Code?.Domain != "tamablesfotsa" || !animal.Alive
            || animal.Code.Path is not ("tame-bovinae-bovinae-adult-female-bosprimigeniusprimigenius-semitamed"
                                     or "tame-bovinae-bovinae-adult-male-bosprimigeniusprimigenius-semitamed")
            || player.EntitySelection?.Entity != animal || player.EntitySelection.SelectionBoxIndex != 2
            || !FeralKinshipCompanionSystem.IsTamedFox(animal)
            || !string.Equals(FeralKinshipCompanionSystem.GetCompanionOwnerUid(animal), player.PlayerUID, StringComparison.Ordinal))
            return true;

        var gear = animal.GetBehavior<EntityBehaviorAttachable>()?.Inventory;
        return gear == null || gear.Any(slot => slot.Itemstack?.ItemAttributes?["isSaddle"].AsBool(false) == true);
    }
}

