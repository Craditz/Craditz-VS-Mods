#nullable enable

using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

internal static class CompanionPersonalSpace
{
    internal const float MinimumDistance = 10f;
    internal const float ArrivalBuffer = 11.25f;
    internal const float AmbientBuffer = 12.5f;
    internal const float FollowOuterRadius = 14f;
    internal const int Directions = 12;

    internal static IEnumerable<Vec3d> RetreatCandidates(Vec3d origin, Vec3d nearest, int firstDirection)
    {
        double away = Math.Atan2(origin.Z - nearest.Z, origin.X - nearest.X);
        foreach (double radius in new[] { 11.75, 14.0 })
        {
            for (int i = 0; i < Directions; i++)
            {
                int spoke = (firstDirection + i) % Directions;
                int signedStep = (spoke + 1) / 2 * (spoke % 2 == 0 ? -1 : 1);
                double angle = away + signedStep * Math.PI * 2 / Directions;
                double x = Math.Floor(nearest.X + Math.Cos(angle) * radius) + 0.5;
                double z = Math.Floor(nearest.Z + Math.Sin(angle) * radius) + 0.5;
                yield return new Vec3d(x, origin.Y, z);
            }
        }
    }

    internal static bool IsWithin(Vec3d point, Vec3d player, float radius)
        => point.SquareDistanceTo(player) < radius * radius;
}

public partial class FeralKinshipCompanionSystem
{
    private const string GiveRoomSaveKey = "feralkinshipcompanions.give-me-room";
    private const string GiveRoomPlayerKey = "feralKinshipGiveMeRoom";
    private readonly HashSet<string> giveRoomOwners = new(StringComparer.Ordinal);

    internal bool IsGiveRoomEnabled(Entity companion)
        => giveRoomOwners.Contains(GetCompanionOwnerUid(companion));

    internal bool GetClientGiveRoomEnabled()
        => clientApi?.World.Player?.Entity?.WatchedAttributes.GetBool(GiveRoomPlayerKey) == true;

    private void LoadGiveRoomPreferences()
    {
        giveRoomOwners.Clear();
        if (serverApi?.WorldManager.SaveGame.GetData(GiveRoomSaveKey, Array.Empty<string>()) is { } owners)
            giveRoomOwners.UnionWith(owners);
    }

    private void SyncGiveRoomPreference(IServerPlayer player)
    {
        player.Entity?.WatchedAttributes.SetBool(GiveRoomPlayerKey, giveRoomOwners.Contains(player.PlayerUID));
    }

    private bool ToggleGiveRoom(IServerPlayer owner)
    {
        if (serverApi == null) return false;
        bool enabled = giveRoomOwners.Add(owner.PlayerUID);
        if (!enabled) giveRoomOwners.Remove(owner.PlayerUID);
        serverApi.WorldManager.SaveGame.StoreData(GiveRoomSaveKey, new List<string>(giveRoomOwners).ToArray());
        SyncGiveRoomPreference(owner);
        owner.SendMessage(GlobalConstants.GeneralChatGroup,
            CompanionLang.For(owner, enabled ? "notice-give-me-room-enabled" : "notice-give-me-room-disabled"),
            EnumChatType.Notification);
        serverApi.World.PlaySoundAt(CompanionWhistleSound, owner.Entity, null, 1f, 24f, 0.78f);
        return true;
    }

    internal static EntityPlayer? GetRoomPlayer(IPlayer player, int dimension)
    {
        if (player is not IServerPlayer { ConnectionState: EnumClientState.Playing } serverPlayer
            || serverPlayer.WorldData.CurrentGameMode == EnumGameMode.Spectator)
            return null;
        return player.Entity is { Alive: true } entity && entity.Pos.Dimension == dimension ? entity : null;
    }

    internal static bool HasPlayerWithinRoom(Entity companion, Vec3d point, float radius)
    {
        foreach (IPlayer player in companion.World.AllOnlinePlayers)
        {
            if (GetRoomPlayer(player, companion.Pos.Dimension) is { } entity
                && CompanionPersonalSpace.IsWithin(point, entity.Pos.XYZ, radius))
                return true;
        }
        return false;
    }
}
