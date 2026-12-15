using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class SoundBank : ScriptableObject
    {
        public AudioClip opening, tutorial, level1, boss;
        public AudioClip click, wizardfly, magic, fire, stab, barbarian, shield, slidemoves;
        public AudioClip gundam, golem, golemwalk, goblin, bossrage;

        internal AudioClip Music(string scene) => scene switch
        {
            "LevelSelect" => opening,
            "Tutorial" => tutorial,
            "Main" => level1,
            "FinalBoss" => boss,
            _ => null
        };

        internal AudioClip Action(RectangleFighter fighter, CombatMove move)
        {
            if (move == CombatMove.None) return null;
            bool travel = move is CombatMove.Move or CombatMove.Dash or CombatMove.Jump
                or CombatMove.Backstep or CombatMove.FlyUp;
            if (fighter.IsBossMage) return bossrage;
            if (fighter.IsTurret) return move == CombatMove.Pulse ? gundam : null;
            if (fighter.Goblin != GoblinRole.None) return goblin;
            if (fighter.IsGolem) return move == CombatMove.Wait ? null : travel ? golemwalk : golem;
            if (!fighter.IsPlayer) return null;

            if (move == CombatMove.Special && (fighter.IsWizardPlayer || fighter.IsRoguePlayer)) return fire;
            if (travel || move is CombatMove.Hide or CombatMove.Dodge or CombatMove.Wait or CombatMove.Taunt)
                return fighter.IsWizardPlayer ? wizardfly : slidemoves;
            if (fighter.IsWizardPlayer) return magic;
            if (move is CombatMove.Block or CombatMove.MiniShield) return shield;
            if (fighter.IsRoguePlayer && move == CombatMove.Punch) return stab;
            return barbarian;
        }
    }
}
