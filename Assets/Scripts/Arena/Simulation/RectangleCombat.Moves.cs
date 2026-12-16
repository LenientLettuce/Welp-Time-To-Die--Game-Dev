using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        public const int MinWaitFrames = 1;
        public const int MaxWaitFrames = 12;

        public static MoveSpec Spec(RectangleFighter fighter, CombatMove move)
        {
            if (fighter.IsBossMage) return MageSpec(fighter, move);
            if (fighter.IsTurret && move == CombatMove.Pulse)
                return new MoveSpec("Pulse", 9, 15, 32, 2, push: 4, projectile: true);
            if (fighter.Goblin != GoblinRole.None) return GoblinSpec(fighter, move);
            var spec = UnadjustedSpec(fighter, move);
            if (!fighter.IsGolem && spec.Damage > 0)
            {
                int reduction = spec.Duration < 15 ? 3 : 4;
                spec.Startup -= reduction;
                spec.Duration -= reduction;
                spec.Recharge -= reduction;
            }
            return spec;
        }

        private static MoveSpec UnadjustedSpec(RectangleFighter fighter, CombatMove move)
        {
            if (move == CombatMove.RaiseRock)
            {
                var punch = UnadjustedSpec(fighter, CombatMove.Punch);
                return new MoveSpec("Raise rock", 8, 8, 26, punch.Damage, push: punch.Push, stun: punch.Stun);
            }
            if (move == CombatMove.CoreLaser)
            {
                var heavy = UnadjustedSpec(fighter, CombatMove.Heavy);
                return new MoveSpec("Core laser", 15, 21, 34, heavy.Damage, 6, heavy.Push, heavy.Stun, active: 6);
            }
            var spec = BaseSpec(fighter, move);
            if (!fighter.IsGolem) return spec;

            int startup = spec.Startup * 6 / 5;
            spec.Duration += startup - spec.Startup;
            spec.Startup = startup;
            spec.Damage = spec.Damage * 3 / 2;
            return spec;
        }

        private static MoveSpec BaseSpec(RectangleFighter fighter, CombatMove move)
        {
            switch (move)
            {
                case CombatMove.MagicHit:
                    int frames = MissileCastFrames(fighter.SpellTargets.Length);
                    return new MoveSpec("Magic Missiles", 3, frames, frames, projectile: true);
                case CombatMove.Charm: return new MoveSpec("Charm", 9, 12, CharmRecharge);
                case CombatMove.FlyUp: return new MoveSpec("Fly", 0, 8, 16);
                case CombatMove.Move: return new MoveSpec("Step", 0, 8);
                case CombatMove.Dash: return new MoveSpec("Dash", 0, 6, 12);
                case CombatMove.Jump: return new MoveSpec("Jump", 0, 12, 16);
                case CombatMove.Punch: return fighter.IsRoguePlayer
                    ? new MoveSpec("Stab", 5, 10, 13, 3, 1.75f, 4, 4, active: 2)
                    : new MoveSpec("Punch", 4, 9, 12, 2, 2.3f, 3, 4);
                case CombatMove.Uppercut: return new MoveSpec("Uppercut", 6, 15, 15, 3, 2.1f, 2, 12, active: 2, launch: 11);
                case CombatMove.Kick: return new MoveSpec(fighter.IsPlayer ? "Kick" : "Shove", 7, 16, fighter.IsPlayer ? 18 : 16, 3, 3.3f, 9, 9, active: 3);
                case CombatMove.DashKick: return new MoveSpec(fighter.IsPlayer ? "Dash kick" : "Rush", 8, 21, 24, 3, 2.5f, fighter.IsPlayer ? 29 : 11, 10, active: 4, launch: fighter.IsPlayer ? 6 : 0);
                case CombatMove.Sweep: return new MoveSpec("Sweep", 5, 12, 18, 1, 1.9f, 1, 11, active: 2);
                case CombatMove.Backstep: return fighter.IsWizardPlayer
                    ? new MoveSpec("Blink", 5, 5, 10) : new MoveSpec("Backstep", 0, 5, 9);
                case CombatMove.Heavy: return fighter.Armored
                    ? new MoveSpec("UNSTOPPABLE SLAM", 12, 22, 28, 4, 3.2f, 9, 8, unstoppable: true)
                    : new MoveSpec("Heavy strike", 9, 18, 24, 4, 3, fighter.IsPlayer ? 37 : 8, 7,
                        launch: fighter.IsPlayer ? 8 : 0);
                case CombatMove.Block: return fighter.IsWizardPlayer ? new MoveSpec("Arcane Push", 3, 8, 3)
                    : fighter.IsPlayer ? new MoveSpec("Block", 0, fighter.BlockFrames, GuardRecharge(fighter, fighter.BlockFrames))
                    : new MoveSpec("Block", 0, DefaultBlockFrames, 4);
                case CombatMove.Special:
                    if (fighter.Class == FighterClass.Wizard) return new MoveSpec("Fireball", 6, 17, 24, 6, 0, 10, 7, true);
                    if (fighter.Class == FighterClass.Rogue) return new MoveSpec("Fire Bolt", 6, 12, 18, 2, 0, 6, 4, true);
                    return new MoveSpec("Uppercut", 7, 14, 22, 3, 2.6f, 6, 8, launch: 8);
                case CombatMove.Hide: return new MoveSpec("Hide", 0, 4, 8);
                case CombatMove.Dodge: return new MoveSpec("Dodge Roll", 0, 9, 20);
                case CombatMove.MiniShield: return new MoveSpec("Mini Shield", 0, 2, 14);
                case CombatMove.Stomp: return new MoveSpec("Stomp", 5, 14, 24, reach: 5, push: 14, launch: 2);
                case CombatMove.Taunt: return new MoveSpec("Taunt", 3, 8, 36);
                case CombatMove.Wait: return fighter.IsPlayer
                    ? new MoveSpec("Wait", 0, fighter.WaitFrames)
                    : new MoveSpec("Hold", 0, 4);
                default: return new MoveSpec("Ready", 0, 0);
            }
        }

        internal static bool HasClassMove(RectangleFighter fighter, CombatMove move) => move switch
        {
            CombatMove.MagicHit or CombatMove.Charm or CombatMove.FlyUp or CombatMove.Backstep => fighter.IsWizardPlayer,
            CombatMove.Special => fighter.IsWizardPlayer || fighter.IsRoguePlayer,
            CombatMove.Hide or CombatMove.Dodge or CombatMove.MiniShield => fighter.IsRoguePlayer,
            CombatMove.Stomp or CombatMove.Taunt => fighter.Class == FighterClass.Barbarian,
            CombatMove.DashKick or CombatMove.Heavy => fighter.Class == FighterClass.Barbarian,
            CombatMove.Punch or CombatMove.Uppercut or CombatMove.Kick or CombatMove.Sweep or CombatMove.Dash => !fighter.IsWizardPlayer,
            CombatMove.Block => !fighter.IsRoguePlayer,
            _ => true
        };

        public static bool UsesMovementAim(CombatMove move) =>
            move == CombatMove.Dash || move == CombatMove.Jump || move == CombatMove.DashKick || move == CombatMove.Heavy;

        internal static int BlockRecharge(int frames) => (frames + 1) / 2;
        internal static int GuardRecharge(RectangleFighter fighter, int frames) =>
            fighter.IsWizardPlayer ? 3 : BlockRecharge(frames);

        internal static bool IsGolemRangedMove(CombatMove move) =>
            move == CombatMove.RaiseRock || move == CombatMove.CoreLaser;

        public bool CanStart(int index, CombatMove move)
        {
            if (Finished || index < 0 || index >= Fighters.Count || move <= CombatMove.None || (int)move >= Enum.GetValues(typeof(CombatMove)).Length) return false;
            var fighter = Fighters[index];
            if ((move is CombatMove.Grab or CombatMove.Summon) && !fighter.IsBossMage ||
                move == CombatMove.Pulse && !fighter.IsTurret) return false;
            if (fighter.IsBossMage)
                return BossAwake && fighter.IsReady && fighter.Cooldowns[(int)move] == 0 &&
                    (move != CombatMove.Summon || SummonedAt == 0) && (move != CombatMove.Stomp || fighter.IsGrounded);
            if (fighter.Goblin != GoblinRole.None)
            {
                if (!IsGoblinMoveAvailable(fighter, move)) return false;
            }
            else if (move >= CombatMove.ShieldBash && move <= CombatMove.UnarmedPunch) return false;
            if ((move == CombatMove.MagicHit || move == CombatMove.Charm || move == CombatMove.FlyUp) &&
                (!fighter.IsPlayer || fighter.Class != FighterClass.Wizard)) return false;
            if (fighter.IsPlayer &&
                (move == CombatMove.Backstep || move == CombatMove.Dash || move == CombatMove.Block ||
                 (fighter.IsRoguePlayer && (move == CombatMove.DashKick || move == CombatMove.Heavy))) &&
                !HasClassMove(fighter, move)) return false;
            if ((move == CombatMove.Hide || move == CombatMove.Dodge || move == CombatMove.MiniShield) &&
                (!fighter.IsRoguePlayer || (move == CombatMove.Hide && !CanHide(index)))) return false;
            if ((move == CombatMove.Stomp || move == CombatMove.Taunt) &&
                (!fighter.IsPlayer || fighter.Class != FighterClass.Barbarian)) return false;
            if (IsGolemRangedMove(move) && (!fighter.IsGolem || fighter.IsPlayer ||
                EnemyTarget(index) < 0 || (move == CombatMove.RaiseRock && !Fighters[EnemyTarget(index)].IsGrounded))) return false;
            bool needsGround = (move == CombatMove.Jump && !fighter.IsPlayer) ||
                move == CombatMove.Stomp || move == CombatMove.Dodge || move == CombatMove.Sweep || (move == CombatMove.Backstep && !fighter.IsWizardPlayer);
            return fighter.IsReady && fighter.Cooldowns[(int)move] == 0 && (!needsGround || fighter.IsGrounded);
        }

        public bool Start(int index, CombatMove move, float aimX, float aimY, float power = 1,
            int blockFrames = DefaultBlockFrames, IReadOnlyDictionary<int, int> spellTargets = null,
            int waitFrames = MinWaitFrames)
        {
            if (!CanStart(index, move)) return false;
            var fighter = Fighters[index];
            if (move == CombatMove.MiniShield && !PlaceMiniShield(index, aimX, aimY, power, blockFrames)) return false;
            if (move == CombatMove.Charm || move == CombatMove.MagicHit)
            {
                var targets = new List<int>(MaxMissiles);
                int limit = move == CombatMove.Charm ? 1 : MaxMissiles;
                if (spellTargets == null) return false;
                foreach (var pair in spellTargets)
                {
                    if (pair.Value < 1 || pair.Value > limit - targets.Count || !CanTargetSpell(index, pair.Key, move))
                        return false;
                    for (int missile = 0; missile < pair.Value; missile++) targets.Add(pair.Key);
                }
                if (targets.Count == 0) return false;
                fighter.SpellTargets = targets.ToArray();
            }
            if (IsGolemRangedMove(move)) fighter.AttackTarget = EnemyTarget(index);
            if (move == CombatMove.RaiseRock)
            {
                var target = Fighters[fighter.AttackTarget];
                fighter.RockSpike = Terrain?.SpikeAtFeet(target) ?? new Rect(Mathf.Floor(target.X), Ground, 1, 1);
            }
            if (move == CombatMove.CoreLaser)
                AimLaserAtTarget(fighter);
            else if (!fighter.IsWizardPlayer || move != CombatMove.Block)
                SetAim(fighter, aimX, aimY);
            fighter.SneakAttack = fighter.IsHidden && Spec(fighter, move).Damage > 0;
            if (fighter.SneakAttack) Reveal(fighter);
            if (move == CombatMove.Hide) fighter.IsHidden = true;
            fighter.Move = move;
            fighter.Elapsed = 0;
            fighter.HitTargets = 0;
            fighter.ShieldHitTargets = 0;
            fighter.GoblinMoveTarget = null;
            fighter.Power = Clamp(power, MinMovementPower, 1);
            if (fighter.IsPlayer && move == CombatMove.Wait)
                fighter.WaitFrames = Math.Clamp(waitFrames, MinWaitFrames, MaxWaitFrames);
            if (fighter.IsPlayer && move == CombatMove.Block)
                fighter.BlockFrames = Math.Clamp(blockFrames, 1, MaxBlockFrames);
            else
                fighter.Cooldowns[(int)move] = Spec(fighter, move).Recharge;
            return true;
        }

        private static void SetAim(RectangleFighter fighter, float aimX, float aimY)
        {
            double length = Math.Sqrt(aimX * aimX + aimY * aimY);
            if (length < 0.001) { aimX = fighter.Facing; aimY = 0; length = 1; }
            fighter.AimX = (float)(aimX / length); fighter.AimY = (float)(aimY / length);
            if (Math.Abs(aimX) > 0.01f) fighter.Facing = aimX < 0 ? -1 : 1;
        }

        private static void EndMove(RectangleFighter fighter)
        {
            if (fighter.IsPlayer && fighter.Move == CombatMove.Block)
                fighter.Cooldowns[(int)CombatMove.Block] = GuardRecharge(fighter, fighter.BlockFrames);
            fighter.Move = CombatMove.None;
            fighter.SneakAttack = false;
            fighter.AttackTarget = -1;
            fighter.Elapsed = 0;
            fighter.GoblinMoveTarget = null;
            fighter.SpellTargets = Array.Empty<int>();
        }
    }
}
