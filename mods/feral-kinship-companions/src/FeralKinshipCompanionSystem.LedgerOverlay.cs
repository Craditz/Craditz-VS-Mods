#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

[ProtoContract]
internal sealed class LedgerOverlayRequest
{
    [ProtoMember(1)] public bool ToggleHenbox;
    [ProtoMember(2)] public int X;
    [ProtoMember(3)] public int Y;
    [ProtoMember(4)] public int Z;
    [ProtoMember(5)] public int Dimension;
}

[ProtoContract]
internal sealed class LedgerOverlaySnapshot
{
    [ProtoMember(1)] public List<LedgerOverlayMarker> Markers = new();
}

[ProtoContract]
internal sealed class LedgerOverlayMarker
{
    [ProtoMember(1)] public int X;
    [ProtoMember(2)] public int Y;
    [ProtoMember(3)] public int Z;
    [ProtoMember(4)] public int Dimension;
    [ProtoMember(5)] public int BlockId;
    [ProtoMember(6)] public string Label = string.Empty;
    internal BlockPos Position => new(X, Y, Z, Dimension);
}

public sealed partial class FeralKinshipCompanionSystem
{
    private const string LedgerOverlayChannel = "feralkinshipcompanions:ledger";
    internal const int LedgerOverlayRange = 18;
    internal const int LedgerOverlayMarkerLimit = 48;
    private const int LedgerRefreshMs = 750;
    private readonly Dictionary<string, long> ledgerSnapshotRequests = new();
    private IServerNetworkChannel? ledgerServer;
    private IClientNetworkChannel? ledgerClient;
    private PackLedgerOverlayRenderer? ledgerOverlay;
    private long ledgerTick;
    private long nextLedgerRefresh;
    private long lastLedgerToggleMs = long.MinValue / 2;
    private BlockPos? lastLedgerToggle;
    private bool ledgerHenboxHookLease;

    private void RegisterLedgerOverlay(ICoreAPI api)
    {
        api.Network.RegisterChannel(LedgerOverlayChannel)
            .RegisterMessageType<LedgerOverlayRequest>().RegisterMessageType<LedgerOverlaySnapshot>();
        LedgerHenboxHooks.Acquire();
        ledgerHenboxHookLease = true;
    }

    private void StartLedgerOverlay(ICoreServerAPI api) =>
        ledgerServer = api.Network.GetChannel(LedgerOverlayChannel)
            .SetMessageHandler<LedgerOverlayRequest>(OnLedgerOverlayRequest);

    private void StartLedgerOverlay(ICoreClientAPI api)
    {
        ledgerOverlay = new PackLedgerOverlayRenderer(api);
        ledgerClient = api.Network.GetChannel(LedgerOverlayChannel)
            .SetMessageHandler<LedgerOverlaySnapshot>(OnLedgerOverlaySnapshot);
        api.Event.RegisterRenderer(ledgerOverlay, EnumRenderStage.Ortho, LedgerOverlayChannel);
        ledgerTick = api.Event.RegisterGameTickListener(PollLedgerOverlay, 250);
    }

    private void DisposeLedgerOverlay()
    {
        if (clientApi != null && ledgerOverlay != null)
        {
            clientApi.Event.UnregisterGameTickListener(ledgerTick);
            clientApi.Event.UnregisterRenderer(ledgerOverlay, EnumRenderStage.Ortho);
            ledgerOverlay.Dispose();
            ledgerOverlay = null;
        }
        if (ledgerHenboxHookLease) LedgerHenboxHooks.Release();
        ledgerHenboxHookLease = false;
    }

    internal static bool HoldingPackLedger(IPlayer? player) =>
        player?.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible is ItemFeralKinshipPackLedger;

    private void PollLedgerOverlay(float _)
    {
        if (clientApi == null || ledgerClient?.Connected != true || !HoldingPackLedger(clientApi.World.Player))
        {
            ledgerOverlay?.Clear();
            nextLedgerRefresh = 0;
            return;
        }
        long now = clientApi.ElapsedMilliseconds;
        if (now < nextLedgerRefresh) return;
        nextLedgerRefresh = now + LedgerRefreshMs;
        ledgerClient.SendPacket(new LedgerOverlayRequest());
    }

    private void OnLedgerOverlaySnapshot(LedgerOverlaySnapshot snapshot) =>
        clientApi?.Event.EnqueueMainThreadTask(() =>
        {
            if (HoldingPackLedger(clientApi?.World.Player)) ledgerOverlay?.Apply(snapshot);
        }, LedgerOverlayChannel);

    internal void RequestLedgerEggToggle(BlockPos pos)
    {
        if (clientApi == null || ledgerClient?.Connected != true) return;
        long now = clientApi.ElapsedMilliseconds;
        // The game can try the block or the held tool first. One physical click
        // may never mark the box and immediately clear it again.
        if (now - lastLedgerToggleMs < 175 && lastLedgerToggle?.Equals(pos) == true) return;
        lastLedgerToggleMs = now;
        lastLedgerToggle = pos.Copy();
        ledgerClient.SendPacket(new LedgerOverlayRequest
        {
            ToggleHenbox = true, X = pos.X, Y = pos.Y, Z = pos.Z, Dimension = pos.dimension
        });
    }

    private void OnLedgerOverlayRequest(IServerPlayer player, LedgerOverlayRequest request)
    {
        if (serverApi == null || packRepository?.Loaded != true || ledgerServer == null
            || player.ConnectionState != EnumClientState.Playing || !player.Entity.Alive || !HoldingPackLedger(player)) return;
        if (request.ToggleHenbox)
        {
            if (!player.Entity.Controls.Sneak || request.Dimension != player.Entity.Pos.Dimension) return;
            var pos = new BlockPos(request.X, request.Y, request.Z, request.Dimension);
            TextCommandResult result = ToggleEggCollectionBox(player, pos);
            player.SendMessage(GlobalConstants.GeneralChatGroup, result.StatusMessage, EnumChatType.Notification);
            if (result.Status != EnumCommandStatus.Success) return;
        }
        long now = serverApi.World.ElapsedMilliseconds;
        if (!request.ToggleHenbox && ledgerSnapshotRequests.TryGetValue(player.PlayerUID, out long due) && now < due) return;
        ledgerSnapshotRequests[player.PlayerUID] = now + 500;
        ledgerServer.SendPacket(BuildLedgerOverlaySnapshot(player), player);
    }

    private LedgerOverlaySnapshot BuildLedgerOverlaySnapshot(IServerPlayer player)
    {
        var snapshot = new LedgerOverlaySnapshot();
        if (serverApi == null || packRepository?.Loaded != true) return snapshot;
        BlockPos origin = player.Entity.Pos.AsBlockPos;
        foreach (BlockEntity entity in NearbyLedgerBlockEntities(origin)
                     .OrderBy(entity => player.Entity.Pos.SquareDistanceTo(entity.Pos.ToVec3d().Add(.5, .5, .5))))
        {
            BlockPos pos = entity.Pos;
            var block = serverApi.World.BlockAccessor.GetBlock(pos);
            if (block.Id == 0) continue;
            var record = packRepository.GetAmenity(pos);
            string? label = null;
            if (entity is BlockEntityHenBox && entity.GetBehavior<CompanionEggCollectionBehavior>() is { } eggs)
                label = CompanionLang.For(player, eggs.OwnerUid.Length > 0 ? "ledger-overlay-henbox-on" : "ledger-overlay-henbox-off");
            else if (entity is BlockEntityTrough trough && CompanionTroughCare.Supported(trough) && IsAccessibleTroughFootprint(player, pos))
            {
                var care = CompanionTroughCare.Get(trough);
                label = CompanionLang.For(player, care == null ? "ledger-overlay-trough-feed"
                    : packRepository.SamePack(care.OwnerUid, player.PlayerUID) ? "ledger-overlay-trough-ready" : "ledger-overlay-trough");
            }
            else if (record is { Kind: "storage" or "storage-target" } && IsStorageRoutingEnabled(record)
                && packRepository.SamePack(record.OwnerUid, player.PlayerUID)
                && FoxStorageRouting.IsSupportedStorageTarget(block, entity))
                label = record.StorageAdvancedMode ? CompanionLang.For(player, "ledger-overlay-advanced")
                    : CompanionLang.For(player, "ledger-overlay-storage", FoxStorageRouting.GetDisplayName(GetEffectiveStorageRoutingMask(record)));

            if (label == null || serverApi.World.Claims.TestAccess(player, pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) continue;
            snapshot.Markers.Add(new LedgerOverlayMarker
            {
                X = pos.X, Y = pos.Y, Z = pos.Z, Dimension = pos.dimension, BlockId = block.Id, Label = label
            });
            if (snapshot.Markers.Count >= LedgerOverlayMarkerLimit) break;
        }
        return snapshot;
    }

    private IEnumerable<BlockEntity> NearbyLedgerBlockEntities(BlockPos center)
    {
        var blocks = serverApi!.World.BlockAccessor;
        const int radius = LedgerOverlayRange, size = GlobalConstants.ChunkSize;
        int minX = Math.Max(0, center.X - radius) / size, maxX = Math.Min(blocks.MapSizeX - 1, center.X + radius) / size;
        int minY = Math.Max(0, center.Y - radius) / size, maxY = Math.Min(blocks.MapSizeY - 1, center.Y + radius) / size;
        int minZ = Math.Max(0, center.Z - radius) / size, maxZ = Math.Min(blocks.MapSizeZ - 1, center.Z + radius) / size;
        var probe = new BlockPos(center.dimension);
        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            probe.Set(x * size, y * size, z * size);
            if (blocks.GetChunkAtBlockPos(probe)?.BlockEntities is not { } entities) continue;
            foreach (BlockEntity entity in entities.Values)
            {
                BlockPos pos = entity.Pos;
                if (pos.dimension == center.dimension && pos.DistanceSqTo(center.X, center.InternalY, center.Z) <= radius * radius)
                    yield return entity;
            }
        }
    }
}

internal static class LedgerHenboxHooks
{
    private const string Owner = "feralkinshipcompanions.ledger-henbox";
    private static readonly object gate = new();
    private static int leases;

    internal static void Acquire()
    {
        lock (gate)
        {
            if (leases == 0)
                new Harmony(Owner).Patch(AccessTools.Method(typeof(BlockEntityHenBox), nameof(BlockEntityHenBox.OnInteract)),
                    prefix: new HarmonyMethod(typeof(LedgerHenboxHooks), nameof(OnInteract)));
            leases++;
        }
    }

    internal static void Release()
    {
        lock (gate)
            if (--leases == 0) new Harmony(Owner).UnpatchAll(Owner);
    }

    private static bool OnInteract(BlockEntityHenBox __instance, IWorldAccessor world, IPlayer byPlayer,
        BlockSelection blockSel, ref bool __result)
    {
        if (!byPlayer.Entity.Controls.Sneak || !FeralKinshipCompanionSystem.HoldingPackLedger(byPlayer)
            || __instance.GetBehavior<CompanionEggCollectionBehavior>() == null || blockSel?.Position == null) return true;
        // Skip the native egg withdrawal on both sides. Only the mod request
        // mutates the marker, after the usual reach, claim and owner checks.
        if (world.Side == EnumAppSide.Client)
            world.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>()?.RequestLedgerEggToggle(blockSel.Position);
        __result = true;
        return false;
    }
}
