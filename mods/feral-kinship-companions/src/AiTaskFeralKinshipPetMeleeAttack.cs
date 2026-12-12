#nullable enable

using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace FeralKinshipCompanions;

/// <summary>
/// Kinship-owned melee timing and target selection. The historical class name
/// and task id are retained for save/log familiarity, but this no longer
/// inherits from or consults PetAI.
/// </summary>
public sealed class AiTaskFeralKinshipPetMeleeAttack : AiTaskMeleeAttack
{
    private readonly float baseDamage;
    private readonly int baseAttackDurationMs;
    private readonly int baseDamageAtMs;
    private readonly int baseMinCooldownMs;
    private readonly int baseMaxCooldownMs;
    private const float MinimumTurnRadiansPerSecond = 8f;
    private const int MaximumTurnMs = 800;
    private long? windupStartedAtMs;
    private FeralKinshipCompanionSystem? system;

    public AiTaskFeralKinshipPetMeleeAttack(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
        : base(entity, taskConfig, aiConfig)
    {
        baseDamage = damage;
        baseAttackDurationMs = attackDurationMs;
        baseDamageAtMs = damagePlayerAtMs;
        baseMinCooldownMs = MinCooldownMs;
        baseMaxCooldownMs = MaxCooldownMs;
        // The attack owns facing and starts the inherited animation on alignment.
        turnToTarget = false;
    }

    public override bool ShouldExecute()
    {
        long now = entity.World.ElapsedMilliseconds;
        if (now - lastCheckOrAttackMs < attackDurationMs
            || cooldownUntilMs > now
            || !FeralKinshipCompanionSystem.CanRunCompanionCombatTask(entity)
            || FeralKinshipCompanionSystem.GetCompanionCombatStyle(entity) == CompanionCombatStyle.Flee)
        {
            return false;
        }

        system ??= entity.Api.ModLoader.GetModSystem<FeralKinshipCompanionSystem>();
        if (!system.TryResolveCompanionCombatTarget(entity, out Entity? resolved)
            || resolved == null
            || !hasDirectContact(resolved, minDist, minVerDist))
        {
            return false;
        }

        targetEntity = resolved;
        ApplyDerivedCombatStats();
        lastCheckOrAttackMs = now;
        damageInflicted = false;
        return true;
    }

    public override void StartExecute()
    {
        ApplyDerivedCombatStats();
        windupStartedAtMs = null;
    }

    public override bool ContinueExecute(float dt)
    {
        if (targetEntity == null
            || !FeralKinshipCompanionSystem.IsValidCompanionCombatTarget(entity, targetEntity)
            || !IsWithinBodyReach(entity, targetEntity, minDist + 0.45d, minVerDist + 0.25d)
            || FeralKinshipCompanionSystem.GetCompanionCombatStyle(entity) is CompanionCombatStyle.Passive or CompanionCombatStyle.Flee
            || FeralKinshipCompanionSystem.GetCompanionActivityMode(entity) == CompanionActivityMode.ReturnHome
            || FeralKinshipCompanionSystem.GetDomesticationStatus(entity)?.GetBool("feralKinshipAutomaticRetreatActive", false) == true)
        {
            return false;
        }
        ApplyDerivedCombatStats();
        long now = entity.World.ElapsedMilliseconds;
        double dx = targetEntity.Pos.X - entity.Pos.X;
        double dz = targetEntity.Pos.Z - entity.Pos.Z;
        bool facing = true;
        if (dx * dx + dz * dz > 0.0025d)
        {
            float desiredYaw = (float)Math.Atan2(dx, dz);
            float turn = Math.Max(MinimumTurnRadiansPerSecond, pathTraverser.curTurnRadPerSec)
                * Math.Min(dt, 0.1f) * GlobalConstants.OverallSpeedMultiplier;
            float delta = GameMath.AngleRadDistance(entity.Pos.Yaw, desiredYaw);
            entity.Pos.Yaw = (entity.Pos.Yaw + GameMath.Clamp(delta, -turn, turn)) % GameMath.TWOPI;
            facing = Math.Abs(GameMath.AngleRadDistance(entity.Pos.Yaw, desiredYaw))
                <= attackAngleRangeDeg * GameMath.DEG2RAD;
        }
        if (windupStartedAtMs == null)
        {
            if (!facing) return now - lastCheckOrAttackMs < MaximumTurnMs;
            windupStartedAtMs = now;
            base.StartExecute();
            system!.NotifyFoxAttack(entity);
        }

        long elapsed = now - windupStartedAtMs.Value;
        if (elapsed >= attackDurationMs) return false;
        // A moving target may leave contact for one tick. Keep trying within
        // the same animation, and allow at most one hit per swing.
        if (!damageInflicted && facing && elapsed >= damagePlayerAtMs
            && hasDirectContact(targetEntity, minDist, minVerDist))
        {
            base.attackTarget();
            damageInflicted = true;
        }
        return true;
    }

    protected override bool hasDirectContact(Entity target, float horizontalReach, float verticalReach)
    {
        if (!IsWithinBodyReach(entity, target, horizontalReach, verticalReach)) return false;
        // Body reach is yaw-independent. Keep the native obstruction rays.
        using var flapAccess = CompanionFlapAccess.Enter(entity);
        return base.hasDirectContact(target,
            horizontalReach + entity.SelectionBox.XSize + target.SelectionBox.XSize,
            verticalReach + entity.SelectionBox.YSize + target.SelectionBox.YSize);
    }

    internal static bool IsWithinBodyReach(Entity attacker, Entity target, double horizontalReach, double verticalReach)
    {
        if (target.Pos.Dimension != attacker.Pos.Dimension) return false;

        Cuboidd ownBox = attacker.SelectionBox.ToDouble().Translate(
            attacker.Pos.X, attacker.Pos.Y, attacker.Pos.Z);
        Cuboidd targetBox = target.SelectionBox.ToDouble().Translate(
            target.Pos.X, target.Pos.Y, target.Pos.Z);

        double gapX = Math.Max(0d, Math.Max(targetBox.X1 - ownBox.X2, ownBox.X1 - targetBox.X2));
        double gapZ = Math.Max(0d, Math.Max(targetBox.Z1 - ownBox.Z2, ownBox.Z1 - targetBox.Z2));
        double verticalGap = Math.Max(0d, Math.Max(targetBox.Y1 - ownBox.Y2, ownBox.Y1 - targetBox.Y2));
        return gapX * gapX + gapZ * gapZ < horizontalReach * horizontalReach && verticalGap < verticalReach;
    }

    private void ApplyDerivedCombatStats()
    {
        damage = baseDamage * FeralKinshipCompanionSystem.GetFoxDamageMultiplier(entity);
        float speed = FeralKinshipCompanionSystem.GetFoxAttackSpeedMultiplier(entity);
        attackDurationMs = Math.Max(100, (int)Math.Round(baseAttackDurationMs / speed));
        damagePlayerAtMs = Math.Clamp(
            (int)Math.Round(baseDamageAtMs / speed),
            50,
            Math.Max(50, attackDurationMs - 50)
        );
        MinCooldownMs = Math.Max(0, (int)Math.Round(baseMinCooldownMs / speed));
        MaxCooldownMs = Math.Max(MinCooldownMs, (int)Math.Round(baseMaxCooldownMs / speed));
    }
}
