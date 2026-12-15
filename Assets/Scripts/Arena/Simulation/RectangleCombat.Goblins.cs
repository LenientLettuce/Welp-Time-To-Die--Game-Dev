using System;
using System.Collections.Generic;
using UnityEngine;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        private const int ShieldDelayFrames = 12;
        private const int GoblinThrowGraceFrames = 18;
        private const int WeaponReturnFrames = FramesPerSecond * 3 / 2;
        private const float ThrowRange = 12;
        private int ShieldIndex => IsFinal ? 4 : PartnerIndex < 0 ? 3 : 4;
        private int goblinTunnel = -1;
        private float shieldFollowTarget;
        private Queue<(int DueFrame, float X)> shieldFollowTargets;

        internal bool HasFinishPoint { get; private set; }
        // Both golems and any partner occupy fixed slots before the trio is added.
        internal bool GoblinsPending => HasFinishPoint && Fighters.Count == ShieldIndex;
        internal float FinishX => RightLimit(Player);
        internal float FinishGroundY => Terrain.Surface(FinishX);

        internal void SetUpMapEncounter()
        {
            HasFinishPoint = Terrain != null;
            if (Terrain != null) goblinTunnel = Terrain.LongestTunnel();
        }

        private static int RoundCombatValue(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

        private static float MovementMultiplier(RectangleFighter fighter) => fighter.Goblin switch
        {
            GoblinRole.Shield => 1.5f * GolemSpeedMultiplier,
            GoblinRole.Spear => 2f * GolemSpeedMultiplier,
            GoblinRole.Axe => 2.2f * GolemSpeedMultiplier,
            _ => fighter.IsGolem ? GolemSpeedMultiplier : fighter.IsRoguePlayer ? 1.25f * (fighter.IsHidden ? 0.75f : 1f) : 1f
        };

        private static MoveSpec GoblinSpec(RectangleFighter fighter, CombatMove move)
        {
            int golemPunch = BaseSpec(fighter, CombatMove.Punch).Damage * 3 / 2;
            int weaponDamage = fighter.Goblin == GoblinRole.Axe ? RoundCombatValue(golemPunch * 2.2f) : golemPunch;
            return move switch
            {
                CombatMove.Move => new MoveSpec("Step", 0, fighter.Goblin == GoblinRole.Shield ? 1 : 4),
                CombatMove.Backstep => new MoveSpec("Backstep", 0, 4, 8),
                CombatMove.ShieldBash => new MoveSpec("Shield bash", 7, 14, 16, RoundCombatValue(golemPunch * 0.5f), 1f, 4, 3),
                CombatMove.SpearThrust => new MoveSpec("Spear thrust", 7, 14, 15, weaponDamage, 2.8f, 2, 4),
                CombatMove.AxeSwing => new MoveSpec("Axe swing", 6, 12, 13, weaponDamage, 1.2f, 3, 4),
                CombatMove.ThrowWeapon => new MoveSpec(fighter.Goblin == GoblinRole.Axe ? "Throw axe" : "Throw spear",
                    9, 15, WeaponReturnFrames, weaponDamage, ThrowRange, 2, 3, projectile: true),
                CombatMove.UnarmedPunch => new MoveSpec("Unarmed punch", 3, 8, 10,
                    RoundCombatValue(weaponDamage * 0.1f), 0.65f),
                _ => BaseSpec(fighter, move)
            };
        }

        private bool IsGoblinMoveAvailable(RectangleFighter fighter, CombatMove move)
        {
            return move switch
            {
                CombatMove.Wait or CombatMove.Move => true,
                CombatMove.Jump => fighter.Goblin == GoblinRole.Axe,
                CombatMove.Backstep => fighter.Goblin == GoblinRole.Spear,
                CombatMove.ShieldBash => fighter.Goblin == GoblinRole.Shield &&
                    (fighter.Charmed || !Fighters.Exists(other =>
                        other != fighter && other.Goblin != GoblinRole.None && other.IsAlive && !other.Charmed)),
                CombatMove.SpearThrust => fighter.Goblin == GoblinRole.Spear && fighter.HasWeapon(Frame),
                CombatMove.AxeSwing => fighter.Goblin == GoblinRole.Axe && fighter.HasWeapon(Frame),
                CombatMove.ThrowWeapon => fighter.Goblin != GoblinRole.Shield && fighter.HasWeapon(Frame) &&
                    fighter.FirstSawPlayerAt >= 0 && Frame - fighter.FirstSawPlayerAt >= GoblinThrowGraceFrames &&
                    !Fighters.Exists(ally => ally != fighter && ally.Goblin != GoblinRole.None && ally.IsAlive &&
                        ally.Move == CombatMove.ThrowWeapon),
                CombatMove.UnarmedPunch => fighter.Goblin != GoblinRole.Shield && !fighter.HasWeapon(Frame),
                _ => false
            };
        }

        private bool TrySpawnGoblins()
        {
            if (!GoblinsPending || Lost) return false;
            var explorer = goblinTunnel < 0 ? null : Fighters.Find(fighter =>
                fighter.IsPlayer && fighter.IsAlive && Terrain.CanReveal(goblinTunnel, fighter));
            if (explorer == null && !AtExit) return false;

            int facing = explorer != null && explorer.X < Terrain.TunnelMidpoint(goblinTunnel) ? -1 : 1;
            var (shield, spear, axe) = GoblinTrio(facing);
            if (explorer != null && Terrain.TryPlaceGoblinTrio(goblinTunnel, facing, shield, spear, axe))
            {
                Fighters.Add(shield);
                Fighters.Add(spear);
                Fighters.Add(axe);
                LastEvent = "A goblin trio emerges in the secret corridor.";
            }
            else
            {
                // Bypassing the tunnel (or a map without a usable tunnel) must still be winnable.
                if (!AtExit) return false;
                PlaceExitGuard(shield, 4);
                PlaceExitGuard(spear, 6);
                PlaceExitGuard(axe, 8);
                LastEvent = "Three goblins guard the exit.";
            }
            shieldFollowTarget = shield.X;
            return true;
        }

        private void PlaceExitGuard(RectangleFighter guard, float distance)
        {
            float x = FinishX - distance;
            var spawn = Terrain.GroundedSpawn(x, Terrain.Surface(x), guard, Fighters, Fighters.Count);
            guard.X = spawn.x;
            guard.Y = spawn.y;
            guard.Facing = 1;
            Fighters.Add(guard);
        }

        private static (RectangleFighter, RectangleFighter, RectangleFighter) GoblinTrio(int facing) =>
            (NewGoblin(GoblinRole.Shield, "Shield goblin", 8, facing),
             NewGoblin(GoblinRole.Spear, "Spear goblin", 6, facing),
             NewGoblin(GoblinRole.Axe, "Axe goblin", 6, facing));

        private static RectangleFighter NewGoblin(GoblinRole role, string name, int hp, int facing)
            => new RectangleFighter
            {
                Goblin = role, Name = name, MaxHealth = hp, Health = hp,
                Facing = facing, TerrainGrounded = true
            };

        private void RecordShieldFollow()
        {
            if (IsFinal && !GoblinsAlert) return;
            if (Fighters.Count < ShieldIndex + 3 || !Fighters[ShieldIndex].IsAlive || Fighters[ShieldIndex].Goblin != GoblinRole.Shield) return;
            shieldFollowTargets ??= new Queue<(int DueFrame, float X)>();
            int target = EnemyTarget(ShieldIndex);
            if (target >= 0) shieldFollowTargets.Enqueue((Frame + ShieldDelayFrames, Fighters[target].X));
        }

        private void UpdateShieldFollow()
        {
            while (shieldFollowTargets != null && shieldFollowTargets.Count > 0 &&
                shieldFollowTargets.Peek().DueFrame <= Frame)
                shieldFollowTarget = shieldFollowTargets.Dequeue().X;
        }

        private void PlanGoblins()
        {
            if (Fighters.Count < ShieldIndex + 3 || Fighters[ShieldIndex].Goblin != GoblinRole.Shield) return;
            if (IsFinal && !GoblinsAlert)
            {
                for (int i = ShieldIndex; i < ShieldIndex + 3; i++)
                    if (Fighters[i].IsAlive && VisibleTarget(i, ThrowRange) >= 0) GoblinsAlert = true;
                if (!GoblinsAlert) return;
            }
            UpdateShieldFollow();
            var shield = Fighters[ShieldIndex];
            int shieldTarget = EnemyTarget(ShieldIndex);
            if (shield.IsReady && !shield.Charmed && shieldTarget >= 0)
            {
                var target = Fighters[shieldTarget];
                float aim = target.X - shield.X;
                float follow = (shield.TauntedUntil <= Frame ? shieldFollowTarget : target.X) - shield.X;
                if (CanStrike(ShieldIndex, CombatMove.ShieldBash, target))
                    Start(ShieldIndex, CombatMove.ShieldBash, aim, 0);
                else if (Math.Abs(follow) > 1.25f)
                    StartGoblinStep(ShieldIndex, shieldFollowTarget - Math.Sign(follow) * 1.15f, follow);
                else if (Math.Abs(follow) > 0.01f) shield.Facing = Math.Sign(follow);
            }
            PlanGoblinAttacker(ShieldIndex + 1, CombatMove.SpearThrust, shield);
            PlanGoblinAttacker(ShieldIndex + 2, CombatMove.AxeSwing, shield);
        }

        private bool CanStrike(int index, CombatMove move, RectangleFighter target)
        {
            var fighter = Fighters[index];
            float distance = Math.Abs(target.X - fighter.X);
            return CanStart(index, move) && distance < Spec(fighter, move).Reach + fighter.HalfWidth + target.HalfWidth &&
                OverlapHeight(fighter, target, 0.2f) && (Terrain == null || Terrain.ClearStrike(fighter, target));
        }

        private bool HasShieldCover(RectangleFighter attacker, RectangleFighter target)
        {
            if (!attacker.IsPlayer || target.Goblin is not (GoblinRole.Spear or GoblinRole.Axe) || Fighters.Count < ShieldIndex + 3)
                return false;
            var shield = Fighters[ShieldIndex];
            float shieldDistance = (shield.X - attacker.X) * attacker.Facing;
            float targetDistance = (target.X - attacker.X) * attacker.Facing;
            return shield.Goblin == GoblinRole.Shield && shield.IsAlive && !shield.Charmed && shield.Facing == -attacker.Facing &&
                shieldDistance > 0 && shieldDistance < targetDistance &&
                OverlapHeight(attacker, shield, 0.2f) && OverlapHeight(shield, target, 0.2f) &&
                (Terrain == null || Terrain.ClearStrike(attacker, shield));
        }

        private void PlanGoblinAttacker(int index, CombatMove armedAttack, RectangleFighter shield)
        {
            var fighter = Fighters[index];
            int targetIndex = EnemyTarget(index);
            if (!fighter.IsAlive || fighter.Charmed || targetIndex < 0) return;
            var player = Fighters[targetIndex];
            float dx = player.X - fighter.X;
            float distance = Math.Abs(dx);
            var aim = CorePosition(player) - CorePosition(fighter);
            bool visible = aim.sqrMagnitude <= ThrowRange * ThrowRange &&
                (Terrain == null || Terrain.ClearStrike(fighter, player));
            if (visible && fighter.FirstSawPlayerAt < 0) fighter.FirstSawPlayerAt = Frame;
            if (!fighter.IsReady) return;

            bool spear = fighter.Goblin == GoblinRole.Spear;
            bool armed = fighter.HasWeapon(Frame);
            var attack = armed ? armedAttack : CombatMove.UnarmedPunch;
            float side = player.X < shield.X ? -1 : 1;
            bool shieldBetween = shield.IsAlive && (fighter.X - shield.X) * side < 0;
            if (spear && armed && visible && !shieldBetween && distance < 1.65f &&
                StartGoblinStep(index, player.X - Math.Sign(dx) * 2.6f, dx, CombatMove.Backstep)) return;

            if (CanStrike(index, attack, player))
            {
                Start(index, attack, dx, 0);
                return;
            }

            float throwDistance = spear ? 5.5f : 4.5f;
            if (armed && visible && aim.sqrMagnitude >= throwDistance * throwDistance &&
                Start(index, CombatMove.ThrowWeapon, aim.x, aim.y)) return;

            if (!spear && shieldBetween && Math.Abs(fighter.X - shield.X) < 1.6f &&
                (Terrain == null || Terrain.Fits(fighter.X, fighter.Y + fighter.BodyHeight, fighter)) &&
                Start(index, CombatMove.Jump, dx, 0)) return;

            bool holdingFormation = spear && armed && shieldBetween;
            float desired = holdingFormation ? shield.X - side * (BodySpacing + 0.12f) : player.X;
            float stop = holdingFormation ? 0.28f : spear && armed && visible ? 2.55f : BodySpacing;
            float advance = desired - fighter.X;
            if (Math.Abs(advance) > stop + 0.10f)
            {
                float target = holdingFormation ? desired : desired - Math.Sign(advance) * stop;
                bool retreat = spear && visible && advance * dx < 0;
                StartGoblinStep(index, target, retreat ? dx : advance, retreat ? CombatMove.Backstep : CombatMove.Move);
            }
            else Start(index, CombatMove.Wait, dx, 0);
        }

        private bool StartGoblinStep(int index, float target, float aim, CombatMove move = CombatMove.Move)
        {
            var fighter = Fighters[index];
            target = Clamp(target, LeftLimit(fighter), RightLimit(fighter));
            if (Math.Abs(target - fighter.X) < 0.08f || !Start(index, move, aim, 0)) return false;
            fighter.GoblinMoveTarget = target;
            return true;
        }
    }
}
