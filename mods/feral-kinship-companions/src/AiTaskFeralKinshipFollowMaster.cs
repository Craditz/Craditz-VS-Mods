#nullable enable

using System;
using System.Threading;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

/// <summary>
/// Kinship-owned owner following. The selected distance is a ring with
/// hysteresis, so the companion does not constantly start and stop at one
/// exact number.
/// </summary>
public sealed class AiTaskFeralKinshipFollowMaster : AiTaskBase
{
    private const int PathSearchDepth = 4000;
    private const int RouteRefreshIntervalMs = 750;
    private const int RouteReplanDelayMs = 100;
    private const int RetryIntervalMs = 1500;
    private const int PathSearchTimeoutMs = 10000;
    private const float PathfinderGoalRadius = 0.6f;
    private const double ArrivalVerticalTolerance = 1.5d;
    private const double RouteReplanDistanceSquared = 4d * 4d;
    private const double ExtremeCatchUpDistanceSquared = 64d * 64d;
    private const double FailedRouteCatchUpDistanceSquared = 16d * 16d;

    private readonly float moveSpeed;
    private Entity? owner;
    private float innerRadius;
    private float outerRadius;
    private bool stopped;
    private long nextRouteRefreshAtMs;
    private long nextAttemptAtMs;
    private double plannedOwnerX;
    private double plannedOwnerY;
    private double plannedOwnerZ;
    private int consecutiveFailures;
    private long pathSearchStartedAtMs;
    private int pathAttemptGeneration;
    private FeralKinshipCompanionSystem? system;
    private PendingFollowRoute? replacementRoute;
    private CompanionNavigation? doorNavigation;
    private long nextDoorApproachAtMs;
    private bool openedDoorNeedsRoute;

    private sealed record PendingFollowRoute(PathfinderTask Search, Vec3d Target, long StartedAtMs);

    public AiTaskFeralKinshipFollowMaster(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        moveSpeed = taskConfig["movespeed"].AsFloat(0.045f);
    }

    public override bool ShouldExecute()
    {
        if (entity.World.ElapsedMilliseconds < nextAttemptAtMs
            || !FeralKinshipCompanionSystem.CanRunCompanionCommandTask(entity)
            || FeralKinshipCompanionSystem.GetCompanionActivityMode(entity) != CompanionActivityMode.Follow)
        {
            return false;
        }

        owner = ResolveOwner();
        if (owner?.Alive != true || owner.Pos.Dimension != entity.Pos.Dimension)
        {
            owner = null;
            return false;
        }

        UpdateFollowRing();
        double distanceSquared = entity.Pos.SquareDistanceTo(owner.Pos);
        if (distanceSquared > ExtremeCatchUpDistanceSquared
            || (consecutiveFailures >= 3 && distanceSquared > FailedRouteCatchUpDistanceSquared))
        {
            system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
            if (system.TryTeleportCompanionToCommandHome(entity, owner.Pos.XYZ))
            {
                consecutiveFailures = 0;
                owner = null;
                return false;
            }
        }
        return !IsInsideFollowRing(owner, outerRadius);
    }

    public override void StartExecute()
    {
        base.StartExecute();
        stopped = false;
        replacementRoute = null;
        openedDoorNeedsRoute = false;
        nextDoorApproachAtMs = 0;
        int generation = ++pathAttemptGeneration;
        pathSearchStartedAtMs = entity.World.ElapsedMilliseconds;
        nextRouteRefreshAtMs = entity.World.ElapsedMilliseconds + RouteRefreshIntervalMs;
        if (owner != null)
        {
            plannedOwnerX = owner.Pos.X;
            plannedOwnerY = owner.Pos.Y;
            plannedOwnerZ = owner.Pos.Z;
        }
        if (owner == null || !pathTraverser.NavigateTo_Async(
                owner.Pos.XYZ,
                moveSpeed,
                PathfinderGoalRadius,
                () => Stop(generation),
                () => StopAndRetry(generation),
                () => StopAndRetry(generation),
                PathSearchDepth,
                1,
                EnumAICreatureType.LandCreature))
        {
            StopAndRetry(generation);
        }
    }

    // The task manager skips ContinueExecute while CanContinueExecute is false
    // without releasing the running-task slot. Keep this task updateable while
    // an asynchronous path search is pending so a failed/hung search can time out.
    public override bool CanContinueExecute() => true;

    public override bool ContinueExecute(float dt)
    {
        if (stopped
            || FeralKinshipCompanionSystem.GetCompanionActivityMode(entity) != CompanionActivityMode.Follow)
        {
            return false;
        }

        if (!ReferenceEquals(owner, ResolveOwner()))
            return false;

        UpdateFollowRing();
        if (owner != null && IsInsideFollowRing(owner, innerRadius))
        {
            consecutiveFailures = 0;
            return false;
        }

        long now = entity.World.ElapsedMilliseconds;
        if (owner?.Alive == true && owner.Pos.Dimension == entity.Pos.Dimension && TryOpenDoorAhead(now))
            openedDoorNeedsRoute = !pathTraverser.Active;
        if (!pathTraverser.Ready)
        {
            if (now - pathSearchStartedAtMs >= PathSearchTimeoutMs)
            {
                StopAndRetry(pathAttemptGeneration);
                return false;
            }

            return true;
        }

        owner = ResolveOwner();
        if (owner?.Alive != true || owner.Pos.Dimension != entity.Pos.Dimension)
        {
            return false;
        }

        if (IsInsideFollowRing(owner, innerRadius))
        {
            consecutiveFailures = 0;
            return false;
        }

        if (entity.Pos.SquareDistanceTo(owner.Pos) > ExtremeCatchUpDistanceSquared)
        {
            system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
            if (system.TryTeleportCompanionToCommandHome(entity, owner.Pos.XYZ))
            {
                consecutiveFailures = 0;
                return false;
            }
        }

        if (openedDoorNeedsRoute && replacementRoute == null && pathTraverser is WaypointsTraverser doorWaypoints)
        {
            openedDoorNeedsRoute = false;
            QueueReplacementRoute(doorWaypoints, owner, now);
        }

        if (replacementRoute != null)
        {
            UpdateReplacementRoute(now);
        }

        if (!pathTraverser.Active && replacementRoute == null)
        {
            StopAndRetry(pathAttemptGeneration);
            return false;
        }

        if (replacementRoute == null && now >= nextRouteRefreshAtMs)
        {
            nextRouteRefreshAtMs = now + RouteRefreshIntervalMs;
            double ownerMoveX = owner.Pos.X - plannedOwnerX;
            double ownerMoveY = owner.Pos.Y - plannedOwnerY;
            double ownerMoveZ = owner.Pos.Z - plannedOwnerZ;
            if (ownerMoveX * ownerMoveX + ownerMoveY * ownerMoveY + ownerMoveZ * ownerMoveZ
                > RouteReplanDistanceSquared)
            {
                if (pathTraverser is not WaypointsTraverser waypoints
                    || !QueueReplacementRoute(waypoints, owner, now))
                {
                    // Keep the legacy restart for traversers without a separate search.
                    stopped = true;
                    nextAttemptAtMs = now + RouteReplanDelayMs;
                    return false;
                }
            }
            else
            {
                pathTraverser.CurrentTarget?.Set(owner.Pos.X, owner.Pos.Y, owner.Pos.Z);
            }
        }
        return pathTraverser.Active || replacementRoute != null;
    }

    private bool QueueReplacementRoute(WaypointsTraverser traverser, Entity target, long now)
    {
        var pathfinding = entity.Api.ModLoader.GetModSystem<PathfindingAsync>();
        if (pathfinding == null) return false;

        BlockPos start = entity.Pos.AsBlockPos;
        if (entity.World.BlockAccessor.IsNotTraversable(start))
        {
            nextRouteRefreshAtMs = now + RetryIntervalMs;
            return true;
        }

        // NavigateTo_Async manages a pending job on the live traverser and
        // suspends its movement. Submit a separate vanilla job instead.
        var search = traverser.PreparePathfinderTask(start, target.Pos.AsBlockPos,
            0, PathSearchDepth, 1, EnumAICreatureType.LandCreature);
        replacementRoute = new(search, target.Pos.XYZ, now);
        pathfinding.EnqueuePathfinderTask(search);
        return true;
    }

    private void UpdateReplacementRoute(long now)
    {
        PendingFollowRoute pending = replacementRoute!;
        bool finished = Volatile.Read(ref pending.Search.Finished);
        if (!finished && now - pending.StartedAtMs < PathSearchTimeoutMs) return;

        replacementRoute = null;
        if (!finished || now - pending.StartedAtMs >= PathSearchTimeoutMs || !InstallReplacementRoute(pending))
        {
            nextRouteRefreshAtMs = now + RetryIntervalMs;
        }
    }

    private bool InstallReplacementRoute(PendingFollowRoute pending)
    {
        if (pathTraverser is not WaypointsTraverser traverser
            || owner == null
            || owner.Pos.XYZ.SquareDistanceTo(pending.Target) > RouteReplanDistanceSquared
            || !FeralKinshipCompanionSystem.CanRunCompanionCommandTask(entity)
            || pending.Search.waypoints is not { } waypoints)
        {
            return false;
        }

        // The companion may have advanced during the search. Only join the
        // new route at a block it currently occupies, never across intervening terrain.
        BlockPos current = entity.Pos.AsBlockPos;
        if (current != pending.Search.startBlockPos)
        {
            int join = waypoints.FindIndex(point => (int)point.X == current.X
                && (int)point.Y == current.InternalY && (int)point.Z == current.Z);
            if (join < 0) return false;
            waypoints.RemoveRange(0, join);
        }

        plannedOwnerX = pending.Target.X;
        plannedOwnerY = pending.Target.Y;
        plannedOwnerZ = pending.Target.Z;
        waypoints.Add(pending.Target);
        int generation = ++pathAttemptGeneration;
        traverser.FollowRoute(waypoints, moveSpeed, PathfinderGoalRadius,
            () => Stop(generation), () => StopAndRetry(generation));
        return true;
    }

    public override void FinishExecute(bool cancelled)
    {
        pathAttemptGeneration++;
        replacementRoute = null;
        pathTraverser.Stop();
        owner = null;
        base.FinishExecute(cancelled);
    }

    private Entity? ResolveOwner()
    {
        string ownerUid = FeralKinshipCompanionSystem.GetCompanionFollowPlayerUid(entity);
        return string.IsNullOrWhiteSpace(ownerUid) ? null : entity.World.PlayerByUid(ownerUid)?.Entity;
    }

    private void UpdateFollowRing()
    {
        CompanionFollowDistance.GetRing(FeralKinshipCompanionSystem.GetCompanionFollowDistance(entity),
            out innerRadius, out outerRadius);
        system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
        if (system.IsGiveRoomEnabled(entity))
        {
            innerRadius = Math.Max(innerRadius, CompanionPersonalSpace.ArrivalBuffer);
            outerRadius = Math.Max(outerRadius, CompanionPersonalSpace.FollowOuterRadius);
        }
    }

    private bool IsInsideFollowRing(Entity target, float radius)
    {
        if (Math.Abs(entity.Pos.Y - target.Pos.Y) > ArrivalVerticalTolerance)
        {
            return false;
        }

        double deltaX = entity.Pos.X - target.Pos.X;
        double deltaZ = entity.Pos.Z - target.Pos.Z;
        return deltaX * deltaX + deltaZ * deltaZ <= radius * radius;
    }

    private void Stop(int generation)
    {
        if (generation != pathAttemptGeneration) return;
        stopped = replacementRoute == null;
        consecutiveFailures = 0;
        entity.Controls.StopAllMovement();
    }

    private bool TryOpenDoorAhead(long now)
    {
        if (owner == null || now < nextDoorApproachAtMs || pathTraverser is not WaypointsTraverser waypoints) return false;
        nextDoorApproachAtMs = now + 250;
        doorNavigation ??= new CompanionNavigation(entity, waypoints);
        return doorNavigation.TryOpenNearbyDoor(owner.Pos.XYZ);
    }

    private void StopAndRetry(int generation)
    {
        if (generation != pathAttemptGeneration) return;
        stopped = true;
        consecutiveFailures++;
        entity.Controls.StopAllMovement();
        long now = entity.World.ElapsedMilliseconds;
        bool opened = TryOpenDoorAhead(now);
        nextAttemptAtMs = now + (opened ? RouteReplanDelayMs : RetryIntervalMs);
    }

}
