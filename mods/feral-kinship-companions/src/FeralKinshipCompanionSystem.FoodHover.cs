#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

internal enum FoodHoverState
{
    None,
    Accepted,
    Rejected,
    Full,
    Dining
}

[ProtoContract]
internal sealed class FoodHoverRequest
{
    [ProtoMember(1)] public long Generation;
    [ProtoMember(2)] public long EntityId;
    [ProtoMember(3)] public int X;
    [ProtoMember(4)] public int Y;
    [ProtoMember(5)] public int Z;
    [ProtoMember(6)] public int Dimension;
    [ProtoMember(7)] public int ItemId;
    [ProtoMember(8)] public EnumItemClass ItemClass;
}

[ProtoContract]
internal sealed class FoodHoverReply
{
    [ProtoMember(1)] public long Generation;
    [ProtoMember(2)] public FoodHoverState State;
    [ProtoMember(3)] public string Label = string.Empty;
    [ProtoMember(4)] public string Details = string.Empty;
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string FoodHoverChannel = "feralkinshipcompanions:foodhover";
    private readonly Dictionary<string, long> foodHoverDue = new();
    private IServerNetworkChannel? foodHoverServer;
    private FoodHoverRenderer? foodHoverRenderer;

    private static void RegisterFoodHover(ICoreAPI api) => api.Network.RegisterChannel(FoodHoverChannel)
        .RegisterMessageType<FoodHoverRequest>().RegisterMessageType<FoodHoverReply>();

    private void StartFoodHover(ICoreServerAPI api)
    {
        foodHoverServer = api.Network.GetChannel(FoodHoverChannel)
            .SetMessageHandler<FoodHoverRequest>(OnFoodHoverRequest);
        api.Event.PlayerDisconnect += player => foodHoverDue.Remove(player.PlayerUID);
    }

    private void StartFoodHover(ICoreClientAPI api) =>
        foodHoverRenderer = new FoodHoverRenderer(api, api.Network.GetChannel(FoodHoverChannel));

    private void OnFoodHoverRequest(IServerPlayer player, FoodHoverRequest request)
    {
        if (serverApi == null || foodHoverServer == null || packRepository?.Loaded != true
            || player.ConnectionState != EnumClientState.Playing || !player.Entity.Alive) return;

        long now = serverApi.World.ElapsedMilliseconds;
        if (foodHoverDue.TryGetValue(player.PlayerUID, out long due) && now < due) return;
        foodHoverDue[player.PlayerUID] = now + (request.EntityId == 0 ? 500 : 180);

        FoodHoverReply reply = new() { Generation = request.Generation };
        if (FoodSystemEnabled && request.Dimension == player.Entity.Pos.Dimension)
        {
            if (request.EntityId != 0)
            {
                reply.State = GetFeedingHint(player, request);
            }
            else
            {
                var pos = new BlockPos(request.X, request.Y, request.Z, request.Dimension);
                if (GetDiningForecast(player, pos) is { } dining)
                {
                    reply.State = FoodHoverState.Dining;
                    reply.Label = dining.Summary;
                    reply.Details = dining.Details;
                }
            }
        }
        foodHoverServer.SendPacket(reply, player);
    }

    private FoodHoverState GetFeedingHint(IServerPlayer player, FoodHoverRequest request)
    {
        ItemStack? held = player.InventoryManager.ActiveHotbarSlot?.Itemstack;
        if (held == null || held.Id != request.ItemId || held.Class != request.ItemClass
            || !loadedFoxes.TryGetValue(request.EntityId, out Entity? animal)
            || !animal.Alive || !IsTamedFox(animal) || !IsOwner(animal, player.PlayerUID)
            || IsFoxIncapacitated(animal) || IsFoxAwayFromWorld(animal)
            || animal.Pos.Dimension != request.Dimension || animal.Pos.SquareDistanceTo(player.Entity.Pos) > 64d)
            return FoodHoverState.None;

        if (IsCompanionFoodAccepted(animal, held))
            return IsCompanionFullForHandFeed(animal) ? FoodHoverState.Full : FoodHoverState.Accepted;

        var food = held.Collectible;
        var code = food.Code;
        return food.GetNutritionProperties(animal.World, held, animal) != null
            || food.GetCollectibleInterface<ICreatureDietFoodTags>()?.GetFoodTags(held)?.Length > 0
            || food.Attributes?["foodTags"].Exists == true
            || CompanionFoodCompatibility.GetTags(code, null) != null
            || CompanionOptionalFoodCatalog.MeatCodes.Contains(code.ToString())
            || CompanionOptionalFoodCatalog.UnsafeCodes.Contains(code.ToString())
            || CompanionFishFoodCatalog.Codes.Contains(code.ToString())
            || CompanionProviderFoodPolicy.ExactFoodCodes.Values.Any(foods => foods.Contains(code.ToString(), StringComparer.OrdinalIgnoreCase))
            || (code.Domain == "petai" && (code.Path is "petcookie-meat-perfect" or "petcookie-veggie-perfect"))
            ? FoodHoverState.Rejected : FoodHoverState.None;
    }

}

internal sealed class FoodHoverRenderer : IRenderer
{
    private readonly ICoreClientAPI api;
    private readonly IClientNetworkChannel channel;
    private readonly long tick;
    private HoverTarget wanted;
    private FoodHoverReply? reply;
    private long generation;
    private long nextPoll;
    private long validUntil;
    private LoadedTexture? texture;
    private string lastLabel = string.Empty;
    private FoodHoverState lastState;
    private int themeRevision = -1;

    private readonly record struct HoverTarget(long EntityId, int X, int Y, int Z, int Dim, int ItemId, EnumItemClass ItemClass, bool Dining = false);

    internal FoodHoverRenderer(ICoreClientAPI api, IClientNetworkChannel channel)
    {
        this.api = api;
        this.channel = channel.SetMessageHandler<FoodHoverReply>(packet => api.Event.EnqueueMainThreadTask(() =>
        {
            if (packet.Generation != generation) return;
            reply = packet;
            validUntil = api.ElapsedMilliseconds + 1900;
        }, "companion-food-hover"));
        tick = api.Event.RegisterGameTickListener(Poll, 100);
        api.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "companion-food-hover");
    }

    public double RenderOrder => 0.57;
    public int RenderRange => 8;

    private HoverTarget CurrentTarget()
    {
        var player = api.World.Player;
        if (api.HideGuis || !api.Input.MouseGrabbed || player?.Entity is not { Alive: true } body) return default;
        if (player.CurrentEntitySelection?.Entity is { Alive: true } animal
            && !body.Controls.Sneak && player.InventoryManager.ActiveHotbarSlot?.Itemstack is { } held
            && FeralKinshipCompanionSystem.IsTamedFox(animal)
            && FeralKinshipCompanionSystem.GetCompanionOwnerUid(animal) == player.PlayerUID)
            return new HoverTarget(animal.EntityId, 0, 0, 0, animal.Pos.Dimension, held.Id, held.Class);

        BlockPos? pos = player.CurrentBlockSelection?.Position;
        return pos != null && api.World.BlockAccessor.GetBlock(pos) is BlockFeralKinshipDiningBoard
            ? new HoverTarget(0, pos.X, pos.Y, pos.Z, pos.dimension, 0, default, Dining: true) : default;
    }

    private void Poll(float _)
    {
        HoverTarget target = CurrentTarget();
        if (target != wanted)
        {
            wanted = target;
            generation++;
            reply = null;
            nextPoll = 0;
        }

        long now = api.ElapsedMilliseconds;
        if (target == default || !channel.Connected || now < nextPoll) return;
        nextPoll = now + (target.Dining ? 850 : 300);
        channel.SendPacket(new FoodHoverRequest
        {
            Generation = generation, EntityId = target.EntityId, X = target.X, Y = target.Y, Z = target.Z,
            Dimension = target.Dim, ItemId = target.ItemId, ItemClass = target.ItemClass
        });
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        if (stage != EnumRenderStage.Ortho || !channel.Connected
            || reply is not { State: not FoodHoverState.None } hint
            || api.ElapsedMilliseconds > validUntil || wanted != CurrentTarget()) return;

        string label = hint.State == FoodHoverState.Dining && api.World.Player.Entity.Controls.Sneak
            && hint.Details.Length > 0 ? hint.Details : hint.Label;
        if (texture == null || hint.State != lastState || label != lastLabel || FoxGuiTheme.ThemeRevision != themeRevision)
        {
            texture?.Dispose();
            var color = hint.State switch
            {
                FoodHoverState.Accepted => FoxGuiTheme.Success,
                FoodHoverState.Rejected => FoxGuiTheme.Danger,
                FoodHoverState.Full => FoxGuiTheme.Warning,
                _ => FoxGuiTheme.Text
            };
            string text = hint.State switch
            {
                FoodHoverState.Accepted => CompanionLang.Get("food-hint-accepted"),
                FoodHoverState.Rejected => CompanionLang.Get("food-hint-rejected"),
                FoodHoverState.Full => CompanionLang.Get("food-hint-full"),
                _ => label
            };
            texture = CompanionHudLabel.Create(api, text, hint.State == FoodHoverState.Dining ? 475 : 360, color);
            lastState = hint.State;
            lastLabel = label;
            themeRevision = FoxGuiTheme.ThemeRevision;
        }

        float scale = Math.Min(1f, Math.Min(Math.Max(1, api.Render.FrameWidth - 16) / (float)texture.Width,
            Math.Max(1, api.Render.FrameHeight - 16) / (float)texture.Height));
        float width = texture.Width * scale, height = texture.Height * scale;
        float x = Math.Max(0, Math.Min(api.Render.FrameWidth / 2f + 20, api.Render.FrameWidth - width));
        float y = Math.Max(0, Math.Min(api.Render.FrameHeight / 2f + 15, api.Render.FrameHeight - height));
        api.Render.Render2DTexture(texture.TextureId, x, y, width, height, 102f);
    }

    public void Dispose()
    {
        api.Event.UnregisterGameTickListener(tick);
        api.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
        texture?.Dispose();
    }
}
