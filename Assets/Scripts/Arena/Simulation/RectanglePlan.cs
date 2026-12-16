using System;
using System.Collections.Generic;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class RectanglePlan
    {
        private readonly List<RectangleCombat> frames = new List<RectangleCombat>();

        public RectanglePlan()
        {
            Frames = frames.AsReadOnly();
        }

        public IReadOnlyList<RectangleCombat> Frames { get; }
        public float PartnerDamage { get; private set; }
        public string Summary { get; private set; }
        public string MoveName { get; private set; }
        internal CombatMove StartedMove { get; private set; }
        internal Order? TeammateOrder { get; private set; }
        internal RectangleCombat Opening { get; private set; }

        internal readonly struct Order
        {
            public readonly int FighterIndex;
            public readonly CombatMove Move;
            private readonly float aimX;
            private readonly float aimY;
            private readonly float power;
            private readonly int blockFrames;
            private readonly int waitFrames;
            private readonly IReadOnlyDictionary<int, int> targets;

            public Order(int fighterIndex, CombatMove move, float aimX, float aimY, float power = 1,
                int blockFrames = RectangleCombat.DefaultBlockFrames, IReadOnlyDictionary<int, int> targets = null,
                int waitFrames = RectangleCombat.MinWaitFrames)
            {
                FighterIndex = fighterIndex;
                Move = move;
                this.aimX = aimX;
                this.aimY = aimY;
                this.power = power;
                this.blockFrames = blockFrames;
                this.targets = targets == null ? null : new Dictionary<int, int>(targets);
                this.waitFrames = waitFrames;
            }

            public bool Start(RectangleCombat world) => Move == CombatMove.None ||
                world.Start(FighterIndex, Move, aimX, aimY, power, blockFrames, targets, waitFrames);
        }

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float direction, float strength = 1)
            => Create(live, move, direction, 0, strength);

        public static int RecommendBlockDuration(RectangleCombat live, float direction)
            => RecommendBlockDuration(live, direction, null);

        internal static int RecommendBlockDuration(RectangleCombat live, float direction, Order? teammate)
        {
            if (!live.CanStart(live.ActiveIndex, CombatMove.Block)) return 0;
            var simulation = live.Copy();
            if (teammate.HasValue && !teammate.Value.Start(simulation)) return 0;
            simulation.Start(simulation.ActiveIndex, CombatMove.Block, direction, 0, blockFrames: RectangleCombat.MaxBlockFrames);
            while (simulation.Player.Move == CombatMove.Block && simulation.Player.IsAlive && !simulation.Finished)
                simulation.Step();
            return Math.Max(0, simulation.LastPlayerBlockFrame - live.Frame);
        }

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float aimX, float aimY, float strength,
            int blockFrames = RectangleCombat.DefaultBlockFrames, int waitFrames = RectangleCombat.MinWaitFrames)
            => Create(live, move, aimX, aimY, strength, blockFrames, null, waitFrames);

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float aimX, float aimY, float strength,
            int blockFrames, IReadOnlyDictionary<int, int> spellTargets, int waitFrames = RectangleCombat.MinWaitFrames)
        {
            if (move == CombatMove.None && live.Player.IsReady) return null;
            var order = new Order(live.ActiveIndex, live.Player.IsReady ? move : CombatMove.None,
                aimX, aimY, strength, blockFrames, spellTargets, waitFrames);
            return Create(live, order);
        }

        internal static RectanglePlan Create(RectangleCombat live, Order order, Order? teammate = null,
            bool resolveRound = false)
        {
            if (live.Finished) return null;
            var simulation = live.Copy();
            if (!order.Start(simulation) || (teammate.HasValue && !teammate.Value.Start(simulation))) return null;
            var move = order.Move;
            var plan = new RectanglePlan
            {
                MoveName = move == CombatMove.None ? "Finish move" : RectangleCombat.Spec(live.Player, move).Name,
                StartedMove = move,
                TeammateOrder = teammate,
                Opening = simulation.Copy()
            };
            for (int frame = 0; frame < RectangleCombat.PreviewFrames; frame++)
            {
                simulation.Step();
                simulation.PlanEnemies();
                plan.frames.Add(simulation.Copy());
                if (simulation.Finished) break;
                if (resolveRound ? simulation.AllPlayersReady : simulation.Player.IsReady || !simulation.Player.IsAlive)
                    break;
            }
            float dealt = 0;
            for (int i = 1; i < simulation.Fighters.Count; i++)
                if (!simulation.Fighters[i].IsPlayer) dealt += (i < live.Fighters.Count ? live.Fighters[i].Health : simulation.Fighters[i].MaxHealth) -
                    simulation.Fighters[i].Health;
            float taken = live.Player.Health - simulation.Player.Health;
            bool multipleEnemies = simulation.Fighters.Count > (simulation.PartnerIndex < 0 ? 2 : 3);
            bool golemPair = live.Fighters.Count == 3 && simulation.Fighters.Count == 3 &&
                live.Fighters[1].IsGolem && live.Fighters[2].IsGolem;
            string enemyDamage = golemPair ? $"golems lose {dealt} HP total"
                : multipleEnemies ? $"enemies lose {dealt} HP total" : $"enemy loses {dealt} HP";
            if (simulation.Lost) plan.Summary = "You would die. Try another move.";
            else if (simulation.Won) plan.Summary = simulation.HasFinishPoint ? "You reach the exit. You win."
                : golemPair ? "Both golems defeated. You win."
                : multipleEnemies ? "All enemies defeated. You win." : "Enemy defeated. You win.";
            else if (move == CombatMove.Charm && plan.StartedMove == CombatMove.Charm)
            {
                var target = simulation.Fighters.Find(fighter => fighter.IsAlive && fighter.Charmed);
                plan.Summary = target != null
                    ? $"{target.Name} fights for you for {RectangleCombat.CharmFrames} combat frames."
                    : "Charm missed. The target needs a clear line of sight.";
                if (taken > 0) plan.Summary += $" You lose {taken} HP.";
            }
            else if (dealt > 0 && taken > 0) plan.Summary = $"Trade hits: {enemyDamage}. You lose {taken} HP.";
            else if (dealt > 0) plan.Summary = $"Attack hits: {enemyDamage}. You take no damage.";
            else if (simulation.LastPlayerBlockFrame > live.Frame)
                plan.Summary = $"You block an attack and lose {taken} HP.";
            else if (move == CombatMove.Block && taken > 0) plan.Summary = $"You take {taken} HP during this move.";
            else if (taken > 0) plan.Summary = $"You get hit: lose {taken} HP. Try blocking or moving away.";
            else if (!live.Player.IsReady) plan.Summary = "Your move finishes. Ready to choose again.";
            else if (move == CombatMove.FlyUp) plan.Summary = "You fly along the chosen aim and evade attacks during flight.";
            else if (live.Player.IsWizardPlayer && move == CombatMove.Backstep)
                plan.Summary = simulation.Player.BlinkFrame > live.Frame ? "You blink to the forecast position." : "Blink destination is blocked.";
            else if (live.Player.IsWizardPlayer && move == CombatMove.Block) plan.Summary = "Arcane Push sends a shockwave around you.";
            else if (live.Player.IsWizardPlayer && (move == CombatMove.Special || move == CombatMove.MagicHit))
            {
                bool fireball = move == CombatMove.Special;
                plan.Summary = simulation.Projectiles.Exists(shot => shot.IsFireball == fireball &&
                    (fireball || shot.MissileTarget >= 0))
                    ? $"{plan.MoveName} in flight. Travel continues on later frames."
                    : $"{plan.MoveName} dealt no damage.";
            }
            else if (move == CombatMove.Hide) plan.Summary = simulation.Player.IsHidden
                ? "Hidden. Stay out of reach and open with a sneak attack." : "A nearby enemy detects you.";
            else if (move == CombatMove.Stomp) plan.Summary = "Stomp sends a shockwave along the ground.";
            else if (move == CombatMove.Taunt) plan.Summary = "Nearby enemies focus on you for one second.";
            else if (move == CombatMove.Dodge) plan.Summary = "Roll to evade physical attacks for six frames.";
            else if (move == CombatMove.MiniShield) plan.Summary = "Place a 5 HP barrier. Its lifetime is set by the slider.";
            else if (live.Player.IsRoguePlayer && move == CombatMove.Special)
                plan.Summary = simulation.Projectiles.Exists(shot => shot.Owner == live.ActiveIndex && shot.IsFireBolt)
                    ? "Fire Bolt is still in flight." : "Fire Bolt missed.";
            else if (move == CombatMove.Sweep) plan.Summary = "Sweep misses. Aim at a nearby grounded enemy.";
            else if (RectangleCombat.Spec(live.Player, move).Damage > 0) plan.Summary = "Attack misses. Face the enemy and move closer.";
            else if (move == CombatMove.Backstep) plan.Summary = "You retreat while still facing the chosen side.";
            else if (move == CombatMove.Move) plan.Summary = Math.Abs(simulation.Player.X - live.Player.X) < 0.05f
                ? "Movement blocked." : "Move finishes safely. Nobody takes damage.";
            else if (move == CombatMove.Block)
            {
                plan.Summary = "You guard safely. Nobody takes damage.";
                for (int i = 1; i < simulation.Fighters.Count; i++)
                {
                    var enemy = simulation.Fighters[i];
                    var enemyMove = RectangleCombat.Spec(enemy, enemy.Move);
                    if (enemy.IsPlayer || !enemy.IsAlive || enemyMove.Damage <= 0 || enemyMove.Startup <= enemy.Elapsed) continue;
                    string attacker = multipleEnemies ? enemy.Name : "the enemy";
                    plan.Summary = $"{RectangleCombat.Spec(live.Player, move).Name} ends before {attacker} strikes.";
                    break;
                }
            }
            else plan.Summary = "Time passes. Nobody takes damage.";
            if (live.PartnerIndex >= 0)
            {
                int partner = live.ActiveIndex == 0 ? live.PartnerIndex : 0;
                plan.PartnerDamage = live.Fighters[partner].Health - simulation.Fighters[partner].Health;
                if (plan.PartnerDamage > 0)
                    plan.Summary = $"{live.Fighters[partner].Name} would lose {plan.PartnerDamage:0.##} HP.";
            }
            return plan;
        }
    }
}
