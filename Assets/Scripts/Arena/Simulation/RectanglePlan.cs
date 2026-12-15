using System;
using System.Collections.Generic;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class RectanglePlan
    {
        public readonly List<RectangleCombat> Frames = new List<RectangleCombat>();
        public float PartnerDamage { get; private set; }
        public string Summary { get; private set; }
        public string MoveName { get; private set; }
        internal CombatMove StartedMove { get; private set; }

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float direction, float strength = 1)
            => Create(live, move, direction, 0, strength);

        public static int RecommendBlockDuration(RectangleCombat live, float direction)
        {
            if (!live.CanStart(live.ActiveIndex, CombatMove.Block)) return 0;
            var simulation = live.Copy();
            simulation.Start(simulation.ActiveIndex, CombatMove.Block, direction, 0, blockFrames: RectangleCombat.MaxBlockFrames);
            while (simulation.Player.Move == CombatMove.Block && simulation.Player.IsAlive && !simulation.Finished)
                simulation.Step();
            return Math.Max(0, simulation.LastPlayerBlockFrame - live.Frame);
        }

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float aimX, float aimY, float strength,
            int blockFrames = RectangleCombat.DefaultBlockFrames)
            => Create(live, move, aimX, aimY, strength, blockFrames, null);

        public static RectanglePlan Create(RectangleCombat live, CombatMove move, float aimX, float aimY, float strength,
            int blockFrames, IReadOnlyDictionary<int, int> spellTargets)
        {
            if (live.Finished || (live.Player.IsReady && !live.CanStart(live.ActiveIndex, move))) return null;
            var simulation = live.Copy();
            var plan = new RectanglePlan { MoveName = live.Player.IsReady ? RectangleCombat.Spec(live.Player, move).Name : "Finish move" };
            if (simulation.Player.IsReady)
            {
                if (!simulation.Start(simulation.ActiveIndex, move, aimX, aimY, strength, blockFrames, spellTargets)) return null;
                plan.StartedMove = move;
            }
            for (int frame = 0; frame < RectangleCombat.PreviewFrames; frame++)
            {
                simulation.Step();
                simulation.PlanEnemies();
                plan.Frames.Add(simulation.Copy());
                if (simulation.Player.IsReady || !simulation.Player.IsAlive || simulation.Finished) break;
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
            else if (move == CombatMove.FlyUp) plan.Summary = "You rise and evade attacks until the move ends.";
            else if (live.Player.IsWizardPlayer && (move == CombatMove.Dash || move == CombatMove.Backstep))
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
