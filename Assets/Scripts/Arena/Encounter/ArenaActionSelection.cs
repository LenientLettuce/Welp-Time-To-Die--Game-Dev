using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    internal sealed class ArenaActionSelection
    {
        private const float DefaultMovementPower = 0.6f;
        private readonly Dictionary<CombatMove, Vector2> movementAims = new Dictionary<CombatMove, Vector2>();
        private readonly Dictionary<int, int> spellTargets = new Dictionary<int, int>();

        public CombatMove Move { get; private set; } = CombatMove.Punch;
        public float Direction { get; private set; } = 1;
        public int AssignedMissiles { get; private set; }
        public int RecommendedBlockFrames { get; private set; }
        public IReadOnlyDictionary<int, int> SpellTargets => spellTargets;
        public Vector2 MovementAim => movementAims[Move];

        public bool TargetsEnemies => Move == CombatMove.MagicHit || Move == CombatMove.Charm;

        public bool UsesMovementAim(RectangleFighter player) =>
            RectangleCombat.UsesMovementAim(Move) ||
            (player.IsWizardPlayer && (Move == CombatMove.Backstep || Move == CombatMove.FlyUp || Move == CombatMove.Special));

        public bool IsArcanePush(RectangleFighter player) => player.IsWizardPlayer && Move == CombatMove.Block;

        public void Reset(RectangleFighter player)
        {
            Select(player.IsWizardPlayer ? CombatMove.MagicHit : CombatMove.Punch);
            Direction = 1;
            movementAims[CombatMove.Dash] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.DashKick] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Heavy] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Jump] = new Vector2(0.2f, 1f).normalized * DefaultMovementPower;
            movementAims[CombatMove.Backstep] = Vector2.left * DefaultMovementPower;
            movementAims[CombatMove.FlyUp] = Vector2.up * RectangleCombat.LegacyMovementPower;
            movementAims[CombatMove.Special] = new Vector2(1, 0.45f).normalized * DefaultMovementPower;
        }

        public void Select(CombatMove move)
        {
            Move = move;
            ClearSpellTargets();
        }

        public bool SetDirection(float facing)
        {
            float nextDirection = facing < 0 ? -1 : 1;
            if (Direction == nextDirection) return false;
            Direction = nextDirection;
            return true;
        }

        public bool SetMovementAim(Vector2 aim)
        {
            if (Move == CombatMove.FlyUp) aim = Vector2.up * aim.magnitude;
            if (MovementAim == aim) return false;

            movementAims[Move] = aim;
            if (Mathf.Abs(aim.normalized.x) > 0.01f) Direction = Mathf.Sign(aim.x);
            return true;
        }

        public void ClearSpellTargets()
        {
            spellTargets.Clear();
            AssignedMissiles = 0;
        }

        public bool ChangeSpellTarget(RectangleCombat world, int index, bool add)
        {
            if (!world.CanTargetSpell(world.ActiveIndex, index)) return false;
            spellTargets.TryGetValue(index, out int previous);
            if (Move == CombatMove.Charm)
            {
                if (!add && previous == 0) return false;
                spellTargets.Clear();
                if (add) spellTargets[index] = 1;
            }
            else if (add && AssignedMissiles < RectangleCombat.MaxMissiles)
            {
                spellTargets[index] = previous + 1;
                AssignedMissiles++;
            }
            else if (!add && previous > 0)
            {
                if (previous == 1) spellTargets.Remove(index);
                else spellTargets[index] = previous - 1;
                AssignedMissiles--;
            }
            else return false;
            return true;
        }

        public RectanglePlan CreatePlan(RectangleCombat world, int blockDuration, float pushStrength, bool choosing)
        {
            RecommendedBlockFrames = 0;
            if (UsesMovementAim(world.Player))
            {
                Vector2 aim = MovementAim;
                Vector2 unit = aim.normalized;
                return RectanglePlan.Create(world, Move, unit.x, unit.y, aim.magnitude);
            }

            if (TargetsEnemies)
            {
                for (int i = 1; i < world.Fighters.Count; i++)
                {
                    if (world.CanTargetSpell(world.ActiveIndex, i) || !spellTargets.Remove(i, out int count)) continue;
                    if (Move == CombatMove.MagicHit) AssignedMissiles -= count;
                }

                return RectanglePlan.Create(world, Move, Direction, 0, 1, RectangleCombat.DefaultBlockFrames, spellTargets);
            }

            if (IsArcanePush(world.Player))
                return RectanglePlan.Create(world, Move, Direction, 0, pushStrength);

            if (Move == CombatMove.Block)
            {
                var blockPlan = RectanglePlan.Create(world, Move, Direction, 0, 1, blockDuration);
                if (choosing) RecommendedBlockFrames = RectanglePlan.RecommendBlockDuration(world, Direction);
                return blockPlan;
            }

            return RectanglePlan.Create(world, Move, Direction);
        }
    }
}
