using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

public sealed partial class EntityBehaviorFeralKinshipFoxSocial
{
    private static readonly WorldInteraction[] feverstoneJournalHelp =
    {
        new()
        {
            ActionLangCode = "feralkinshipcompanions:interact-feverstone-journal",
            MouseButton = EnumMouseButton.Right,
            RequireFreeHand = true
        }
    };
    private static readonly WorldInteraction[] feverstoneCrouchJournalHelp =
    {
        new()
        {
            ActionLangCode = "feralkinshipcompanions:interact-feverstone-journal",
            HotKeyCode = "sneak",
            MouseButton = EnumMouseButton.Right,
            RequireFreeHand = true
        }
    };

    public override WorldInteraction[]? GetInteractionHelp(
        IClientWorldAccessor world, EntitySelection selection, IClientPlayer player, ref EnumHandling handled)
    {
        if (FeverstoneCompanions.Supports(entity.Code)
            && IsFeverstoneJournalAvailable(selection, player.Entity)
            && GetSystem().CanOpenFoxSocialGui(entity))
        {
            return CanTargetFeverstoneJournal(selection, player.Entity) ? feverstoneJournalHelp : feverstoneCrouchJournalHelp;
        }
        return base.GetInteractionHelp(world, selection, player, ref handled);
    }

    private bool IsFeverstoneJournalAvailable(EntitySelection? selection, EntityPlayer player) =>
        selection?.Entity == entity && player.MountedOn == null && entity.Alive
            && !FeralKinshipCompanionSystem.IsFoxIncapacitated(entity)
            && !FeverstoneCompanions.MovementUnavailable(entity);

    internal bool TryOpenFeverstoneJournal(EntityPlayer player) =>
        CanTargetFeverstoneJournal(player.EntitySelection, player) && GetSystem().TryOpenFoxSocialGui(entity);

    private bool CanTargetFeverstoneJournal(EntitySelection? selection, EntityPlayer player)
    {
        if (selection == null || !IsFeverstoneJournalAvailable(selection, player)) return false;

        // A crouched empty-hand click opens the journal from anywhere the
        // earlier equipment and mount behaviors leave available.
        if (player.Controls.ShiftKey || player.Controls.Sneak) return true;
        var boxes = entity.GetBehavior<EntityBehaviorSelectionBoxes>();
        int index = selection.SelectionBoxIndex - 1;
        return boxes == null
            ? selection.SelectionBoxIndex == 0 && entity.GetInterface<IMountable>() == null
            : index >= 0 && index < boxes.selectionBoxes.Length
                && boxes.selectionBoxes[index].AttachPoint.Code == "HeadAP";
    }

    private readonly HashSet<IAiTask> feverstoneTasks = new();
    private AiTaskManager? feverstoneTaskManager;
    private string feverstoneRegisteredOwner = string.Empty;

    private void InstallFeverstoneTasks()
    {
        if (entity is not EntityAgent agent
            || !FeralKinshipCompanionSystem.TryGetCompanionSpecies(entity, out var profile)
            || entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager is not AiTaskManager manager
            || ReferenceEquals(manager, feverstoneTaskManager) && feverstoneTasks.All(manager.AllTasks.Contains)) return;
        if (feverstoneTaskManager != null) feverstoneTaskManager.OnShouldExecuteTask -= AllowFeverstoneTask;
        feverstoneTaskManager = manager;
        manager.OnShouldExecuteTask += AllowFeverstoneTask;
        foreach (IAiTask task in feverstoneTasks) manager.AllTasks.Remove(task);
        feverstoneTasks.Clear();
        var config = BuildCompanionAiConfig(entity, profile);
        foreach (JsonObject taskConfig in config["aitasks"].AsArray() ?? Array.Empty<JsonObject>())
        {
            string? code = taskConfig["code"].AsString();
            if (code is not ("feralkinshipcommandreturnhome" or "feralkinshipcommandrest"
                or "feralkinshipcommandrestapproach" or "feralkinshipbackpackdelivery"
                or "feralkinshipfetchdroppeditem" or "feralkinshipfollowmaster" or "feralkinshipfollowidle"
                or "feralkinshipcombatapproach" or "feralkinshippetmeleeattack"
                or "wander" or "idle" or "lookaround")) continue;
            if (AiTaskRegistry.TaskTypes.TryGetValue(code, out Type? type)
                && Activator.CreateInstance(type, agent, taskConfig, config) is IAiTask task)
            {
                feverstoneTasks.Add(task);
                manager.AddTask(task);
            }
        }
    }

    private bool AllowFeverstoneTask(IAiTask task)
    {
        if (!FeverstoneCompanions.IsManaged(entity)) return !feverstoneTasks.Contains(task);
        if (FeralKinshipCompanionSystem.IsFoxIncapacitated(entity)) return false;
        if (entity.WatchedAttributes.GetBool("feverstonewilds:isFlying"))
            return task.GetType().Name == "AiTaskFlightWander" && !FeverstoneCompanions.IsRiddenOrCarried(entity);
        if (FeverstoneCompanions.MovementUnavailable(entity)
            || FeverstoneCompanions.BagOpen(entity)
            || FeralKinshipCompanionSystem.IsWhistleHoldActive(entity)) return false;
        if (!feverstoneTasks.Contains(task))
        {
            // These native tasks feed the animal, keep it out of water, follow
            // an attached lead, or lay eggs. Companion orders control ground movement.
            if (task.GetType().Name is "AiTaskGetOutOfWater" or "AiTaskFollowLeadHolder") return true;
            return FeralKinshipCompanionSystem.GetCompanionActivityMode(entity) == CompanionActivityMode.AtEase
                && !FeralKinshipCompanionSystem.IsBackpackDeliveryActive(entity)
                && task.GetType().Name is ("AiTaskSeekFoodAndEat" or "AiTaskUseInventory"
                    or "AiTaskSeekBlockAndLay" or "AiTaskGriffonSeekNestAndLay" or "AiTaskFswNesting");
        }
        if (!FeralKinshipCompanionSystem.CanRunCompanionCommandTask(entity)) return false;
        return task.GetType().Name is not ("AiTaskWander" or "AiTaskIdle" or "AiTaskLookAround")
            || FeralKinshipCompanionSystem.GetCompanionActivityMode(entity) == CompanionActivityMode.AtEase
                && !FeralKinshipCompanionSystem.IsBackpackDeliveryActive(entity);
    }

    private void TickFeverstoneCompanion(float elapsed)
    {
        FeverstoneCompanions.AdoptPetAiDirewolfOwner(entity);
        string owner = FeverstoneCompanions.GetOwner(entity);
        if (owner != feverstoneRegisteredOwner)
        {
            if (feverstoneRegisteredOwner.Length > 0)
                GetSystem().UnregisterLoadedFox(entity, "Feverstone ownership changed");
            feverstoneRegisteredOwner = owner;
            if (owner.Length > 0)
            {
                FeverstoneCompanions.GetStatus(entity, create: true);
                GetSystem().RegisterLoadedFox(entity);
            }
        }
        if (owner.Length == 0) return;
        InstallFeverstoneTasks();
        if (feverstoneTaskManager is { } manager && !FeverstoneCompanions.IsRiddenOrCarried(entity))
        {
            for (int slot = 0; slot < manager.ActiveTasksBySlot.Length; slot++)
                if (manager.ActiveTasksBySlot[slot] is { } task && !AllowFeverstoneTask(task))
                    manager.StopTask(slot);
        }
        if (FeverstoneCompanions.MovementUnavailable(entity) || FeverstoneCompanions.BagOpen(entity)) return;
        serverTickAccumulator += elapsed;
        if (serverTickAccumulator < 1f) return;
        float tick = serverTickAccumulator;
        serverTickAccumulator = 0f;
        GetSystem().UpdateFox(entity, tick);
    }
}
