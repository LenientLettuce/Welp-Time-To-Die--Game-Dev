using System;
using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleCombat
    {
        public static MoveSpec Spec(RectangleFighter fighter, CombatMove move)
        {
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
                case CombatMove.Charm: return new MoveSpec("Charm", 1, 4, CharmRecharge);
                case CombatMove.FlyUp: return new MoveSpec("Fly Up", 0, 8, 16);
                case CombatMove.Move: return new MoveSpec("Step", 0, 8);
                case CombatMove.Dash: return new MoveSpec(fighter.IsWizardPlayer ? "Blink" : "Dash", fighter.IsWizardPlayer ? 6 : 0, 6, 12);
                case CombatMove.Jump: return new MoveSpec("Jump", 0, 12, 16);
                case CombatMove.Punch: return new MoveSpec("Punch", 4, 9, 12, 2, 2.3f, 3, 4);
                case CombatMove.Uppercut: return new MoveSpec("Uppercut", 6, 15, 15, 3, 2.1f, 2, 12, active: 2, launch: 11);
                case CombatMove.Kick: return new MoveSpec(fighter.IsPlayer ? "Kick" : "Shove", 7, 16, fighter.IsPlayer ? 18 : 16, 3, 3.3f, 9, 9, active: 3);
                case CombatMove.DashKick: return new MoveSpec(fighter.IsPlayer ? "Dash kick" : "Rush", 8, 21, 24, 3, 2.5f, 11, 10, active: 4);
                case CombatMove.Sweep: return new MoveSpec("Sweep", 5, 12, 18, 1, 1.9f, 1, 11, active: 2);
                case CombatMove.Backstep: return fighter.IsWizardPlayer
                    ? new MoveSpec("Blink Back", 5, 5, 10) : new MoveSpec("Backstep", 0, 5, 9);
                case CombatMove.Heavy: return fighter.Armored
                    ? new MoveSpec("UNSTOPPABLE SLAM", 12, 22, 28, 4, 3.2f, 9, 8, unstoppable: true)
                    : new MoveSpec("Heavy strike", 9, 18, 24, 4, 3, 8, 7);
                case CombatMove.Block: return fighter.IsWizardPlayer ? new MoveSpec("Arcane Push", 3, 8, 3)
                    : fighter.IsPlayer ? new MoveSpec("Block", 0, fighter.BlockFrames, GuardRecharge(fighter, fighter.BlockFrames))
                    : new MoveSpec("Block", 0, DefaultBlockFrames, 4);
                case CombatMove.Special:
                    if (fighter.Class == FighterClass.Wizard) return new MoveSpec("Fireball", 6, 17, 24, 6, 0, 10, 7, true);
                    if (fighter.Class == FighterClass.Rogue) return new MoveSpec("Throw dagger", 5, 11, 18, 2, 0, 3, 4, true);
                    return new MoveSpec("Uppercut", 7, 14, 22, 3, 2.6f, 6, 8, launch: 8);
                case CombatMove.Wait: return new MoveSpec("Hold", 0, fighter.IsPlayer ? 0 : 4);
                default: return new MoveSpec("Ready", 0, 0);
            }
        }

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
            if (fighter.Goblin != GoblinRole.None)
            {
                if (!IsGoblinMoveAvailable(fighter, move)) return false;
            }
            else if (move >= CombatMove.ShieldBash && move <= CombatMove.UnarmedPunch) return false;
            if ((move == CombatMove.MagicHit || move == CombatMove.Charm || move == CombatMove.FlyUp) &&
                (!fighter.IsPlayer || fighter.Class != FighterClass.Wizard)) return false;
            if (IsGolemRangedMove(move) && (!fighter.IsGolem || fighter.IsPlayer ||
                (move == CombatMove.RaiseRock && !Player.IsGrounded))) return false;
            bool needsGround = (move == CombatMove.Jump && !fighter.IsPlayer) ||
                move == CombatMove.Sweep || (move == CombatMove.Backstep && !fighter.IsWizardPlayer);
            return fighter.IsReady && fighter.Cooldowns[(int)move] == 0 && (!needsGround || fighter.IsGrounded);
        }

        public bool Start(int index, CombatMove move, float aimX, float aimY, float power = 1,
            int blockFrames = DefaultBlockFrames, IReadOnlyDictionary<int, int> spellTargets = null)
        {
            if (!CanStart(index, move)) return false;
            var fighter = Fighters[index];
            if (move == CombatMove.Charm || move == CombatMove.MagicHit)
            {
                var targets = new List<int>(MaxMissiles);
                int limit = move == CombatMove.Charm ? 1 : MaxMissiles;
                if (spellTargets == null) return false;
                foreach (var pair in spellTargets)
                {
                    if (pair.Value < 1 || pair.Value > limit - targets.Count || !CanTargetSpell(index, pair.Key))
                        return false;
                    for (int missile = 0; missile < pair.Value; missile++) targets.Add(pair.Key);
                }
                if (targets.Count == 0) return false;
                fighter.SpellTargets = targets.ToArray();
            }
            if (move == CombatMove.RaiseRock)
                fighter.RockSpike = Terrain?.SpikeAtFeet(Player) ?? new Rect(Mathf.Floor(Player.X), Ground, 1, 1);
            if (move == CombatMove.CoreLaser)
                AimLaserAtPlayer(fighter);
            else if (!fighter.IsWizardPlayer || move != CombatMove.Block)
                SetAim(fighter, aimX, aimY);
            fighter.Move = move; fighter.Elapsed = 0; fighter.HitTargets = 0;
            fighter.GoblinMoveTarget = null;
            fighter.Power = Clamp(power, MinMovementPower, 1);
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
            fighter.Elapsed = 0;
            fighter.GoblinMoveTarget = null;
            fighter.SpellTargets = Array.Empty<int>();
        }
    }
}
