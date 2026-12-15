using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private void AimLaserAtPlayer(RectangleFighter fighter)
        {
            Vector2 offset = CorePosition(Player) - CorePosition(fighter);
            SetAim(fighter, offset.x, offset.y);
        }

        public void PlanEnemies()
        {
            if (Finished) return;
            bool golemPair = Fighters.Count >= 3 && Fighters[1].IsGolem && Fighters[2].IsGolem &&
                Fighters[1].IsAlive && Fighters[2].IsAlive && !Fighters[1].Charmed && !Fighters[2].Charmed;
            if (golemPair) PlanGolemPair();
            for (int i = 1; i < Fighters.Count; i++)
            {
                var enemy = Fighters[i];
                if (enemy.IsPlayer || !enemy.IsReady) continue;
                if (enemy.Charmed) { PlanCharmedFighter(i); continue; }
                if (enemy.Goblin != GoblinRole.None || (golemPair && i <= 2)) continue;
                float dx = Player.X - enemy.X;
                if (TacticalEnemies)
                {
                    Start(i, ChooseEnemyMove(i, dx), dx, 0);
                    continue;
                }
                CombatMove ranged = ChooseGolemRangedMove(i);
                if (ranged != CombatMove.None)
                {
                    Start(i, ranged, dx, 0);
                    continue;
                }
                CombatMove move = Math.Abs(dx) > 3.1f ? CombatMove.Move
                    : enemy.Cooldowns[(int)CombatMove.Heavy] == 0 ? CombatMove.Heavy
                    : enemy.Cooldowns[(int)CombatMove.Punch] == 0 ? CombatMove.Punch : CombatMove.Wait;
                if (Terrain != null && enemy.IsGrounded && enemy.Cooldowns[(int)CombatMove.Jump] == 0 &&
                    (Player.Y > enemy.Y + 1.2f || !Terrain.Fits(enemy.X + Math.Sign(dx) * 0.65f, enemy.Y + 1.01f, enemy)))
                    move = CombatMove.Jump;
                Start(i, move, dx, 0);
            }
            PlanGoblins();
        }

        private void PlanGolemPair()
        {
            // Let the farther golem cover the approach while the closer one keeps the player busy.
            int near = Math.Abs(Player.X - Fighters[1].X) <= Math.Abs(Player.X - Fighters[2].X) ? 1 : 2;
            int far = 3 - near;
            var partner = Fighters[near];
            if (!IsGolemRangedMove(partner.Move) && !IsGolemRangedMove(Fighters[far].Move) &&
                partner.Stun == 0 && Math.Abs(Player.X - partner.X) <= 6f)
            {
                var ranged = ChooseGolemRangedMove(far);
                if (ranged != CombatMove.None)
                    Start(far, ranged, Player.X - Fighters[far].X, 0);
            }

            PlanGolemPressure(near, far);
            PlanGolemPressure(far, near);
        }

        private void PlanGolemPressure(int index, int partnerIndex)
        {
            var golem = Fighters[index];
            if (!golem.IsReady) return;
            var partner = Fighters[partnerIndex];
            float dx = Player.X - golem.X;
            int facing = dx < 0 ? -1 : 1;
            float distance = Math.Abs(dx);
            float partnerDistance = (Player.X - partner.X) * facing;
            bool clear = Terrain == null || Terrain.ClearStrike(golem, Player);

            // If the player gets past both golems, the trailing golem tries to leap across and restore the flank.
            if (partnerDistance > 0 && partnerDistance < distance && distance <= 5f &&
                !IsGolemRangedMove(partner.Move) && CanStart(index, CombatMove.Jump) &&
                (facing > 0 ? RightLimit(golem) - Player.X : Player.X - LeftLimit(golem)) > BodySpacing &&
                (Terrain == null || Terrain.Fits(golem.X + facing * 0.65f, golem.Y + golem.BodyHeight, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            if (clear && OverlapHeight(golem, Player, 0.2f))
            {
                if (distance < Spec(golem, CombatMove.Punch).Reach + golem.HalfWidth + Player.HalfWidth &&
                    (partner.Move != CombatMove.Punch || golem.Cooldowns[(int)CombatMove.Kick] > 0) &&
                    Start(index, CombatMove.Punch, dx, 0)) return;
                if (distance < Spec(golem, CombatMove.Kick).Reach + golem.HalfWidth + Player.HalfWidth &&
                    Start(index, CombatMove.Kick, dx, 0)) return;
                if (distance < 6f && distance >= 4f && golem.IsGrounded && !IsGolemRangedMove(partner.Move) &&
                    Start(index, CombatMove.DashKick, dx, 0)) return;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(golem.X, golem.Y + 0.5f, golem) &&
                ((Player.IsGrounded && Player.Y > golem.Y + 1.2f) ||
                    !Terrain.Fits(golem.X + facing * 0.65f, golem.Y + 1.01f, golem)))
            {
                Start(index, CombatMove.Jump, dx, 0);
                return;
            }

            Start(index, distance > 2.4f || !clear ? CombatMove.Move : CombatMove.Wait, dx, 0);
        }

        private CombatMove ChooseGolemRangedMove(int index)
        {
            var enemy = Fighters[index];
            if (!enemy.IsGolem) return CombatMove.None;
            Vector2 core = CorePosition(enemy), target = CorePosition(Player);
            float distance = Vector2.Distance(core, target);
            if (Math.Abs(core.x - target.x) <= 3.1f && OverlapHeight(enemy, Player, 0.2f))
                return CombatMove.None;
            if (distance <= LaserRange(enemy) && CanStart(index, CombatMove.CoreLaser) &&
                (Terrain == null || Terrain.ClipBeam(core, target) == target))
                return CombatMove.CoreLaser;
            return distance <= 2 * LaserRange(enemy) && CanStart(index, CombatMove.RaiseRock)
                ? CombatMove.RaiseRock : CombatMove.None;
        }

        private CombatMove ChooseEnemyMove(int index, float dx)
        {
            var enemy = Fighters[index];
            float distance = Math.Abs(dx);
            int facing = dx < 0 ? -1 : 1;
            bool clearStrike = Terrain == null || Terrain.ClearStrike(enemy, Player);
            bool inHeight = OverlapHeight(Player, enemy, 0.2f);
            float reachPadding = Player.HalfWidth + enemy.HalfWidth;
            var playerMove = Spec(Player, Player.Move);
            int untilHit = playerMove.Startup - Player.Elapsed;
            bool underThreat = inHeight && clearStrike && playerMove.Damage > 0 && !playerMove.Projectile
                && Player.Facing == -facing && untilHit > -playerMove.Active && untilHit <= 5
                && (Player.HitTargets & (1 << index)) == 0
                && distance < playerMove.Reach + reachPadding + (Player.Move == CombatMove.DashKick ? 1.5f : 0);
            if (underThreat && CanStart(index, CombatMove.Block))
                return CombatMove.Block;

            CombatMove ranged = ChooseGolemRangedMove(index);
            if (ranged != CombatMove.None) return ranged;

            if (clearStrike && inHeight)
            {
                var heavy = Spec(enemy, CombatMove.Heavy);
                bool recovering = playerMove.Damage > 0 && Player.Elapsed >= playerMove.Startup + playerMove.Active;
                if (distance < heavy.Reach + reachPadding && CanStart(index, CombatMove.Heavy)
                    && (Player.Move == CombatMove.Block || (recovering && Player.Remaining >= heavy.Startup - 1)))
                    return CombatMove.Heavy;

                if (distance < 2.6f && CanStart(index, CombatMove.Punch)) return CombatMove.Punch;
                if (distance < 4f && CanStart(index, CombatMove.Kick)) return CombatMove.Kick;
                if (distance >= 4f && distance < 6f && enemy.IsGrounded && CanStart(index, CombatMove.DashKick)
                    && (Terrain == null || Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                    return CombatMove.DashKick;
            }

            if (Terrain != null && CanStart(index, CombatMove.Jump) && Terrain.Fits(enemy.X, enemy.Y + 0.5f, enemy)
                && ((Player.IsGrounded && Player.Y > enemy.Y + 1.2f)
                    || !Terrain.Fits(enemy.X + facing * 0.65f, enemy.Y + 1.01f, enemy)))
                return CombatMove.Jump;

            // Keep striking distance while attacks recharge or the player lands.
            return distance > 2.4f || !clearStrike ? CombatMove.Move : CombatMove.Wait;
        }

        private float LaserRange(RectangleFighter fighter) =>
            Spec(fighter, CombatMove.CoreLaser).Reach * (Terrain?.BlockWidth ?? 1);

        internal Vector2 LaserEnd(RectangleFighter fighter)
        {
            Vector2 start = CorePosition(fighter);
            Vector2 end = start + new Vector2(fighter.AimX, fighter.AimY) * LaserRange(fighter);
            return Terrain?.ClipBeam(start, end) ?? end;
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
            Vector2 end = raisingRock ? start : LaserEnd(attacker);
            var player = Player;
            float left = player.X - player.HalfWidth, right = player.X + player.HalfWidth;
            float top = player.Y + player.BodyHeight;
            bool hit = raisingRock
                ? left < spike.xMax && right > spike.xMin && player.Y < spike.yMax && top > spike.yMin
                : end != start && SegmentHitsBox(start.x, start.y, end.x, end.y, left, player.Y, right, top);
            if (!hit) return;

            attacker.HitTargets |= 1 << ActiveIndex;
            float direction = raisingRock ? (player.X < spike.center.x ? -1 : 1) : attacker.Facing;
            hits.Add(new Hit { Attacker = index, Target = ActiveIndex, Spec = spec, Direction = direction });
        }
    }
}
