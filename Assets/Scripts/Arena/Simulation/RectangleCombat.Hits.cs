using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private struct Hit
        {
            public Vector2? Contact;
            public int Attacker, Target;
            public MoveSpec Spec;
            public float Direction;
            public bool FireballBlast, MagicMissile, Magical, SneakAttack, GroundWave, MiniShield, DirectPhysical;
        }

        internal bool ShieldActive(RectangleFighter fighter) =>
            fighter.MiniShieldHealth > 0 && fighter.MiniShieldExpires >= Frame;

        internal static float ShieldDistance(float power) => Mathf.Lerp(0.8f, 2.6f, Mathf.InverseLerp(MinMovementPower, 1, power));

        private bool PlaceMiniShield(int index, float aimX, float aimY, float power, int frames)
        {
            var owner = Fighters[index];
            Vector2 aim = new Vector2(aimX, aimY).normalized;
            if (aim == Vector2.zero) aim = Vector2.right * owner.Facing;
            Vector2 origin = CorePosition(owner);
            Vector2 center = origin + aim * ShieldDistance(power);
            const float width = 0.48f, height = 0.96f;
            center.x = Clamp(center.x, (Terrain?.MinX ?? 0) + width * 0.5f, (Terrain?.MaxX ?? Width) - width * 0.5f);
            center.y = Clamp(center.y, (Terrain?.MinY ?? Ground) + height * 0.5f, (Terrain?.MaxY ?? Height) - height * 0.5f);
            var bounds = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            if (bounds.Contains(origin) || (Terrain != null && (!Terrain.Fits(bounds) || Terrain.ClipBeam(origin, center) != center)))
                return false;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var fighter = Fighters[i];
                if (fighter.IsAlive && Opponents(index, i) &&
                    bounds.Overlaps(new Rect(fighter.X - fighter.HalfWidth, fighter.Y, 2 * fighter.HalfWidth, fighter.BodyHeight)))
                    return false;
            }
            owner.MiniShieldBounds = bounds;
            owner.MiniShieldHealth = 5;
            owner.MiniShieldExpires = Frame + Mathf.Clamp(frames, 1, MaxMiniShieldFrames);
            return true;
        }

        private int ShieldAt(Vector2 start, Vector2 end, out float fraction, int struckShields = 0)
        {
            int shield = -1;
            fraction = 1f;
            if (start == end) return shield;
            Vector2 delta = end - start;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var owner = Fighters[i];
                var bounds = owner.MiniShieldBounds;
                if ((!ShieldActive(owner) && (struckShields & (1 << i)) == 0) ||
                    !BoxEntry(start, delta, bounds, fraction, out float entry)) continue;
                fraction = entry;
                shield = i;
            }
            return shield;
        }

        private static bool BoxEntry(Vector2 start, Vector2 delta, Rect bounds, float limit, out float entry)
        {
            entry = 0;
            return Clip(start.x, delta.x, bounds.xMin, bounds.xMax, ref entry, ref limit) &&
                Clip(start.y, delta.y, bounds.yMin, bounds.yMax, ref entry, ref limit);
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
                if (!shot.IsFireBolt) ReflectPhysicalShot(shot, dt);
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
                var terrain = weapon || shot.IsFireBolt ? Terrain : null;
                var clipped = terrain?.ClipBeam(start, end) ?? end;
                shot.X = end.x; shot.Y = end.y;
                var bounded = ClipToBounds(start, clipped, terrain?.MinX ?? 0, terrain?.MinY ?? Ground,
                    terrain?.MaxX ?? Width, terrain?.MaxY ?? Height);
                bool remove = bounded != end;
                int shield = ShieldAt(start, bounded, out float closestEntry);
                int hitIndex = -1;
                for (int t = 0; t < Fighters.Count; t++)
                {
                    var target = Fighters[t];
                    if (!target.IsAlive || !Opponents(shot.Owner, t)) continue;
                    float halfWidth = target.HalfWidth + 0.2f;
                    if (!shot.IsFireBolt && IsDodgingPhysical(target)) continue;
                    float entry = 0, limit = closestEntry;
                    if (bounded == start || !Clip(start.x, bounded.x - start.x, target.X - halfWidth, target.X + halfWidth, ref entry, ref limit) ||
                        !Clip(start.y, bounded.y - start.y, target.Y - 0.2f, target.Y + target.BodyHeight + 0.2f, ref entry, ref limit)) continue;
                    closestEntry = entry;
                    hitIndex = t;
                }
                if (hitIndex >= 0)
                {
                    hits.Add(new Hit { Attacker = shot.Owner, Target = hitIndex, Spec = shot.Spec,
                        Direction = shot.VelocityX < 0 ? -1 : 1, Magical = shot.IsFireBolt, SneakAttack = shot.SneakAttack,
                        Contact = Vector2.Lerp(start, bounded, closestEntry) });
                }
                else if (shield >= 0)
                    hits.Add(new Hit { Attacker = shot.Owner, Target = shield, Spec = shot.Spec,
                        MiniShield = true, SneakAttack = shot.SneakAttack });
                if (remove || hitIndex >= 0 || shield >= 0 || (weapon && shot.WeaponRangeLeft <= 0)) Projectiles.RemoveAt(p);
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
            if (hit.DirectPhysical && attacker.IsRepelled) return;
            if (hit.MiniShield)
            {
                if (!ShieldActive(target)) return;
                combatCues.Add(new CombatCue(target.MiniShieldBounds.center, Vector2.right * -target.Facing, Frame, CueKind.Block));
                target.MiniShieldHealth = Mathf.Max(0, target.MiniShieldHealth -
                    hit.Spec.Damage * (hit.SneakAttack ? 1.5f : 1));
                if (target.MiniShieldHealth <= 0) target.MiniShieldBrokenAt = Frame;
                LastEvent = target.MiniShieldHealth <= 0 ? "Mini Shield broke." : $"Mini Shield stopped {hit.Spec.Name}.";
                return;
            }
            if (!target.IsAlive || (target.IsBossMage && !BossAwake)) return;
            bool magical = hit.Magical || hit.FireballBlast || hit.MagicMissile;
            if (!magical && IsDodgingPhysical(target))
            {
                RecordContact(hit, CueKind.Evade, false);
                LastEvent = $"{target.Name} rolled past {hit.Spec.Name}.";
                return;
            }
            bool shield = target.Goblin == GoblinRole.Shield;
            bool front = hit.Direction * target.Facing < 0;
            if (!hit.FireballBlast && target.IsWizardPlayer && target.Move == CombatMove.FlyUp && hit.Attacker != hit.Target)
            {
                RecordContact(hit, CueKind.Evade, magical);
                LastEvent = $"{Spec(target, target.Move).Name} evaded {hit.Spec.Name}.";
                return;
            }
            bool guard = !target.IsWizardPlayer && target.Move == CombatMove.Block;
            bool facingHit = hit.Spec.Projectile ? front : (attacker.X - target.X) * target.Facing >= 0;
            bool blocking = !hit.GroundWave && !hit.FireballBlast && (!hit.MagicMissile || attacker.IsBossMage) &&
                (shield ? front : guard && target.Stun == 0 && facingHit);
            float damage = hit.Spec.Damage * (blocking ? 0.25f
                : shield && !hit.FireballBlast && !hit.MagicMissile && !hit.GroundWave ? 1.5f : 1f);
            if (attacker.Goblin != GoblinRole.None || target.Goblin != GoblinRole.None) damage = RoundCombatValue(damage);
            if (hit.SneakAttack) damage *= 1.5f;
            float healthBefore = target.Health;
            target.Health = Math.Max(0, target.Health - damage); target.HurtFlash = 4;
            if (target.IsTurret) HitTurret(target, hit);
            if (target.Goblin != GoblinRole.None && IsFinal) GoblinsAlert = true;
            RecordContact(hit, blocking ? CueKind.Block : CueKind.Hit, magical);
            if (target.IsPlayer && target.Health < healthBefore)
            {
                // Start a fresh list before adding hits to a newly simulated frame.
                playerHitsThisFrame ??= new List<(string, float)>();
                playerHitsThisFrame.Add((hit.Spec.Name, healthBefore - target.Health));
            }
            if (blocking)
            {
                if (hit.Target == ActiveIndex) LastPlayerBlockFrame = Frame;
                LastEvent = $"{target.Name} blocked {hit.Spec.Name} ({damage} damage).";
                return;
            }
            bool armored = !hit.FireballBlast && !hit.GroundWave && target.Move != CombatMove.None && Spec(target, target.Move).Unstoppable;
            bool counter = target.Move != CombatMove.None && target.Elapsed < Spec(target, target.Move).Startup && !armored;
            bool stuns = target.IsAlive && !armored && hit.Spec.Stun > 0 && RollStun();
            bool heavyPlayerImpact = attacker.IsPlayer && attacker.Class == FighterClass.Barbarian &&
                attacker.Move is CombatMove.Heavy or CombatMove.DashKick;
            if (!armored || !target.IsAlive)
            {
                EndMove(target);
                if (stuns) target.Stun = Math.Max(target.Stun, hit.Spec.Stun);
                else if (!target.IsAlive) target.Stun = 0;
            }
            if (!armored || !target.IsAlive || heavyPlayerImpact)
            {
                float weight = attacker.IsPlayer ? KnockbackWeight(target) : 1f;
                if (hit.Spec.Push > 0) SetForwardSpeed(target, hit.Direction, hit.Spec.Push / weight);
                if (hit.Spec.Launch > 0) target.VelocityY = Math.Max(target.VelocityY, hit.Spec.Launch / weight);
            }
            if (attacker.IsBossMage && attacker.Move == CombatMove.Grab && hit.DirectPhysical && target.IsAlive)
            {
                target.HeldBy = hit.Attacker;
                target.ThrowAt = Frame + 7;
                target.Stun = 7;
                target.VelocityX = target.VelocityY = 0;
            }
            if (hit.GroundWave)
            {
                LastEvent = $"{target.Name} was knocked back by Stomp.";
                return;
            }
            string stunText = stuns ? $" Stunned for {target.Stun} frames." : "";
            LastEvent = !target.IsAlive ? $"{target.Name} defeated." : counter
                ? $"COUNTER! {target.Name}'s wind-up cancelled.{stunText}"
                : $"{target.Name} took {damage} damage.{stunText}{(armored ? " Unstoppable attack continues." : "")}";
        }

        private void RecordContact(Hit hit, CueKind kind, bool magic)
        {
            var target = Fighters[hit.Target];
            float direction = hit.Direction != 0 ? hit.Direction : Fighters[hit.Attacker].Facing;
            direction = Mathf.Sign(direction);
            var point = hit.Contact ?? (CorePosition(target) - Vector2.right * (target.HalfWidth * direction));
            if (hit.GroundWave) point.y = target.Y + 0.12f;
            combatCues.Add(new CombatCue(point, Vector2.right * direction, Frame, kind, magic));
        }

        private void RecordMoveCues(HashSet<RectangleFighter> stunnedThisFrame)
        {
            foreach (var fighter in Fighters)
            {
                if (!fighter.IsPlayer || !fighter.IsAlive || fighter.Move == CombatMove.None ||
                    stunnedThisFrame.Contains(fighter)) continue;
                var move = fighter.Move;
                var spec = Spec(fighter, move);
                var travel = new Vector2(fighter.X, fighter.Y) - fighter.FrameOrigin;
                bool rush = move is CombatMove.Dash or CombatMove.DashKick or CombatMove.Dodge or CombatMove.Heavy or CombatMove.Jump or CombatMove.FlyUp
                    || move == CombatMove.Backstep && !fighter.IsWizardPlayer;
                if (rush && fighter.Elapsed == 1 && travel.sqrMagnitude > 0.012f)
                {
                    bool dust = fighter.GroundedAtFrameStart;
                    var point = fighter.FrameOrigin + Vector2.up * (dust ? 0.10f : 0.50f);
                    Vector2 direction = dust ? new Vector2(-travel.normalized.x, 0) : -travel.normalized;
                    combatCues.Add(new CombatCue(point, direction, Frame, dust ? CueKind.LaunchDust : CueKind.AirTrail,
                        move == CombatMove.FlyUp));
                }
                if (fighter.Elapsed == spec.Startup && (move is CombatMove.Stomp or CombatMove.Sweep))
                {
                    var foot = new Vector2(fighter.X + fighter.Facing * fighter.HalfWidth, fighter.Y + 0.08f);
                    combatCues.Add(new CombatCue(foot, Vector2.right * fighter.Facing, Frame, CueKind.Dust));
                }
                if (move != CombatMove.Stomp && !spec.Projectile && spec.Damage > 0 && fighter.Elapsed == spec.Startup + spec.Active - 1 &&
                    fighter.HitTargets == 0 && fighter.ShieldHitTargets == 0)
                {
                    Rect strike = MeleeBounds(fighter, spec);
                    float tip = fighter.Facing > 0 ? strike.xMax : strike.xMin;
                    var origin = new Vector2(fighter.X, strike.center.y);
                    var end = new Vector2(tip, strike.center.y);
                    end = Terrain?.ClipBeam(origin, end) ?? end;
                    combatCues.Add(new CombatCue(end, Vector2.right * fighter.Facing, Frame, CueKind.Miss));
                }
            }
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
