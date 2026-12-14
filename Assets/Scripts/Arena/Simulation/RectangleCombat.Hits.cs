using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private struct Hit
        {
            public int Attacker, Target;
            public MoveSpec Spec;
            public float Direction;
            public bool FireballBlast, MagicMissile;
        }

        private void StepProjectiles(float dt, List<Hit> hits)
        {
            for (int p = Projectiles.Count - 1; p >= 0; p--)
            {
                var shot = Projectiles[p];
                if (shot.IsFireball || shot.MissileTarget >= 0)
                {
                    if (StepSpellProjectile(shot, dt, hits)) Projectiles.RemoveAt(p);
                    continue;
                }
                var start = new Vector2(shot.X, shot.Y);
                var delta = new Vector2(shot.VelocityX, shot.VelocityY) * dt;
                bool weapon = shot.WeaponRangeLeft > 0;
                if (weapon)
                {
                    float distance = Mathf.Min(shot.WeaponRangeLeft, delta.magnitude);
                    delta = delta.normalized * distance;
                    shot.WeaponRangeLeft -= distance;
                }
                var end = start + delta;
                var clipped = weapon && Terrain != null ? Terrain.ClipBeam(start, end) : end;
                shot.X = end.x; shot.Y = end.y;
                var terrain = weapon ? Terrain : null;
                bool remove = shot.X < (terrain?.MinX ?? 0) || shot.X > (terrain?.MaxX ?? Width) ||
                    shot.Y < (terrain?.MinY ?? Ground) || shot.Y > (terrain?.MaxY ?? Height);
                for (int t = 0; t < Fighters.Count && !remove; t++)
                {
                    var target = Fighters[t];
                    if (!target.IsAlive || !Opponents(shot.Owner, t)) continue;
                    float halfWidth = target.HalfWidth + 0.2f;
                    if (clipped != start && SegmentHitsBox(start.x, start.y, clipped.x, clipped.y, target.X - halfWidth, target.Y - 0.2f,
                        target.X + halfWidth, target.Y + target.BodyHeight + 0.2f))
                    {
                        hits.Add(new Hit { Attacker = shot.Owner, Target = t, Spec = shot.Spec, Direction = shot.VelocityX < 0 ? -1 : 1 });
                        remove = true;
                    }
                }
                if (remove || clipped != end || (weapon && shot.WeaponRangeLeft <= 0)) Projectiles.RemoveAt(p);
            }
        }

        private static bool SegmentHitsBox(float x0, float y0, float x1, float y1, float left, float bottom, float right, float top)
        {
            float min = 0, max = 1;
            return Clip(x0, x1 - x0, left, right, ref min, ref max) && Clip(y0, y1 - y0, bottom, top, ref min, ref max);
        }

        internal static bool Clip(float start, float delta, float low, float high, ref float min, ref float max)
        {
            if (Math.Abs(delta) < 0.000001f) return start >= low && start <= high;
            float a = (low - start) / delta, b = (high - start) / delta;
            if (a > b) { float swap = a; a = b; b = swap; }
            min = Math.Max(min, a); max = Math.Min(max, b);
            return min <= max;
        }

        private void ApplyHit(Hit hit)
        {
            var attacker = Fighters[hit.Attacker]; var target = Fighters[hit.Target];
            if (!target.IsAlive) return;
            bool shield = target.Goblin == GoblinRole.Shield;
            bool front = hit.Direction * target.Facing < 0;
            if (!hit.FireballBlast && target.IsWizardPlayer && target.Move == CombatMove.FlyUp && hit.Attacker != hit.Target)
            {
                LastEvent = $"{Spec(target, target.Move).Name} evaded {hit.Spec.Name}.";
                return;
            }
            bool blocking = !hit.FireballBlast && !hit.MagicMissile && (shield ? front : !target.IsWizardPlayer && target.Move == CombatMove.Block && target.Stun == 0 &&
                (hit.Spec.Projectile ? front : (attacker.X - target.X) * target.Facing >= 0));
            float damage = hit.Spec.Damage * (blocking ? 0.25f : shield && !hit.FireballBlast && !hit.MagicMissile ? 1.5f : 1f);
            if (attacker.Goblin != GoblinRole.None || target.Goblin != GoblinRole.None) damage = RoundCombatValue(damage);
            float healthBefore = target.Health;
            target.Health = Math.Max(0, target.Health - damage); target.HurtFlash = 4;
            if (target.IsPlayer && target.Health < healthBefore)
            {
                // Start a fresh list before adding hits to a newly simulated frame.
                playerHitsThisFrame ??= new List<(string, float)>();
                playerHitsThisFrame.Add((hit.Spec.Name, healthBefore - target.Health));
            }
            if (blocking)
            {
                if (target.IsPlayer) LastPlayerBlockFrame = Frame;
                LastEvent = $"{target.Name} blocked {hit.Spec.Name} ({damage} damage).";
                return;
            }
            bool armored = !hit.FireballBlast && target.Move != CombatMove.None && Spec(target, target.Move).Unstoppable;
            bool counter = target.Move != CombatMove.None && target.Elapsed < Spec(target, target.Move).Startup && !armored;
            bool stuns = target.IsAlive && !armored && hit.Spec.Stun > 0 && RollStun();
            if (!armored || !target.IsAlive)
            {
                EndMove(target);
                if (stuns) target.Stun = Math.Max(target.Stun, hit.Spec.Stun);
                else if (!target.IsAlive) target.Stun = 0;
                SetForwardSpeed(target, hit.Direction, hit.Spec.Push);
                if (hit.Spec.Launch > 0) target.VelocityY = Math.Max(target.VelocityY, hit.Spec.Launch);
            }
            string stunText = stuns ? $" Stunned for {target.Stun} frames." : "";
            LastEvent = !target.IsAlive ? $"{target.Name} defeated." : counter
                ? $"COUNTER! {target.Name}'s wind-up cancelled.{stunText}"
                : $"{target.Name} took {damage} damage.{stunText}{(armored ? " Unstoppable attack continues." : "")}";
        }

        private bool RollStun()
            => (NextCombatRoll() & 3) == 0;

        private uint NextCombatRoll()
        {
            // Keep the xorshift state in the world so a forecast rolls from the same state as playback.
            stunRandomState ^= stunRandomState << 13;
            stunRandomState ^= stunRandomState >> 17;
            stunRandomState ^= stunRandomState << 5;
            return stunRandomState;
        }
    }
}
