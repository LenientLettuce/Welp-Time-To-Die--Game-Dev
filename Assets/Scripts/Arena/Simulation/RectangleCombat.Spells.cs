using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private const int HideDetectionFrames = 6;
        private const float HideSightBlocks = 10;
        internal const float TauntRadiusBlocks = 8;
        private const int StompWaveFrames = 7;
        private float BlockWidth => Terrain?.BlockWidth ?? 1f;

        private bool CanHide(int index)
        {
            var rogue = Fighters[index];
            if (rogue.IsHidden) return false;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var enemy = Fighters[i];
                if (!enemy.IsAlive || !Opponents(i, index)) continue;
                Vector2 start = CorePosition(enemy), end = CorePosition(rogue);
                Vector2 delta = end - start;
                float range = HideSightBlocks * BlockWidth;
                // A 100-degree cone centered on the enemy's facing.
                if (delta.sqrMagnitude <= range * range && delta.normalized.x * enemy.Facing >= 0.643f &&
                    (Terrain == null || Terrain.ClipBeam(start, end) == end)) return false;
            }
            return true;
        }

        private void UpdateHiddenFighters()
        {
            for (int i = 0; i < Fighters.Count; i++)
            {
                var rogue = Fighters[i];
                if (!rogue.IsAlive || !rogue.IsHidden) continue;
                if (rogue.CloseObserverFrames.Length < Fighters.Count)
                    Array.Resize(ref rogue.CloseObserverFrames, Fighters.Count);
                for (int j = 0; j < Fighters.Count; j++)
                {
                    var observer = Fighters[j];
                    Vector2 start = CorePosition(observer), end = CorePosition(rogue);
                    // Measure the gap between bodies so large enemies can detect a Rogue near their feet.
                    float gapX = Mathf.Max(0, Mathf.Abs(observer.X - rogue.X) - observer.HalfWidth - rogue.HalfWidth);
                    float gapY = Mathf.Max(0, Mathf.Max(observer.Y - rogue.Y - rogue.BodyHeight,
                        rogue.Y - observer.Y - observer.BodyHeight));
                    bool inRange = gapX * gapX + gapY * gapY <= BlockWidth * BlockWidth;
                    bool close = observer.IsAlive && Opponents(j, i) && inRange &&
                        (Terrain == null || Terrain.ClipBeam(start, end) == end);
                    if (!close) rogue.CloseObserverFrames[j] = 0;
                    else if (++rogue.CloseObserverFrames[j] >= HideDetectionFrames)
                    {
                        Reveal(rogue);
                        LastEvent = $"{observer.Name} detected {rogue.Name}.";
                        break;
                    }
                }
            }
        }

        private static void Reveal(RectangleFighter fighter)
        {
            fighter.IsHidden = false;
            Array.Clear(fighter.CloseObserverFrames, 0, fighter.CloseObserverFrames.Length);
        }

        private static bool IsDodgingPhysical(RectangleFighter fighter) =>
            fighter.Move == CombatMove.Dodge && fighter.Stun == 0 && fighter.Elapsed >= 1 && fighter.Elapsed <= 6;

        private static float KnockbackWeight(RectangleFighter target) =>
            target.IsBossMage ? 3f : target.IsGolem ? 1.75f : target.Goblin == GoblinRole.Shield ? 0.8f :
            target.Goblin != GoblinRole.None ? 0.6f : 1f;

        private void CastTaunt(int index)
        {
            var center = CorePosition(Fighters[index]);
            float radius = TauntRadiusBlocks * BlockWidth;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var enemy = Fighters[i];
                if (!enemy.IsAlive || !Opponents(index, i) || (CorePosition(enemy) - center).sqrMagnitude > radius * radius)
                    continue;
                enemy.TauntedBy = index;
                enemy.TauntedUntil = Frame + FramesPerSecond;
            }
            LastEvent = $"{Fighters[index].Name} taunted nearby enemies.";
        }

        internal Vector2 StompTip(RectangleFighter fighter, int direction, int? elapsed = null)
        {
            var spec = Spec(fighter, CombatMove.Stomp);
            float travel = spec.Reach * BlockWidth * Mathf.Clamp01(((elapsed ?? fighter.Elapsed) - spec.Startup + 1f) / StompWaveFrames);
            float x = fighter.StompOrigin.x + direction * travel;
            return Terrain?.GroundWaveTip(fighter.StompOrigin, x) ??
                new Vector2(Mathf.Clamp(x, 0, Width), fighter.StompOrigin.y);
        }

        private void CollectStompHits(int index, MoveSpec spec, List<Hit> hits)
        {
            var attacker = Fighters[index];
            if (attacker.Elapsed == spec.Startup)
            {
                if (!attacker.IsGrounded) { EndMove(attacker); return; }
                attacker.StompOrigin = new Vector2(attacker.X, attacker.Y);
                LastEvent = $"{attacker.Name} sent a shockwave along the ground.";
            }
            if (attacker.Elapsed < spec.Startup || attacker.Elapsed >= spec.Startup + StompWaveFrames) return;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var target = Fighters[i];
                if (!target.IsAlive || !target.IsGrounded || !Opponents(index, i) || (attacker.HitTargets & (1 << i)) != 0)
                    continue;
                int direction = target.X < attacker.StompOrigin.x ? -1 : 1;
                var tip = StompTip(attacker, direction);
                if ((target.X - tip.x) * direction > 0) continue;
                Vector2 floor = Terrain?.GroundWaveTip(attacker.StompOrigin, target.X) ??
                    new Vector2(target.X, attacker.StompOrigin.y);
                Vector2 groundClearance = Vector2.up * 0.12f;
                if (Mathf.Abs(floor.y - target.Y) > 0.12f ||
                    ShieldAt(attacker.StompOrigin + groundClearance, floor + groundClearance, out _) >= 0) continue;
                attacker.HitTargets |= 1 << i;
                hits.Add(new Hit { Attacker = index, Target = i, Spec = spec, Direction = direction, GroundWave = true, DirectPhysical = true });
            }
        }

        internal static int MissileCastFrames(int count) => 7 + 3 * (Math.Max(1, count) - 1);

        public bool CanTargetSpell(int caster, int target, CombatMove spell = CombatMove.MagicHit)
        {
            if (target == BossIndex && IsFinal && !BossAwake) return false;
            if (target >= 0 && target < Fighters.Count && Fighters[target].Concealed) return false;
            if (caster < 0 || caster >= Fighters.Count || target < 0 || target >= Fighters.Count ||
                !Opponents(caster, target) || !Fighters[caster].IsAlive || !Fighters[target].IsAlive || Fighters[target].IsHidden) return false;
            if (spell == CombatMove.Charm && Fighters[target].IsBossMage) return false;
            var start = CorePosition(Fighters[caster]);
            var end = CorePosition(Fighters[target]);
            return Terrain == null || Terrain.ClipBeam(start, end) == end;
        }

        private void CastCharm(int index)
        {
            var caster = Fighters[index];
            caster.Cooldowns[(int)CombatMove.Charm] = CharmRecharge;
            int selected = caster.SpellTargets[0];
            if (!CanTargetSpell(index, selected, CombatMove.Charm)) return;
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
                int damage = caster.IsBossMage ? 3 : 1 + (int)(NextCombatRoll() % 2);
                Projectiles.Add(new RectangleProjectile
                {
                    Owner = index, MissileTarget = target, X = start.x, Y = start.y,
                    VelocityX = direction.x * 22, VelocityY = direction.y * 22,
                    ExpiresAt = caster.IsBossMage ? Frame + 28 : 0,
                    Spec = new MoveSpec("Magic Missiles", 0, 0, damage: damage, projectile: true)
                });
            }
        }

        private void CastArcanePush(int index)
        {
            var caster = Fighters[index];
            var center = CorePosition(caster);
            spellBursts.Add((center, Frame, false, index));
            for (int i = 1; i < Fighters.Count; i++)
            {
                if (!CanTargetSpell(index, i)) continue;
                var target = Fighters[i];
                var offset = CorePosition(target) - center;
                if (offset.sqrMagnitude > ArcanePushRadius * ArcanePushRadius) continue;
                float weight = KnockbackWeight(target);
                target.RepelledBy = index;
                target.RepelledDirection = offset.x < 0 ? -1 : 1;
                SetForwardSpeed(target, target.RepelledDirection, Mathf.Lerp(24, 43, caster.Power) / weight);
                target.VelocityY = Mathf.Max(target.VelocityY, Mathf.Lerp(6, 13, caster.Power) / weight);
            }
            LastEvent = "Arcane Push sent a shockwave outward.";
        }

        private void ReflectPhysicalShot(RectangleProjectile shot, float dt)
        {
            Vector2 start = new Vector2(shot.X, shot.Y);
            Vector2 velocity = new Vector2(shot.VelocityX, shot.VelocityY);
            foreach (var burst in spellBursts)
            {
                if (burst.IsFireball || !Opponents(burst.Owner, shot.Owner)) continue;
                Vector2 toward = burst.Center - start;
                if (Vector2.Dot(toward, velocity) <= 0) continue;
                float time = Mathf.Clamp(Vector2.Dot(toward, velocity) / Mathf.Max(0.001f, velocity.sqrMagnitude), 0, dt);
                Vector2 contact = start + velocity * time;
                if ((burst.Center - contact).sqrMagnitude > ArcanePushRadius * ArcanePushRadius ||
                    (Terrain != null && Terrain.ClipBeam(burst.Center, contact) != contact)) continue;
                ReflectFrom(shot, burst.Owner);
                return;
            }
        }

        private void ReflectFrom(RectangleProjectile shot, int wizard)
        {
            if (!Opponents(wizard, shot.Owner)) return;
            if (shot.AppearanceOwner < 0) shot.AppearanceOwner = shot.Owner;
            if (shot.WeaponRangeLeft > 0)
            {
                var shooter = CorePosition(Fighters[shot.Owner]);
                float returnDistance = (shooter - new Vector2(shot.X, shot.Y)).magnitude;
                shot.WeaponRangeLeft = Mathf.Max(shot.WeaponRangeLeft, returnDistance + 2);
            }
            shot.Owner = wizard;
            shot.VelocityX = -shot.VelocityX;
            shot.VelocityY = -shot.VelocityY;
            LastEvent = "Arcane Push reflected a projectile.";
        }

        internal static bool IsBlink(RectangleFighter fighter) => fighter.IsWizardPlayer &&
            fighter.Move == CombatMove.Backstep;

        private void Teleport(RectangleFighter fighter)
        {
            var start = new Vector2(fighter.X, fighter.Y);
            float distance = 6f * fighter.Power;
            var delta = new Vector2(fighter.AimX, fighter.AimY) * distance;
            Vector2 end = start + delta;
            end = Terrain != null ? Terrain.ClipBlink(start, end, fighter)
                : ClipToBounds(start, end, LeftLimit(fighter), Ground, RightLimit(fighter), Height - fighter.BodyHeight);
            // A diagonal blink can end behind the stone jamb. Stop at the crossing
            // while there is still a clear path back into the original passage.
            if (GateLocked && end.x + fighter.HalfWidth >= GateX && end.x > start.x)
                end = Vector2.Lerp(start, end, (GateX - fighter.HalfWidth - start.x + 0.001f) / (end.x - start.x));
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
            if (GateLocked) RepelAtGate(fighter);
            fighter.BlinkFrame = Frame;
            fighter.BlinkOrigin = start;
            fighter.BlinkDestination = new Vector2(fighter.X, fighter.Y);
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
                if (!target.IsAlive || target.IsHidden || !Opponents(shot.Owner, shot.MissileTarget) ||
                    (shot.ExpiresAt > 0 && Frame >= shot.ExpiresAt)) return true;
                var desired = (CorePosition(target) - start).normalized * 22;
                float tracking = shot.ExpiresAt > 0 ? 5 : 18;
                velocity = Vector2.Lerp(velocity, desired, Mathf.Min(1, tracking * dt)).normalized * 22;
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
            int shield = ShieldAt(start, start + delta * limit, out float shieldFraction);
            if (shield >= 0) limit *= shieldFraction;
            if (!shot.IsFireball)
            {
                var target = Fighters[shot.MissileTarget];
                if (SpellIntersects(start, delta, target, limit, out float entry))
                {
                    hits.Add(new Hit { Attacker = shot.Owner, Target = shot.MissileTarget, Spec = shot.Spec,
                        Direction = velocity.x < 0 ? -1 : 1, MagicMissile = true, Contact = start + delta * entry });
                    return true;
                }
                if (shield >= 0)
                {
                    hits.Add(new Hit { Attacker = shot.Owner, Target = shield, Spec = shot.Spec, MiniShield = true });
                    return true;
                }
            }
            else
            {
                int direct = -1;
                bool hitShield = shield >= 0;
                for (int i = 0; i < Fighters.Count; i++)
                {
                    if (i == shot.Owner || !Fighters[i].IsAlive ||
                        !SpellIntersects(start, delta, Fighters[i], limit, out float entry)) continue;
                    limit = entry;
                    direct = i;
                    hitShield = false;
                    collided = true;
                }
                if (hitShield)
                {
                    // Keep the blast on the incoming side of the barrier.
                    ExplodeFireball(shot, start + delta * limit - delta.normalized * 0.003f, hits);
                    return true;
                }
                if (collided)
                {
                    ExplodeFireball(shot, start + delta * limit, hits, direct);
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

        private void ExplodeFireball(RectangleProjectile shot, Vector2 center, List<Hit> hits, int direct = -1)
        {
            spellBursts.Add((center, Frame, true, shot.Owner));
            var caster = Fighters[shot.Owner];
            float radius = caster.IsTurret ? VisorBlastRadius : FireballRadius;
            Vector2 blastOrigin = caster.IsTurret ? center + Vector2.up * 0.04f : center;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var target = Fighters[i];
                if (ShieldActive(target))
                {
                    var bounds = target.MiniShieldBounds;
                    Vector2 nearest = new Vector2(Clamp(center.x, bounds.xMin, bounds.xMax), Clamp(center.y, bounds.yMin, bounds.yMax));
                    if ((nearest - center).sqrMagnitude <= radius * radius &&
                        (!caster.IsTurret || Terrain.ClipBeam(blastOrigin, bounds.center) == bounds.center))
                        hits.Add(new Hit { Attacker = shot.Owner, Target = i, Spec = shot.Spec, MiniShield = true });
                }
                if (!target.IsAlive || (caster.IsBossMage && !Opponents(shot.Owner, i))) continue;
                var closest = new Vector2(Clamp(center.x, target.X - target.HalfWidth, target.X + target.HalfWidth),
                    Clamp(center.y, target.Y, target.Y + target.BodyHeight));
                Vector2 targetCenter = CorePosition(target);
                if ((closest - center).sqrMagnitude > radius * radius ||
                    (caster.IsTurret && Terrain.ClipBeam(blastOrigin, targetCenter) != targetCenter) ||
                    ShieldAt(blastOrigin, targetCenter, out _) >= 0) continue;
                var spec = shot.Spec;
                float falloff = Mathf.Clamp01((closest - center).magnitude / radius);
                // Enemy blasts should leave the player room to recover on the cave ledges.
                bool enemyBlast = caster.IsBossMage || caster.IsTurret;
                spec.Push = enemyBlast ? Mathf.Lerp(9, 4, falloff) : Mathf.Lerp(26, 15, falloff);
                spec.Launch = enemyBlast ? 4 : Mathf.Lerp(10, 5, falloff);
                hits.Add(new Hit { Attacker = shot.Owner, Target = i, Spec = spec,
                    Direction = target.X < center.x ? -1 : 1, FireballBlast = true,
                    Contact = i == direct ? center : (Vector2?)null });
            }
            LastEvent = "Fireball exploded.";
        }
    }
}
