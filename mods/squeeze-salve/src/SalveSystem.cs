using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace SqueezeSalve;

public sealed class SalveSystem : ModSystem
{
    internal const string DeadlineAttribute = "squeezesalveDeadline";

    private readonly CollisionTester clearance = new();
    private Harmony? harmony;
    private ICoreServerAPI? server;
    private long expiryListener;

    public override void Start(ICoreAPI api)
    {
        api.RegisterItemClass("SqueezeSalveItem", typeof(SalveItem));
        harmony = new Harmony("squeezesalve.physics");
        try
        {
            harmony.PatchAll(typeof(SalveSystem).Assembly);
        }
        catch
        {
            harmony.UnpatchAll(harmony.Id);
            throw;
        }
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        expiryListener = api.Event.RegisterGameTickListener(CheckExpired, 250);
        api.Event.PlayerDeath += OnDeath;
    }

    internal static bool IsApplied(EntityPlayer player) =>
        player.Alive && player.WatchedAttributes.GetLong(DeadlineAttribute) > 0;

    internal static bool TryApply(EntityPlayer player, int durationMinutes)
    {
        long expires = Now() + durationMinutes * 60_000L;
        if (player.WatchedAttributes.GetLong(DeadlineAttribute) > expires) return false;

        player.WatchedAttributes.SetLong(DeadlineAttribute, expires);
        return true;
    }

    private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private void CheckExpired(float dt)
    {
        long now = Now();
        foreach (IPlayer player in server!.World.AllOnlinePlayers)
        {
            EntityPlayer? entity = player.Entity;
            if (entity?.CollisionBox == null) continue;

            long deadline = entity.WatchedAttributes.GetLong(DeadlineAttribute);
            if (deadline <= 0 || deadline > now) continue;

            // Keep the reduced box available until the player can resume their normal movement bounds.
            if (entity.Alive && clearance.IsColliding(
                    entity.World.BlockAccessor, RestorationBounds(entity), entity.Pos.XYZ, false))
            {
                continue;
            }

            entity.WatchedAttributes.SetLong(DeadlineAttribute, 0);
        }
    }

    private static Cuboidf RestorationBounds(EntityPlayer player)
    {
        Cuboidf current = player.CollisionBox;
        // Model libraries can update the configured width on both sides while the
        // server's live player box still has the vanilla footprint.
        float width = player.Properties.CollisionBoxSize.X;
        if (!(width > current.XSize || width > current.ZSize)) return current;

        var bounds = current.Clone();
        float expandX = Math.Max(0f, width - current.XSize) * 0.5f;
        float expandZ = Math.Max(0f, width - current.ZSize) * 0.5f;
        bounds.X1 -= expandX;
        bounds.X2 += expandX;
        bounds.Z1 -= expandZ;
        bounds.Z2 += expandZ;
        return bounds;
    }

    private static void OnDeath(IServerPlayer player, DamageSource source) =>
        player.Entity?.WatchedAttributes.SetLong(DeadlineAttribute, 0);

    public override void Dispose()
    {
        if (server != null)
        {
            server.Event.UnregisterGameTickListener(expiryListener);
            server.Event.PlayerDeath -= OnDeath;
        }

        harmony?.UnpatchAll(harmony.Id);
        base.Dispose();
    }
}


