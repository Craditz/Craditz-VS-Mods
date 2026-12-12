using System.Text;
using System.Runtime.CompilerServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SqueezeSalve;

public sealed class SalveItem : Item
{
    private const float ApplicationSeconds = 1f;
    private const double RangeSquared = 3.5 * 3.5;
    private readonly ConditionalWeakTable<EntityPlayer, Application> applications = new();
    private ModSystemProgressBar? progressBars;
    private int durationMinutes;

    private sealed record Application(ItemSlot Slot, ItemStack Stack, EntityPlayer Target, IProgressBar? Progress);

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        durationMinutes = Math.Max(1, Attributes?["durationMinutes"].AsInt(3) ?? 3);
        if (api is ICoreClientAPI client) progressBars = client.ModLoader.GetModSystem<ModSystemProgressBar>();
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder description, IWorldAccessor world,
        bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, description, world, withDebugInfo);
        description.AppendLine(Lang.Get("squeezesalve:item-use-info", durationMinutes));
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot) =>
    [
        new() { ActionLangCode = "squeezesalve:apply-self", MouseButton = EnumMouseButton.Right },
        new() { ActionLangCode = "squeezesalve:apply-other", MouseButton = EnumMouseButton.Right, HotKeyCode = "ctrl" }
    ];

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity,
        BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
    {
        if (byEntity is not EntityPlayer player || !player.Alive || slot.Itemstack is not { } stack) return;

        if (applications.TryGetValue(player, out var previous) && !firstEvent)
        {
            if (CanContinue(player, slot, previous)) handling = EnumHandHandling.PreventDefault;
            return;
        }

        EndApplication(player);
        EntityPlayer? target = player.Controls.CtrlKey ? entitySel?.Entity as EntityPlayer : player;
        if (target == null || !CanReach(player, target)) return;

        applications.Add(player, new Application(slot, stack, target, progressBars?.AddProgressbar()));
        handling = EnumHandHandling.PreventDefault;
    }

    public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot,
        EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        if (byEntity is not EntityPlayer player || !applications.TryGetValue(player, out var application)
            || !CanContinue(player, slot, application))
        {
            return false;
        }

        if (application.Progress != null) application.Progress.Progress = Math.Min(1f, secondsUsed / ApplicationSeconds);
        return secondsUsed < ApplicationSeconds;
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot,
        EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        if (byEntity is not EntityPlayer player) return;

        var application = EndApplication(player);
        if (player.World.Side != EnumAppSide.Server || application == null
            || secondsUsed < ApplicationSeconds || !CanContinue(player, slot, application))
        {
            return;
        }

        if (!SalveSystem.TryApply(application.Target, durationMinutes))
        {
            if (player.Player is IServerPlayer applicator)
            {
                applicator.SendMessage(GlobalConstants.GeneralChatGroup,
                    Lang.Get("squeezesalve:longer-active"), EnumChatType.Notification);
            }
            return;
        }
        slot.TakeOut(1);
        slot.MarkDirty();
        player.World.PlaySoundAt(new AssetLocation("game:sounds/player/poultice-applied"), player, null, false, 8);
        if (application.Target.Player is IServerPlayer recipient)
        {
            recipient.SendMessage(GlobalConstants.GeneralChatGroup,
                Lang.Get("squeezesalve:applied", durationMinutes), EnumChatType.Notification);
        }
    }

    public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot,
        EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
    {
        if (byEntity is EntityPlayer player) EndApplication(player);
        return true;
    }

    private Application? EndApplication(EntityPlayer player)
    {
        if (!applications.TryGetValue(player, out var application)) return null;
        applications.Remove(player);
        if (application.Progress != null) progressBars?.RemoveProgressbar(application.Progress);
        return application;
    }

    private static bool CanContinue(EntityPlayer player, ItemSlot slot, Application application) =>
        player.Alive && ReferenceEquals(slot, application.Slot)
        && ReferenceEquals(slot.Itemstack, application.Stack) && CanReach(player, application.Target);

    private static bool CanReach(EntityPlayer user, EntityPlayer target) =>
        target.Alive && user.Pos.Dimension == target.Pos.Dimension
        && user.Pos.XYZ.SquareDistanceTo(target.Pos.XYZ) <= RangeSquared;
}

