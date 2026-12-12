using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace FeralKinshipCompanions;

/// <summary>Walk the visible part of a long trip before trying its normal safe arrival.</summary>
internal sealed class CompanionHomeDeparture
{
    internal const double WalkingRangeSquared = 56d * 56d;
    private const double DepartureDistance = 12;
    private const int DepartureTimeoutMs = 6000;
    private const int HandoffRetryMs = 1000;
    private const int MaximumHandoffAttempts = 4;

    private readonly EntityAgent entity;
    private readonly CompanionNavigation navigation;
    private readonly Func<bool> tryHandoff;
    private readonly Action onFailed;
    private long walkUntil;
    private long retryAt;
    private int attempts;

    internal CompanionHomeDeparture(EntityAgent entity, CompanionNavigation navigation,
        Func<bool> tryHandoff, Action onFailed)
    {
        this.entity = entity;
        this.navigation = navigation;
        this.tryHandoff = tryHandoff;
        this.onFailed = onFailed;
    }

    internal bool Active { get; private set; }

    internal bool TryStart(Vec3d home, float speed, bool preferHandoff = false)
    {
        if (home.AsBlockPos.dimension != entity.Pos.Dimension
            || (!preferHandoff && entity.Pos.SquareDistanceTo(home) <= WalkingRangeSquared))
        {
            return false;
        }

        double dx = home.X - entity.Pos.X;
        double dz = home.Z - entity.Pos.Z;
        double distance = Math.Sqrt(dx * dx + dz * dz);
        if (!double.IsFinite(distance) || distance <= DepartureDistance) return false;

        double scale = DepartureDistance / distance;
        var waypoint = new Vec3d(entity.Pos.X + dx * scale, entity.Pos.InternalY, entity.Pos.Z + dz * scale);
        Active = true;
        attempts = 0;
        retryAt = 0;
        walkUntil = entity.World.ElapsedMilliseconds + DepartureTimeoutMs;
        // Reaching this waypoint only ends the visible walk. The command owns
        // its actual arrival, including rechecking the destination and unloading.
        navigation.Start(waypoint, speed, 0.9f, static () => { }, static () => { },
            1200, CompanionNavigationTargetKind.Position, boundedAttempts: 3);
        return true;
    }

    internal bool Tick()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (navigation.IsRunning)
        {
            if (now < walkUntil)
            {
                navigation.Tick();
                if (navigation.IsRunning) return true;
            }
            else
            {
                navigation.Cancel();
            }
        }

        if (now < retryAt) return true;
        if (tryHandoff()) return false;
        retryAt = now + HandoffRetryMs;
        if (++attempts < MaximumHandoffAttempts) return true;
        onFailed();
        return false;
    }

    internal void Reset() => Active = false;
}
