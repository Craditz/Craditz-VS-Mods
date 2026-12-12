#nullable enable

using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

/// <summary>Give nearby players room between jobs. Directed tasks can always interrupt this walk.</summary>
public sealed class AiTaskFeralKinshipGiveRoom : AiTaskBase
{
    private readonly CompanionNavigation navigation;
    private FeralKinshipCompanionSystem? system;
    private Vec3d? target;
    private long nextCheckAtMs;
    private long endsAtMs;
    private int nextDirection;
    private bool ended;

    public AiTaskFeralKinshipGiveRoom(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        navigation = new CompanionNavigation(entity, pathTraverser);
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now < nextCheckAtMs) return false;
        nextCheckAtMs = now + 450;
        if (!CanYield()) return false;

        Vec3d origin = entity.Pos.XYZ;
        IPlayer[] players = entity.World.AllOnlinePlayers;
        Vec3d? nearest = null;
        double best = CompanionPersonalSpace.MinimumDistance * CompanionPersonalSpace.MinimumDistance;
        foreach (IPlayer player in players)
        {
            if (FeralKinshipCompanionSystem.GetRoomPlayer(player, entity.Pos.Dimension) is not { } nearby)
                continue;
            Vec3d point = nearby.Pos.XYZ;
            double distance = origin.SquareDistanceTo(point);
            if (distance >= best) continue;
            best = distance;
            nearest = point;
        }

        if (nearest == null)
        {
            nextDirection = 0;
            return false;
        }

        target = null;
        int dimension = entity.Pos.Dimension;
        foreach (Vec3d candidate in CompanionPersonalSpace.RetreatCandidates(origin, nearest, nextDirection))
        {
            // Also leave room for the approach radius, and try a near level
            // above or below if blocks or uneven ground fill the original level.
            if (!ClearsPlayers(candidate, players, dimension)) continue;
            for (int step = 0; step <= 2; step++)
            {
                Vec3d position = candidate.AddCopy(0, step == 1 ? 1 : step == 2 ? -1 : 0, 0);
                if (!ClearsPlayers(position, players, dimension)
                    || entity.World.BlockAccessor.GetChunkAtBlockPos(position.AsBlockPos) == null
                    || !navigation.IsSafeStandingPosition(position))
                    continue;
                target = position;
                return true;
            }
        }
        nextCheckAtMs = now + 1500;
        return false;
    }

    public override void StartExecute()
    {
        base.StartExecute();
        ended = false;
        endsAtMs = entity.World.ElapsedMilliseconds + 10000;
        if (target == null || !navigation.Start(target, 0.025f, 0.45f, OnArrived, OnFailed,
                950, CompanionNavigationTargetKind.Position, 1, exactTargetOnly: true))
            OnFailed();
    }

    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (ended || !CanYield() || target == null) return false;
        long now = entity.World.ElapsedMilliseconds;
        if (now >= endsAtMs)
        {
            OnFailed();
            return false;
        }
        if (now >= nextCheckAtMs)
        {
            nextCheckAtMs = now + 350;
            if (!FeralKinshipCompanionSystem.HasPlayerWithinRoom(entity, entity.Pos.XYZ, CompanionPersonalSpace.ArrivalBuffer))
                return false;
            if (FeralKinshipCompanionSystem.HasPlayerWithinRoom(entity, target, CompanionPersonalSpace.MinimumDistance + 0.5f))
            {
                OnFailed();
                return false;
            }
        }
        navigation.Tick();
        return !ended && navigation.IsRunning;
    }

    public override void FinishExecute(bool cancelled)
    {
        navigation.Cancel();
        target = null;
        base.FinishExecute(cancelled);
    }

    private bool CanYield()
    {
        system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
        return system.IsGiveRoomEnabled(entity)
            && entity.MountedOn == null && !entity.Swimming && !entity.FeetInLiquid
            && !FeralKinshipCompanionSystem.IsCompanionTransportBusy(entity)
            && !FeralKinshipCompanionSystem.IsWhistleHoldActive(entity)
            && !FeralKinshipCompanionSystem.IsExpeditionDeparturePending(entity)
            && FeralKinshipCompanionSystem.CanRunCompanionCommandTask(entity)
            && !FeralKinshipCompanionSystem.ShouldPauseAmbientCompanionAi(entity, this);
    }

    private static bool ClearsPlayers(Vec3d point, IPlayer[] players, int dimension)
    {
        foreach (IPlayer player in players)
        {
            if (FeralKinshipCompanionSystem.GetRoomPlayer(player, dimension) is { } nearby
                && CompanionPersonalSpace.IsWithin(point, nearby.Pos.XYZ, CompanionPersonalSpace.ArrivalBuffer))
                return false;
        }
        return true;
    }

    private void OnArrived()
    {
        ended = true;
        nextDirection = 0;
    }

    private void OnFailed()
    {
        if (ended) return;
        ended = true;
        nextDirection = (nextDirection + 1) % CompanionPersonalSpace.Directions;
        nextCheckAtMs = entity.World.ElapsedMilliseconds + 900;
    }
}
