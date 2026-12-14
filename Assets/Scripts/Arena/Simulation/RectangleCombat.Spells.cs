using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        internal static int MissileCastFrames(int count) => 7 + 3 * (Math.Max(1, count) - 1);

        public bool CanTargetSpell(int caster, int target)
        {
            if (caster < 0 || caster >= Fighters.Count || target < 0 || target >= Fighters.Count ||
                !Opponents(caster, target) || !Fighters[caster].IsAlive || !Fighters[target].IsAlive) return false;
            var start = CorePosition(Fighters[caster]);
            var end = CorePosition(Fighters[target]);
            return Terrain == null || Terrain.ClipBeam(start, end) == end;
        }

        private void CastCharm(int index)
        {
            var caster = Fighters[index];
            caster.Cooldowns[(int)CombatMove.Charm] = CharmRecharge;
            int selected = caster.SpellTargets[0];
            if (!CanTargetSpell(index, selected)) return;
            var target = Fighters[selected];
            EndMove(target);
            target.CharmedUntil = Frame + CharmFrames;
            target.VelocityX = 0;
            LastEvent = $"{target.Name} joins your side for {CharmFrames} frames.";
        }

        private void PlanCharmedFighter(int index)
        {
            var fighter = Fighters[index];
            int closest = -1;
            float distance = float.PositiveInfinity;
            for (int i = 1; i < Fighters.Count; i++)
            {
                if (!Opponents(index, i) || !Fighters[i].IsAlive) continue;
                var candidate = Fighters[i];
                float separation = (CorePosition(candidate) - CorePosition(fighter)).sqrMagnitude;
                if (Terrain != null && !Terrain.ClearStrike(fighter, candidate)) separation += 16;
                if (separation >= distance) continue;
                closest = i;
                distance = separation;
            }
            if (closest < 0) return;

            var target = Fighters[closest];
            float dx = target.X - fighter.X;
            var attack = fighter.Goblin switch
            {
                GoblinRole.Shield => CombatMove.ShieldBash,
                GoblinRole.Spear => fighter.HasWeapon(Frame) ? CombatMove.SpearThrust : CombatMove.UnarmedPunch,
                GoblinRole.Axe => fighter.HasWeapon(Frame) ? CombatMove.AxeSwing : CombatMove.UnarmedPunch,
                _ => CombatMove.Punch
            };
            var spec = Spec(fighter, attack);
            bool inReach = Mathf.Abs(dx) < spec.Reach + target.HalfWidth + fighter.HalfWidth &&
                OverlapHeight(fighter, target, 0.2f) && (Terrain == null || Terrain.ClearStrike(fighter, target));
            if (inReach)
            {
                if (!Start(index, attack, dx, 0)) Start(index, CombatMove.Wait, dx, 0);
            }
            else if (Terrain != null && fighter.IsGrounded &&
                (target.Y > fighter.Y + 1.2f || !Terrain.Fits(fighter.X + Math.Sign(dx) * 0.65f, fighter.Y + 1.01f, fighter)) &&
                Start(index, CombatMove.Jump, dx, 0)) return;
            else Start(index, CombatMove.Move, dx, 0);
        }

        private void CastMissiles(int index)
        {
            var caster = Fighters[index];
            var origin = CorePosition(caster);
            for (int i = 0; i < caster.SpellTargets.Length; i++)
            {
                int target = caster.SpellTargets[i];
                if (!CanTargetSpell(index, target)) continue;
                var start = origin + Vector2.up * ((i - (caster.SpellTargets.Length - 1) * 0.5f) * 0.22f);
                var direction = (CorePosition(Fighters[target]) - start).normalized;
                float angle = (i - (caster.SpellTargets.Length - 1) * 0.5f) * 25f;
                direction = Quaternion.Euler(0, 0, angle) * direction;
                int damage = 2 + (int)(NextCombatRoll() % 3);
                Projectiles.Add(new RectangleProjectile
                {
                    Owner = index, MissileTarget = target, X = start.x, Y = start.y,
                    VelocityX = direction.x * 22, VelocityY = direction.y * 22,
                    Spec = new MoveSpec("Magic Missiles", 0, 0, damage: damage, projectile: true)
                });
            }
        }

        private void CastArcanePush(int index)
        {
            var caster = Fighters[index];
            var center = CorePosition(caster);
            spellBursts.Add((center, Frame, false));
            for (int i = 1; i < Fighters.Count; i++)
            {
                if (!CanTargetSpell(index, i)) continue;
                var target = Fighters[i];
                var offset = CorePosition(target) - center;
                if (offset.sqrMagnitude > ArcanePushRadius * ArcanePushRadius) continue;
                SetForwardSpeed(target, offset.x < 0 ? -1 : 1, Mathf.Lerp(6, 23, caster.Power));
                target.VelocityY = Mathf.Max(target.VelocityY, Mathf.Lerp(2, 7, caster.Power));
            }
            LastEvent = "Arcane Push sent a shockwave outward.";
        }

        internal static bool IsBlink(RectangleFighter fighter) => fighter.IsWizardPlayer &&
            (fighter.Move == CombatMove.Dash || fighter.Move == CombatMove.Backstep);

        private void Teleport(RectangleFighter fighter)
        {
            var start = new Vector2(fighter.X, fighter.Y);
            float distance = (fighter.Move == CombatMove.Dash ? 8f : 6f) * fighter.Power;
            var delta = new Vector2(fighter.AimX, fighter.AimY) * distance;
            Vector2 end = start + delta;
            end = Terrain != null ? Terrain.ClipBlink(start, end, fighter)
                : ClipToBounds(start, end, LeftLimit(fighter), Ground, RightLimit(fighter), Height - fighter.BodyHeight);
            var approach = (end - start).normalized;
            float travel = Vector2.Distance(start, end);
            while (travel > 0 && Fighters.Exists(other => other != fighter && other.IsAlive &&
                Mathf.Abs(end.x - other.X) < BodySpacing + fighter.HalfWidth + other.HalfWidth - 2 * RectangleFighter.BaseHalfWidth &&
                end.y < other.Y + other.BodyHeight && end.y + fighter.BodyHeight > other.Y))
            {
                travel = Mathf.Max(0, travel - 0.05f);
                end = start + approach * travel;
            }
            if (travel <= 0.001f) return;
            fighter.X = end.x;
            fighter.Y = end.y;
            fighter.VelocityX = fighter.VelocityY = 0;
            fighter.TerrainGrounded = Terrain == null ? null : !Terrain.Fits(end.x, end.y - 0.035f, fighter);
            fighter.BlinkFrame = Frame;
            fighter.BlinkOrigin = start;
        }

        private void CastFireball(int index, MoveSpec spec)
        {
            var caster = Fighters[index];
            Vector2 start = CorePosition(caster);
            Vector2 direction = new Vector2(caster.AimX, caster.AimY);
            float speed = Mathf.Lerp(12, 29, caster.Power);
            Projectiles.Add(new RectangleProjectile { Owner = index, X = start.x, Y = start.y, IsFireball = true,
                VelocityX = direction.x * speed, VelocityY = direction.y * speed, Spec = spec });
            LastEvent = "Fireball thrown.";
        }

        private bool StepSpellProjectile(RectangleProjectile shot, float dt, List<Hit> hits)
        {
            var start = new Vector2(shot.X, shot.Y);
            var velocity = new Vector2(shot.VelocityX, shot.VelocityY);
            if (shot.IsFireball)
                velocity.y -= 28f * dt;
            else
            {
                var target = Fighters[shot.MissileTarget];
                if (!target.IsAlive || !Opponents(shot.Owner, shot.MissileTarget)) return true;
                var desired = (CorePosition(target) - start).normalized * 22;
                velocity = Vector2.Lerp(velocity, desired, Mathf.Min(1, 18 * dt)).normalized * 22;
            }

            var delta = velocity * dt;
            if (delta.sqrMagnitude < 0.00000001f)
            {
                shot.VelocityY = velocity.y;
                return false;
            }
            var end = start + delta;
            var terrainEnd = Terrain?.ClipBeam(start, end) ?? end;
            var wall = ClipToBounds(start, end, Terrain?.MinX ?? 0, Terrain?.MinY ?? Ground,
                Terrain?.MaxX ?? Width, shot.IsFireball ? float.PositiveInfinity : Terrain?.MaxY ?? Height);
            bool collided = wall != end || terrainEnd != end;
            float limit = collided ? Mathf.Clamp01(Mathf.Min(Vector2.Dot(terrainEnd - start, delta),
                Vector2.Dot(wall - start, delta)) / delta.sqrMagnitude) : 1;
            if (!shot.IsFireball)
            {
                var target = Fighters[shot.MissileTarget];
                if (SpellIntersects(start, delta, target, limit, out _))
                {
                    hits.Add(new Hit { Attacker = shot.Owner, Target = shot.MissileTarget, Spec = shot.Spec,
                        Direction = velocity.x < 0 ? -1 : 1, MagicMissile = true });
                    return true;
                }
            }
            else
            {
                for (int i = 0; i < Fighters.Count; i++)
                {
                    if (i == shot.Owner || !Fighters[i].IsAlive ||
                        !SpellIntersects(start, delta, Fighters[i], limit, out float entry)) continue;
                    limit = entry;
                    collided = true;
                }
                if (collided)
                {
                    ExplodeFireball(shot, start + delta * limit, hits);
                    return true;
                }
            }
            shot.X = end.x; shot.Y = end.y;
            shot.VelocityX = velocity.x; shot.VelocityY = velocity.y;
            return collided;
        }

        private static bool SpellIntersects(Vector2 start, Vector2 delta, RectangleFighter target, float limit, out float entry)
        {
            const float padding = 0.12f;
            float width = target.HalfWidth + padding;
            entry = 0;
            return Clip(start.x, delta.x, target.X - width, target.X + width, ref entry, ref limit) &&
                Clip(start.y, delta.y, target.Y - padding, target.Y + target.BodyHeight + padding, ref entry, ref limit);
        }

        internal static Vector2 ClipToBounds(Vector2 start, Vector2 end, float left, float bottom, float right, float top)
        {
            var delta = end - start;
            float limit = 1;
            if (end.x < left && delta.x < 0) limit = Mathf.Min(limit, (left - start.x) / delta.x);
            if (end.x > right && delta.x > 0) limit = Mathf.Min(limit, (right - start.x) / delta.x);
            if (end.y < bottom && delta.y < 0) limit = Mathf.Min(limit, (bottom - start.y) / delta.y);
            if (end.y > top && delta.y > 0) limit = Mathf.Min(limit, (top - start.y) / delta.y);
            return limit < 1 ? start + delta * Mathf.Max(0, limit) : end;
        }

        private void ExplodeFireball(RectangleProjectile shot, Vector2 center, List<Hit> hits)
        {
            spellBursts.Add((center, Frame, true));
            for (int i = 0; i < Fighters.Count; i++)
            {
                var target = Fighters[i];
                if (!target.IsAlive) continue;
                var closest = new Vector2(Clamp(center.x, target.X - target.HalfWidth, target.X + target.HalfWidth),
                    Clamp(center.y, target.Y, target.Y + target.BodyHeight));
                if ((closest - center).sqrMagnitude > FireballRadius * FireballRadius) continue;
                var spec = shot.Spec;
                spec.Push = 16;
                spec.Launch = 6;
                hits.Add(new Hit { Attacker = shot.Owner, Target = i, Spec = spec,
                    Direction = target.X < center.x ? -1 : 1, FireballBlast = true });
            }
            LastEvent = "Fireball exploded.";
        }
    }
}
