using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private static void BeginMotion(RectangleFighter fighter)
        {
            if (fighter.IsRepelled) return;
            if (IsBlink(fighter))
            {
                fighter.VelocityX = 0;
                return;
            }
            if (fighter.IsPlayer && UsesMovementAim(fighter.Move))
            {
                float baseSpeed = fighter.Move switch
                {
                    CombatMove.Dash => DashSpeed,
                    CombatMove.DashKick or CombatMove.Heavy => DashKickSpeed,
                    _ => (float)Math.Sqrt(JumpSpeed * JumpSpeed + JumpDrift * JumpDrift)
                };
                float speed = baseSpeed * fighter.Power / LegacyMovementPower;
                fighter.VelocityX = fighter.AimX * speed;
                fighter.VelocityY = fighter.AimY * speed;
                return;
            }

            if (fighter.IsPlayer)
            {
                float lunge = fighter.Move switch
                {
                    CombatMove.Punch or CombatMove.Sweep => 4.5f,
                    CombatMove.Uppercut => 5f,
                    CombatMove.Kick => 6f,
                    _ => 0
                };
                if (lunge > 0) SetForwardSpeed(fighter, fighter.Facing, lunge);
            }

            float speedMultiplier = MovementMultiplier(fighter);
            switch (fighter.Move)
            {
                case CombatMove.Move:
                    if (fighter.Goblin == GoblinRole.None && fighter.VelocityX * fighter.Facing < 0) fighter.VelocityX = 0;
                    break;
                case CombatMove.FlyUp:
                    float speed = JumpSpeed * fighter.Power / LegacyMovementPower;
                    fighter.VelocityX = fighter.AimX * speed;
                    fighter.VelocityY = fighter.AimY * speed;
                    break;
                case CombatMove.Dodge:
                    SetForwardSpeed(fighter, fighter.Facing, 12f * speedMultiplier);
                    break;
                case CombatMove.Jump:
                    if (fighter.Goblin == GoblinRole.Axe)
                    {
                        fighter.VelocityY = 17;
                        fighter.VelocityX = 0;
                    }
                    else
                    {
                        fighter.VelocityY = JumpSpeed * speedMultiplier;
                        SetForwardSpeed(fighter, fighter.Facing, JumpDrift * speedMultiplier);
                    }
                    break;
                case CombatMove.Dash:
                    SetForwardSpeed(fighter, fighter.Facing, DashSpeed * fighter.Power * speedMultiplier);
                    break;
                case CombatMove.Backstep:
                    if (fighter.Goblin == GoblinRole.None) fighter.VelocityX = -fighter.Facing * 16f * speedMultiplier;
                    break;
                case CombatMove.DashKick:
                    SetForwardSpeed(fighter, fighter.Facing, DashKickSpeed * speedMultiplier);
                    break;
            }
        }

        private void AdvanceMotion(RectangleFighter fighter, bool stunned)
        {
            if (fighter.IsTurret && fighter.IsAlive)
            {
                Hover(fighter);
                return;
            }
            if (fighter.HeldBy >= 0) return;
            bool grounded = fighter.IsGrounded;
            var spec = Spec(fighter, fighter.Move);
            bool advancingAttack = fighter.IsGolem && fighter.Move != CombatMove.DashKick &&
                !IsGolemRangedMove(fighter.Move) && spec.Damage > 0 && !spec.Projectile && fighter.Elapsed <= spec.Startup;
            // Give the axe goblin time to clear its ally's body before moving forward.
            bool vaulting = fighter.Goblin == GoblinRole.Axe && fighter.Move == CombatMove.Jump && fighter.Elapsed >= 4;
            bool goblinBackstep = fighter.Goblin != GoblinRole.None && fighter.Move == CombatMove.Backstep;
            bool steering = !stunned && !fighter.IsRepelled;
            bool stepping = steering && (fighter.Move == CombatMove.Move || advancingAttack || vaulting || goblinBackstep);
            bool rushingStrike = fighter.Move == CombatMove.DashKick || (fighter.IsPlayer && fighter.Move == CombatMove.Heavy);
            bool dashing = steering && (fighter.Move == CombatMove.Dash || fighter.Move == CombatMove.Dodge || fighter.Move == CombatMove.FlyUp || (fighter.Move == CombatMove.Backstep && !goblinBackstep) ||
                (rushingStrike && fighter.Elapsed <= spec.Startup));
            if (stepping)
            {
                float speedMultiplier = MovementMultiplier(fighter);
                float target = fighter.Facing * StepSpeed * speedMultiplier;
                float change = (grounded ? GroundAcceleration : AirAcceleration) * MotionStep * speedMultiplier;
                if (fighter.GoblinMoveTarget.HasValue)
                {
                    float distance = fighter.GoblinMoveTarget.Value - fighter.X;
                    float topSpeed = StepSpeed * speedMultiplier * (goblinBackstep ? 0.55f : 1f);
                    target = Clamp(distance * 9f, -topSpeed, topSpeed);
                    change *= 0.55f;
                }
                fighter.VelocityX += Clamp(target - fighter.VelocityX, -change, change);
            }
            else if (!dashing)
            {
                // Passive moves coast. Hitstun slides longer on the ground, and air has very little drag.
                float speed = Math.Abs(fighter.VelocityX);
                float brake = !grounded ? AirBrake : (stunned || fighter.IsRepelled) ? HitstunBrake : GroundBrake + GroundDrag * speed;
                fighter.VelocityX = Math.Sign(fighter.VelocityX) * Math.Max(0, speed - brake * MotionStep);
            }

            float gravity = !stunned && fighter.Move == CombatMove.FlyUp ? 0 :
                fighter.VelocityY > 0 ? RiseGravity : FallGravity;
            float fallLimit = !stunned && fighter.IsPlayer && (UsesMovementAim(fighter.Move) || fighter.Move == CombatMove.FlyUp)
                ? Math.Max(MaxFallSpeed, -fighter.VelocityY)
                : MaxFallSpeed;
            fighter.VelocityY = Math.Max(-fallLimit, fighter.VelocityY - gravity * MotionStep);
            float dx = fighter.VelocityX * MotionStep, dy = fighter.VelocityY * MotionStep;
            float limitedX = LimitShieldX(fighter, dx);
            float limitedY = LimitShieldY(fighter, limitedX, dy);
            bool shieldGrounded = dy < 0 && limitedY != dy;
            if (limitedX != dx) fighter.VelocityX = 0;
            if (limitedY != dy) fighter.VelocityY = 0;
            float x = fighter.X + limitedX;
            float y = fighter.Y + limitedY;
            if (Terrain != null)
            {
                MoveOnTerrain(fighter, x - fighter.X, y - fighter.Y, stepping || dashing);
                if (shieldGrounded) fighter.TerrainGrounded = true;
                if (fighter.IsTurretWreck && !grounded && fighter.IsGrounded)
                    combatCues.Add(new CombatCue(new Vector2(fighter.X, fighter.Y), Vector2.up, Frame, CueKind.Dust));
                return;
            }

            fighter.X = Clamp(x, LeftLimit(fighter), RightLimit(fighter));
            if (fighter.X != x) fighter.VelocityX = 0;
            fighter.Y = Math.Max(y, Ground);
            if (y <= Ground && fighter.VelocityY < 0) fighter.VelocityY = 0;
            fighter.TerrainGrounded = shieldGrounded ? true : null;
        }

        private float LimitShieldX(RectangleFighter fighter, float dx)
        {
            if (!fighter.IsAlive || dx == 0) return dx;
            foreach (var owner in Fighters)
            {
                if (!ShieldActive(owner) || (fighter.IsPlayer || fighter.Charmed) == (owner.IsPlayer || owner.Charmed)) continue;
                var bounds = owner.MiniShieldBounds;
                if (fighter.Y >= bounds.yMax || fighter.Y + fighter.BodyHeight <= bounds.yMin) continue;
                float edge = dx > 0 ? bounds.xMin - fighter.HalfWidth : bounds.xMax + fighter.HalfWidth;
                if (dx > 0 && fighter.X <= edge && fighter.X + dx > edge) dx = edge - fighter.X;
                else if (dx < 0 && fighter.X >= edge && fighter.X + dx < edge) dx = edge - fighter.X;
            }
            return dx;
        }

        private float LimitShieldY(RectangleFighter fighter, float dx, float dy)
        {
            if (!fighter.IsAlive || dy == 0) return dy;
            float x = fighter.X + dx;
            foreach (var owner in Fighters)
            {
                if (!ShieldActive(owner) || (fighter.IsPlayer || fighter.Charmed) == (owner.IsPlayer || owner.Charmed)) continue;
                var bounds = owner.MiniShieldBounds;
                if (x - fighter.HalfWidth >= bounds.xMax || x + fighter.HalfWidth <= bounds.xMin) continue;
                float edge = dy > 0 ? bounds.yMin - fighter.BodyHeight : bounds.yMax;
                if (dy > 0 && fighter.Y <= edge && fighter.Y + dy > edge) dy = edge - fighter.Y;
                else if (dy < 0 && fighter.Y >= edge && fighter.Y + dy < edge) dy = edge - fighter.Y;
            }
            return dy;
        }

        private static void SetForwardSpeed(RectangleFighter fighter, float direction, float speed)
        {
            fighter.VelocityX = direction * Math.Max(speed, fighter.VelocityX * direction);
        }

        private void MoveOnTerrain(RectangleFighter fighter, float dx, float dy, bool allowStep)
        {
            // A running or knocked-back dungeon guard must stay reachable while the gate is shut.
            if (IsFinal && fighter.IsAlive && fighter.Goblin != GoblinRole.None && fighter.X + dx > RightLimit(fighter))
            {
                dx = RightLimit(fighter) - fighter.X;
                if (fighter.VelocityX > 0) fighter.VelocityX = 0;
            }
            if (Terrain.Move(fighter, dx, dy, allowStep, evaluateFeatures: fighter.IsAlive))
                LastEvent = $"{fighter.Name} fell onto pit spikes.";
        }
        private void SeparateBodies(float[] previousX)
        {
            for (int pass = 0; pass < Fighters.Count; pass++)
                for (int a = 0; a < Fighters.Count; a++)
                    for (int b = a + 1; b < Fighters.Count; b++)
                    {
                        var first = Fighters[a]; var second = Fighters[b];
                        if (first.IsTurret || second.IsTurret) continue;
                        if ((first.IsPlayer && second.IsPlayer) || !first.IsAlive || !second.IsAlive || !OverlapHeight(first, second)) continue;
                        if ((first.Move == CombatMove.Dodge && first.Stun == 0) ||
                            (second.Move == CombatMove.Dodge && second.Stun == 0)) continue;
                        bool firstOnLeft = previousX[a] <= previousX[b];
                        var left = firstOnLeft ? first : second;
                        var right = firstOnLeft ? second : first;
                        float spacing = BodySpacing + left.HalfWidth + right.HalfWidth - 2 * RectangleFighter.BaseHalfWidth;
                        float overlap = spacing - (right.X - left.X);
                        if (overlap <= 0) continue;
                        float leftTravel = Math.Max(0, left.X - previousX[firstOnLeft ? a : b]);
                        float rightTravel = Math.Max(0, previousX[firstOnLeft ? b : a] - right.X);
                        float inwardTravel = leftTravel + rightTravel;
                        float leftShare = inwardTravel > 0 ? leftTravel / inwardTravel : 0.5f;
                        float leftShift = Math.Min(overlap * leftShare, left.X - LeftLimit(left));
                        float rightShift = Math.Min(overlap - leftShift, RightLimit(right) - right.X);
                        leftShift = Math.Min(overlap - rightShift, left.X - LeftLimit(left));
                        leftShift = -LimitShieldX(left, -leftShift);
                        rightShift = LimitShieldX(right, rightShift);
                        if (Terrain == null) { left.X -= leftShift; right.X += rightShift; }
                        else
                        {
                            MoveOnTerrain(left, -leftShift, 0, false); MoveOnTerrain(right, rightShift, 0, false);
                            float remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(right, LimitShieldX(right, remaining), 0, false);
                            remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(left, LimitShieldX(left, -remaining), 0, false);
                        }
                        if (left.VelocityX > right.VelocityX)
                        {
                            // Remove closing speed while preserving shared motion along the ground.
                            float contactSpeed = Clamp(0, right.VelocityX, left.VelocityX);
                            left.VelocityX = right.VelocityX = contactSpeed;
                        }
                    }
        }
    }
}
