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
        public int WaitFrames { get; private set; } = RectangleCombat.MinWaitFrames;
        public IReadOnlyDictionary<int, int> SpellTargets => spellTargets;
        public Vector2 MovementAim => movementAims[Move];

        public bool TargetsEnemies => Move == CombatMove.MagicHit || Move == CombatMove.Charm;

        public bool UsesMovementAim(RectangleFighter player) =>
            RectangleCombat.UsesMovementAim(Move) || Move == CombatMove.MiniShield ||
            (player.IsWizardPlayer && (Move == CombatMove.Backstep || Move == CombatMove.FlyUp)) ||
            (Move == CombatMove.Special && (player.IsWizardPlayer || player.IsRoguePlayer));

        public bool IsArcanePush(RectangleFighter player) => player.IsWizardPlayer && Move == CombatMove.Block;

        public void Reset(RectangleFighter player)
        {
            Select(player.IsWizardPlayer ? CombatMove.MagicHit : CombatMove.Punch);
            Direction = 1;
            WaitFrames = RectangleCombat.MinWaitFrames;
            movementAims[CombatMove.Dash] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.DashKick] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Heavy] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Jump] = new Vector2(0.2f, 1f).normalized * DefaultMovementPower;
            movementAims[CombatMove.Backstep] = Vector2.left * DefaultMovementPower;
            movementAims[CombatMove.FlyUp] = Vector2.up * RectangleCombat.LegacyMovementPower;
            movementAims[CombatMove.MiniShield] = new Vector2(player.Facing, 0) * 0.35f;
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

        public void SetWaitFrames(int frames)
        {
            WaitFrames = Mathf.Clamp(frames, RectangleCombat.MinWaitFrames, RectangleCombat.MaxWaitFrames);
        }

        public bool SetMovementAim(Vector2 aim)
        {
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
            if (!world.CanTargetSpell(world.ActiveIndex, index, Move)) return false;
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

        public RectanglePlan CreatePlan(RectangleCombat world, int blockDuration, float pushStrength, bool choosing,
            RectanglePlan.Order? teammate)
        {
            RecommendedBlockFrames = 0;
            var order = CreateOrder(world, blockDuration, pushStrength);
            var plan = RectanglePlan.Create(world, order, teammate, resolveRound: world.HasLivingPartner);
            if (choosing && Move == CombatMove.Block && !IsArcanePush(world.Player))
                RecommendedBlockFrames = RectanglePlan.RecommendBlockDuration(world, Direction, teammate);
            return plan;
        }

        public RectanglePlan.Order CreateOrder(RectangleCombat world, int blockDuration, float pushStrength)
        {
            int index = world.ActiveIndex;
            if (!world.Player.IsReady) return new RectanglePlan.Order(index, CombatMove.None, Direction, 0);
            if (Move == CombatMove.Wait)
                return new RectanglePlan.Order(index, Move, Direction, 0, waitFrames: WaitFrames);
            if (UsesMovementAim(world.Player))
            {
                Vector2 aim = MovementAim;
                Vector2 unit = aim.normalized;
                return new RectanglePlan.Order(index, Move, unit.x, unit.y, aim.magnitude, blockDuration);
            }

            if (TargetsEnemies)
            {
                for (int i = 1; i < world.Fighters.Count; i++)
                {
                    if (world.CanTargetSpell(world.ActiveIndex, i, Move) || !spellTargets.Remove(i, out int count)) continue;
                    if (Move == CombatMove.MagicHit) AssignedMissiles -= count;
                }

                return new RectanglePlan.Order(index, Move, Direction, 0, targets: spellTargets);
            }

            return new RectanglePlan.Order(index, Move, Direction, 0,
                IsArcanePush(world.Player) ? pushStrength : 1, blockDuration);
        }
    }
}
