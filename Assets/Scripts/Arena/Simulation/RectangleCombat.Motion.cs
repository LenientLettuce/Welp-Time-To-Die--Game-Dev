using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private static void BeginMotion(RectangleFighter fighter)
        {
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
                    fighter.VelocityY = JumpSpeed * fighter.Power / LegacyMovementPower;
                    fighter.VelocityX = 0;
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
            bool grounded = fighter.IsGrounded;
            var spec = Spec(fighter, fighter.Move);
            bool advancingAttack = fighter.IsGolem && fighter.Move != CombatMove.DashKick &&
                !IsGolemRangedMove(fighter.Move) && spec.Damage > 0 && !spec.Projectile && fighter.Elapsed <= spec.Startup;
            // Give the axe goblin time to clear its ally's body before moving forward.
            bool vaulting = fighter.Goblin == GoblinRole.Axe && fighter.Move == CombatMove.Jump && fighter.Elapsed >= 4;
            bool goblinBackstep = fighter.Goblin != GoblinRole.None && fighter.Move == CombatMove.Backstep;
            bool stepping = !stunned && (fighter.Move == CombatMove.Move || advancingAttack || vaulting || goblinBackstep);
            bool rushingStrike = fighter.Move == CombatMove.DashKick || (fighter.IsPlayer && fighter.Move == CombatMove.Heavy);
            bool dashing = !stunned && (fighter.Move == CombatMove.Dash || (fighter.Move == CombatMove.Backstep && !goblinBackstep) ||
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
                float brake = !grounded ? AirBrake : stunned ? HitstunBrake : GroundBrake + GroundDrag * speed;
                fighter.VelocityX = Math.Sign(fighter.VelocityX) * Math.Max(0, speed - brake * MotionStep);
            }

            float gravity = fighter.VelocityY > 0 ? RiseGravity : FallGravity;
            float fallLimit = !stunned && fighter.IsPlayer && UsesMovementAim(fighter.Move)
                ? Math.Max(MaxFallSpeed, -fighter.VelocityY)
                : MaxFallSpeed;
            fighter.VelocityY = Math.Max(-fallLimit, fighter.VelocityY - gravity * MotionStep);
            float x = fighter.X + fighter.VelocityX * MotionStep;
            float y = fighter.Y + fighter.VelocityY * MotionStep;
            if (Terrain != null)
            {
                MoveOnTerrain(fighter, x - fighter.X, y - fighter.Y, stepping || dashing);
                return;
            }

            fighter.X = Clamp(x, LeftLimit(fighter), RightLimit(fighter));
            if (fighter.X != x) fighter.VelocityX = 0;
            fighter.Y = Math.Max(y, Ground);
            if (y <= Ground) fighter.VelocityY = 0;
        }

        private static void SetForwardSpeed(RectangleFighter fighter, float direction, float speed)
        {
            fighter.VelocityX = direction * Math.Max(speed, fighter.VelocityX * direction);
        }

        private void MoveOnTerrain(RectangleFighter fighter, float dx, float dy, bool allowStep)
        {
            if (fighter.IsAlive && Terrain.Move(fighter, dx, dy, allowStep))
                LastEvent = $"{fighter.Name} fell onto pit spikes.";
        }
        private void SeparateBodies(float[] previousX)
        {
            for (int pass = 0; pass < Fighters.Count; pass++)
                for (int a = 0; a < Fighters.Count; a++)
                    for (int b = a + 1; b < Fighters.Count; b++)
                    {
                        var first = Fighters[a]; var second = Fighters[b];
                        if ((first.IsPlayer && second.IsPlayer) || !first.IsAlive || !second.IsAlive || !OverlapHeight(first, second)) continue;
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
                        if (Terrain == null) { left.X -= leftShift; right.X += rightShift; }
                        else
                        {
                            MoveOnTerrain(left, -leftShift, 0, false); MoveOnTerrain(right, rightShift, 0, false);
                            float remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(right, remaining, 0, false);
                            remaining = spacing - (right.X - left.X);
                            if (remaining > 0.001f) MoveOnTerrain(left, -remaining, 0, false);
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
