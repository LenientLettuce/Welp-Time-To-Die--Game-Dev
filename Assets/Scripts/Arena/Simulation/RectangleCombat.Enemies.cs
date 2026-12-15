using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private void AimLaserAtTarget(RectangleFighter fighter)
        {
            if (!IsTargetablePlayer(fighter.AttackTarget)) return;
            Vector2 offset = CorePosition(Fighters[fighter.AttackTarget]) - CorePosition(fighter);
            SetAim(fighter, offset.x, offset.y);
        }

        private int EnemyTarget(int enemyIndex)
        {
            var enemy = Fighters[enemyIndex];
            if (enemy.TauntedUntil > Frame && IsTargetablePlayer(enemy.TauntedBy)) return enemy.TauntedBy;
            if (HasLivingPartner && IsTargetablePlayer(0) && IsTargetablePlayer(PartnerIndex))
            {
                Vector2 center = CorePosition(enemy);
                float first = (CorePosition(Fighters[0]) - center).sqrMagnitude;
                float second = (CorePosition(Fighters[PartnerIndex]) - center).sqrMagnitude;
                return first <= second ? 0 : PartnerIndex;
            }
            if (IsTargetablePlayer(ActiveIndex)) return ActiveIndex;
            int teammate = ActiveIndex == 0 ? PartnerIndex : 0;
            return IsTargetablePlayer(teammate) ? teammate : -1;
        }

        private bool IsTargetablePlayer(int index) =>
            index >= 0 && index < Fighters.Count && Fighters[index].IsAlive && !Fighters[index].IsHidden;

        public void PlanEnemies()
        {
            if (Finished) return;
            int first = IsFinal ? Fighters.Count - 2 : 1;
            bool golemPair = Fighters.Count >= 3 && Fighters[first].IsGolem && Fighters[first + 1].IsGolem &&
                Fighters[first].IsAlive && Fighters[first + 1].IsAlive && !Fighters[first].Charmed && !Fighters[first + 1].Charmed;
            golemPair = golemPair && EnemyTarget(first) >= 0 && EnemyTarget(first) == EnemyTarget(first + 1);
            if (golemPair) PlanGolemPair(first, Fighters[EnemyTarget(first)]);
            for (int i = 1; i < Fighters.Count; i++)
            {
                var enemy = Fighters[i];
                if (enemy.IsPlayer || !enemy.IsReady) continue;
                if (enemy.IsTurret) { PlanTurret(i); continue; }
                if (enemy.Charmed) { PlanCharmedFighter(i); continue; }
                if (enemy.IsBossMage) { PlanMage(i); continue; }
                if (enemy.Goblin != GoblinRole.None || (golemPair && enemy.IsGolem)) continue;
                int target = EnemyTarget(i);
                if (target < 0) continue;
                var player = Fighters[target];
                float dx = player.X - enemy.X;
                if (TacticalEnemies)
                {
                    Start(i, ChooseEnemyMove(i, dx, player), dx, 0);
                    continue;
                }
                CombatMove ranged = ChooseGolemRangedMove(i, player);
                if (ranged != CombatMove.None)
                {
                    Start(i, ranged, dx, 0);
                    continue;
                }
                CombatMove move = Math.Abs(dx) > 3.1f ? CombatMove.Move
                    : enemy.Cooldowns[(int)CombatMove.Heavy] == 0 ? CombatMove.Heavy
                    : enemy.Cooldowns[(int)CombatMove.Punch] == 0 ? CombatMove.Punch : CombatMove.Wait;
                if (Terrain != null && enemy.IsGrounded && enemy.Cooldowns[(int)CombatMove.Jump] == 0 &&
                    (player.Y > enemy.Y + 1.2f || !Terrain.Fits(enemy.X + Math.Sign(dx) * 0.65f, enemy.Y + 1.01f, enemy)))
                    move = CombatMove.Jump;
                Start(i, move, dx, 0);
            }
            PlanGoblins();
        }

        private void PlanGolemPair(int first, RectangleFighter player)
        {
            // Let the farther golem cover the approach while the closer one keeps the player busy.
            int near = Math.Abs(player.X - Fighters[first].X) <= Math.Abs(player.X - Fighters[first + 1].X) ? first : first + 1;
            int far = near == first ? first + 1 : first;
            var partner = Fighters[near];
            if (!IsGolemRangedMove(partner.Move) && !IsGolemRangedMove(Fighters[far].Move) &&
                partner.Stun == 0 && Math.Abs(player.X - partner.X) <= 6f)
            {
                var ranged = ChooseGolemRangedMove(far, player);
                if (ranged != CombatMove.None)
                    Start(far, ranged, player.X - Fighters[far].X, 0);
            }

            PlanGolemPressure(near, far, player);
            PlanGolemPressure(far, near, player);
        }

        private void PlanGolemPressure(int index, int partnerIndex, RectangleFighter player)
        {
            var golem = Fighters[index];
            if (!golem.IsReady) return;
            var partner = Fighters[partnerIndex];
            float dx = player.X - golem.X;
            int facing = dx < 0 ? -1 : 1;
            float distance = Math.Abs(dx);
            float partnerDistance = (player.X - partner.X) * facing;
            bool clear = Terrain == null || Terrain.ClearStrike(golem, player);

            // If the player gets past both golems, the trailing golem tries to leap across and restore the flank.
            if (partnerDistance > 0 && partnerDistance < distance && distance <= 5f &&
                !IsGolemRangedMove(partner.Move) && CanStart(index, CombatMove.Jump) &&
                (facing > 0 ? RightLimit(golem) - player.X : player.X - LeftLimit(golem)) > BodySpacing &&
                (Terrain == null || Terrain.Fits(golem.X + facing * 0.65f, golem.Y + golem.BodyHeight, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            if (clear && OverlapHeight(golem, player, 0.2f))
            {
                if (distance < Spec(golem, CombatMove.Punch).Reach + golem.HalfWidth + player.HalfWidth &&
                    (partner.Move != CombatMove.Punch || golem.Cooldowns[(int)CombatMove.Kick] > 0) &&
                    Start(index, CombatMove.Punch, dx, 0)) return;
                if (distance < Spec(golem, CombatMove.Kick).Reach + golem.HalfWidth + player.HalfWidth &&
                    Start(index, CombatMove.Kick, dx, 0)) return;
                if (distance < 6f && distance >= 4f && golem.IsGrounded && !IsGolemRangedMove(partner.Move) &&
                    Start(index, CombatMove.DashKick, dx, 0)) return;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(golem.X, golem.Y + 0.5f, golem) &&
                ((player.IsGrounded && player.Y > golem.Y + 1.2f) ||
                    !Terrain.Fits(golem.X + facing * 0.65f, golem.Y + 1.01f, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            Start(index, distance > 2.4f || !clear ? CombatMove.Move : CombatMove.Wait, dx, 0);
        }

        private CombatMove ChooseGolemRangedMove(int index, RectangleFighter player)
        {
            var enemy = Fighters[index];
            if (!enemy.IsGolem) return CombatMove.None;
            Vector2 core = CorePosition(enemy), target = CorePosition(player);
            float distance = Vector2.Distance(core, target);
            if (Math.Abs(core.x - target.x) <= 3.1f && OverlapHeight(enemy, player, 0.2f))
                return CombatMove.None;
            if (distance <= LaserRange(enemy) && CanStart(index, CombatMove.CoreLaser) &&
                (Terrain == null || Terrain.ClipBeam(core, target) == target))
                return CombatMove.CoreLaser;
            return distance <= 2 * LaserRange(enemy) && CanStart(index, CombatMove.RaiseRock)
                ? CombatMove.RaiseRock : CombatMove.None;
        }

        private CombatMove ChooseEnemyMove(int index, float dx, RectangleFighter player)
        {
            var enemy = Fighters[index];
            float distance = Math.Abs(dx);
            int facing = dx < 0 ? -1 : 1;
            bool clearStrike = Terrain == null || Terrain.ClearStrike(enemy, player);
            bool inHeight = OverlapHeight(player, enemy, 0.2f);
            float reachPadding = player.HalfWidth + enemy.HalfWidth;
            var playerMove = Spec(player, player.Move);
            int untilHit = playerMove.Startup - player.Elapsed;
            bool underThreat = inHeight && clearStrike && playerMove.Damage > 0 && !playerMove.Projectile
                && player.Facing == -facing && untilHit > -playerMove.Active && untilHit <= 5
                && (player.HitTargets & (1 << index)) == 0
                && distance < playerMove.Reach + reachPadding + (player.Move == CombatMove.DashKick ? 1.5f : 0);
            if (underThreat && CanStart(index, CombatMove.Block))
                return CombatMove.Block;

            CombatMove ranged = ChooseGolemRangedMove(index, player);
            if (ranged != CombatMove.None) return ranged;

            if (clearStrike && inHeight)
            {
                var heavy = Spec(enemy, CombatMove.Heavy);
                bool recovering = playerMove.Damage > 0 && player.Elapsed >= playerMove.Startup + playerMove.Active;
                if (distance < heavy.Reach + reachPadding && CanStart(index, CombatMove.Heavy)
                    && (player.Move == CombatMove.Block || (recovering && player.Remaining >= heavy.Startup - 1)))
                    return CombatMove.Heavy;

                if (distance < 2.6f && CanStart(index, CombatMove.Punch)) return CombatMove.Punch;
                if (distance < 4f && CanStart(index, CombatMove.Kick)) return CombatMove.Kick;
                if (distance >= 4f && distance < 6f && enemy.IsGrounded && CanStart(index, CombatMove.DashKick)
                    && (Terrain == null || Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                    return CombatMove.DashKick;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(enemy.X, enemy.Y + 0.5f, enemy)
                && ((player.IsGrounded && player.Y > enemy.Y + 1.2f)
                    || !Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                return CombatMove.Jump;

            // Keep striking distance while attacks recharge or the player lands.
            return distance > 2.4f || !clearStrike ? CombatMove.Move : CombatMove.Wait;
        }

        private float LaserRange(RectangleFighter fighter) =>
            Spec(fighter, CombatMove.CoreLaser).Reach * (Terrain?.BlockWidth ?? 1);

        internal Vector2 LaserEnd(RectangleFighter fighter) => LaserEnd(fighter, out _);

        private Vector2 LaserEnd(RectangleFighter fighter, out int shield)
        {
            Vector2 start = CorePosition(fighter);
            Vector2 end = start + new Vector2(fighter.AimX, fighter.AimY) * LaserRange(fighter);
            end = Terrain?.ClipBeam(start, end) ?? end;
            shield = ShieldAt(start, end, out float entry);
            return Vector2.Lerp(start, end, entry);
        }

        private void StepGolemRangedAttack(int index, MoveSpec spec, List<Hit> hits)
        {
            var attacker = Fighters[index];
            bool raisingRock = attacker.Move == CombatMove.RaiseRock;
            if (raisingRock)
            {
                attacker.RockSpikeUntil = Frame + RockSpikeFrames;
                RockSpikeRaisedThisFrame = true;
            }
            if (attacker.HitTargets != 0) return;

            Rect spike = attacker.RockSpike;
            Vector2 start = CorePosition(attacker);
            int shield = -1;
            Vector2 end = raisingRock ? start : LaserEnd(attacker, out shield);
            if (raisingRock)
                shield = Fighters.FindIndex(owner => ShieldActive(owner) && owner.MiniShieldBounds.Overlaps(spike));
            if (shield >= 0 && (attacker.ShieldHitTargets & (1 << shield)) == 0)
            {
                attacker.ShieldHitTargets |= 1 << shield;
                hits.Add(new Hit { Attacker = index, Target = shield, Spec = spec, MiniShield = true, Magical = true });
            }
            int targetIndex = attacker.AttackTarget;
            if (!IsTargetablePlayer(targetIndex)) return;
            var player = Fighters[targetIndex];
            float left = player.X - player.HalfWidth, right = player.X + player.HalfWidth;
            float top = player.Y + player.BodyHeight;
            bool hit = raisingRock
                ? left < spike.xMax && right > spike.xMin && player.Y < spike.yMax && top > spike.yMin
                : end != start && SegmentHitsBox(start.x, start.y, end.x, end.y, left, player.Y, right, top);
            if (!hit) return;

            attacker.HitTargets |= 1 << targetIndex;
            float direction = raisingRock ? (player.X < spike.center.x ? -1 : 1) : attacker.Facing;
            hits.Add(new Hit { Attacker = index, Target = targetIndex, Spec = spec, Direction = direction, Magical = true });
        }
    }
}
