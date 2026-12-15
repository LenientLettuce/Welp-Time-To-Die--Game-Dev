using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleStage
    {
        private BossMagePhysicsAnimator mage;
        private GundamPhysicsAnimator turretPrefab;
        private GameObject summonedGolem;
        private int firstGolemSlot = 1;
        private readonly Dictionary<int, GundamPhysicsAnimator> turrets = new Dictionary<int, GundamPhysicsAnimator>();

        internal void BindDungeon(BossMagePhysicsAnimator boss, GundamPhysicsAnimator turret, GameObject golem)
        {
            mage = boss;
            turretPrefab = turret;
            summonedGolem = golem;
        }

        private void ReleaseDungeon()
        {
            foreach (var turret in turrets.Values) ReleaseRig(turret);
            turrets.Clear();
            if (summonedGolem != null) ReleaseRig(enemyGolem);
            firstGolemSlot = 1;
            BindDungeon(null, null, null);
        }

        private void EnsureDungeon(RectangleCombat world, bool preview)
        {
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                if (!world.Fighters[i].IsTurret || turrets.ContainsKey(i)) continue;
                var turret = Instantiate(turretPrefab, transform);
                turret.name = world.Fighters[i].Name;
                turret.gameObject.SetActive(false);
                turrets.Add(i, turret);
            }

            firstGolemSlot = world.SummonedAt > 0 ? world.Fighters.Count - 2 : world.Fighters.Count;
            if (world.SummonedAt > 0 && enemyGolem == null)
            {
                var instance = Instantiate(summonedGolem, transform);
                instance.name = "Golem 1";
                instance.transform.localScale = new Vector3(3.15f, 3.15f, 1);
                int order = 6;
                foreach (var layer in instance.GetComponentsInChildren<SpriteRenderer>())
                    layer.sortingOrder = order++;
                enemyGolem = instance.AddComponent<GolemPhysicsAnimator>();
                EnsureSecondGolem(world.Fighters.Count);
            }
            // A preview may need these rigs before the live cast has completed.
            if (enemyGolem != null)
            {
                bool visible = !preview || drawnWorld?.SummonedAt > 0;
                enemyGolem.gameObject.SetActive(visible && world.SummonedAt > 0);
                secondGolem.gameObject.SetActive(visible && world.SummonedAt > 0);
            }
        }

        private static void ShowTurret(GundamPhysicsAnimator turret, RectangleFighter fighter)
        {
            turret.gameObject.SetActive(!fighter.Concealed && (fighter.IsAlive || fighter.VisorFalling || fighter.IsTurretWreck));
            if (turret.isActiveAndEnabled) turret.Show(fighter);
        }

        private void ShowDungeonPreview(RectangleCombat world)
        {
            foreach (var pair in turrets) ShowTurret(pair.Value, world.Fighters[pair.Key]);
            var boss = world.Fighters[world.BossIndex];
            mage.PlaceAtFeet(new Vector2(boss.X, boss.Y), boss.Facing);
        }

        private void DrawDungeonEffects(RectangleCombat world, float blend)
        {
            float time = world.Frame + blend;
            if (world.GateLocked)
            {
                float floor = world.Terrain.Surface(world.GateX + 1);
                for (int i = 0; i < 12; i++)
                {
                    float y = floor + i + 0.5f;
                    if (!world.Terrain.Fits(new Rect(world.GateX - 0.2f, y - 0.4f, 0.15f, 0.8f))) continue;
                    Box(world.GateX, y, 0.13f, 1, new Color(0.83f, 0.21f, 1, 0.72f));
                    Particle(new Vector2(world.GateX, y + 0.3f * Mathf.Sin(time * 0.25f + i)),
                        0.26f, Violet, 0.9f, 1.5f, 45);
                }
            }
            foreach (var pair in turrets)
            {
                var turret = world.Fighters[pair.Key];
                if (turret.VisorFalling)
                {
                    var position = turret.VisorPosition;
                    float age = time - turret.DetachedAt;
                    Box(position.x, position.y, 4, 4, Color.white, age * 21 * turret.Facing).sprite = pair.Value.HeadSprite;
                    for (int i = 0; i < 5; i++)
                        Particle(position + new Vector2(0.13f * Mathf.Sin(age + i), i * 0.17f),
                            0.16f, i % 2 == 0 ? Fire : SpellCore, 1 - i * 0.19f);
                    continue;
                }
                if (!turret.IsAlive || turret.Concealed) continue;
                var visor = RectangleCombat.VisorCenter(turret);
                bool charging = turret.Move == CombatMove.Pulse;
                int release = RectangleCombat.Spec(turret, CombatMove.Pulse).Startup;
                float charge = charging ? Mathf.Clamp01((turret.Elapsed + blend) / release) : 0;
                Particle(visor, 0.2f + charge * 0.17f, Fire, 0.95f, 1.7f);
                for (int i = 0; i < 5; i++)
                {
                    float t = Mathf.Repeat(time * 0.15f + i * 0.2f, 1);
                    Particle(new Vector2(turret.X + Mathf.Sin(i * 3) * 0.48f, turret.Y - 0.48f * t),
                        0.17f, Blue, 1 - t, 1.9f, 90);
                }
                if (!charging || turret.Elapsed > release + 2) continue;
                var origin = RectangleCombat.CorePosition(turret);
                Vector2 end = origin + new Vector2(turret.AimX, turret.AimY) * RectangleCombat.TurretRange;
                if (turret.Elapsed < release)
                    Streak(origin, world.Terrain.ClipBeam(origin, end), 0.024f, Blue, charge * 0.62f);
                Particle(origin, charge * 0.42f, Blue, 0.85f, glow: turret.Elapsed >= release);
            }
            var boss = world.Fighters[world.BossIndex];
            var center = RectangleCombat.CorePosition(boss);
            var spec = RectangleCombat.Spec(boss, boss.Move);
            var aim = new Vector2(boss.AimX, boss.AimY);
            DrawCasting(boss, center, aim, spec, Violet, blend);
            if (boss.Move == CombatMove.Summon && boss.Elapsed < spec.Startup)
            {
                float charge = (boss.Elapsed + blend) / spec.Startup;
                DrawSpellRing(new Vector2(boss.X, boss.Y + 0.12f), 3.6f, 0.17f, 0.09f, EnemyMagic, glow: true);
                for (int i = 0; i < 28; i++)
                {
                    float t = Mathf.Repeat(time * 0.04f + i / 28f, 1);
                    var radial = Unit(i * 2.39996f + time * 0.12f) * (3.4f - 2 * charge);
                    var point = center + new Vector2(radial.x, radial.y * 0.24f + 5 * (t - 0.5f));
                    Particle(point, 0.18f + charge * 0.13f, i % 3 == 0 ? SpellCore : Violet,
                        Mathf.Sin(t * Mathf.PI), 2.5f, 80);
                }
            }
            if (boss.Move is CombatMove.Punch or CombatMove.Grab or CombatMove.Stomp)
            {
                float progress = Mathf.Clamp01((boss.Elapsed + blend) / spec.Startup);
                float alpha = 1 - Mathf.Clamp01((boss.Elapsed + blend - spec.Startup) / 6);
                var hand = center + new Vector2(boss.Facing * (boss.HalfWidth + progress * spec.Reach), -1.7f * progress);
                if (boss.Move == CombatMove.Stomp) hand = center - Vector2.up * progress * boss.BodyHeight / 2;
                for (int i = 0; i < 12; i++)
                {
                    Vector2 ray = Unit(i * Mathf.PI / 6 + time * 0.18f);
                    Particle(hand + ray * (1.2f - progress * 0.8f), 0.15f,
                        boss.Move == CombatMove.Grab ? Violet : Amber, alpha, 2, Angle(ray));
                }
            }
            if (world.SummonedAt == 0 || time - world.SummonedAt >= 14) return;
            float phase = (time - world.SummonedAt) / 14;
            foreach (var golem in world.Fighters)
            {
                if (!golem.IsGolem) continue;
                var feet = new Vector2(golem.X, golem.Y);
                DrawSpellRing(feet, 1.8f, 0.22f, 0.12f, new Color(0.9f, 0.5f, 1, 1 - phase), glow: true);
                for (int i = 0; i < 16; i++)
                    Particle(feet + new Vector2(Mathf.Cos(i * 2.4f) * 1.4f, phase * (3 + i % 3)),
                        0.31f, i % 2 == 0 ? Violet : SpellCore, 1 - phase, 3, 90);
            }
        }
    }
}
