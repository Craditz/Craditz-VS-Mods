using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Animalica.Canids;

[ProtoContract]
public sealed class FoxAction
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public bool IsDrop { get; set; }
}

public sealed class FoxActionSystem : ModSystem
{
    private const string Channel = "animalicafoxwolfhyena:actions";
    private ICoreServerAPI server = null!;
    private ICoreClientAPI client = null!;
    private IServerNetworkChannel network = null!;
    private readonly Dictionary<string, (IInventory inventory, Action<int> handler)> groundSlots = new();
    private readonly Dictionary<long, long> stopCallbacks = new();

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        network = api.Network.RegisterChannel(Channel).RegisterMessageType<FoxAction>();
        api.Event.PlayerNowPlaying += WatchGround;
        api.Event.PlayerLeave += ForgetGround;
    }

    private void WatchGround(IServerPlayer player)
    {
        ForgetGround(player);
        var inventory = player.InventoryManager.GetOwnInventory("ground");
        if (inventory == null) return;
        // The ground inventory spawns the transferred stack before raising SlotModified.
        void Dropped(int slot) { if (slot == 0) SendDrop(player); }
        inventory.SlotModified += Dropped;
        groundSlots[player.PlayerUID] = (inventory, Dropped);
    }

    private void ForgetGround(IServerPlayer player)
    {
        if (groundSlots.Remove(player.PlayerUID, out var entry))
            entry.inventory.SlotModified -= entry.handler;
    }

    private static bool IsFox(EntityPlayer? player) =>
        player?.WatchedAttributes.GetString("skinModel") == "feralfox:feralfox";

    private void SendDrop(IServerPlayer player)
    {
        if (!IsFox(player.Entity)) return;
        var nearby = server.World.GetPlayersAround(player.Entity.Pos.XYZ, 96, 96)
            .OfType<IServerPlayer>().ToArray();
        network.SendPacket(new FoxAction { EntityId = player.Entity.EntityId, IsDrop = true }, nearby);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        api.Network.RegisterChannel(Channel).RegisterMessageType<FoxAction>().SetMessageHandler<FoxAction>(Play);
    }

    private void Play(FoxAction action)
    {
        if (!action.IsDrop || client.World.GetEntityById(action.EntityId) is not EntityPlayer player || !IsFox(player)) return;
        const string code = "drop";
        var manager = player.AnimManager;
        var clip = player.TpAnimManager?.Animator?.GetAnimationState(code)?.Animation;
        if (clip == null) return;
        long key = action.EntityId;
        if (stopCallbacks.Remove(key, out long prior)) client.Event.UnregisterCallback(prior);
        manager.ResetAnimation(code);
        manager.StartAnimation(new AnimationMetaData {
            Code = code, Animation = code, ClientSide = true, AnimationSpeed = 1,
            Weight = 12, BlendMode = EnumAnimationBlendMode.Average, EaseInSpeed = 30, EaseOutSpeed = 14
        }.Init());
        stopCallbacks[key] = client.Event.RegisterCallback(_ => {
            stopCallbacks.Remove(key);
            manager.StopAnimation(code);
        }, (int)Math.Ceiling(1000 * (clip.QuantityFrames - 1) / 30d));
    }

    public override void Dispose()
    {
        if (server != null)
        {
            server.Event.PlayerNowPlaying -= WatchGround;
            server.Event.PlayerLeave -= ForgetGround;
            foreach (var entry in groundSlots.Values) entry.inventory.SlotModified -= entry.handler;
            groundSlots.Clear();
        }
        if (client != null)
            foreach (long callback in stopCallbacks.Values) client.Event.UnregisterCallback(callback);
        stopCallbacks.Clear();
        base.Dispose();
    }
}
