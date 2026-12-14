using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class RectangleStage : MonoBehaviour
    {
        public const float PlaybackRate = RectangleCombat.FramesPerSecond;
        [SerializeField] private Camera arenaCamera;
        [SerializeField] private SpriteRenderer playerBody;
        [SerializeField] private SpriteRenderer enemyBody;
        [SerializeField] private GolemPhysicsAnimator enemyGolem;
        [SerializeField] private PlayerPhysicsAnimator playerAnimator;
        [SerializeField] private GameObject shieldGoblin;
        [SerializeField] private GameObject spearGoblin;
        [SerializeField] private GameObject axeGoblin;
        [SerializeField] private bool useMapCamera;
        private GolemPhysicsAnimator secondGolem;
        private SpriteRenderer secondEnemyBody;
        private readonly PlayerPhysicsAnimator[] goblinRigs = new PlayerPhysicsAnimator[3];

        private void EnsureSecondGolem(int fighterCount)
        {
            if (fighterCount < 3 || secondGolem != null || secondEnemyBody != null) return;
            if (enemyGolem != null)
            {
                secondGolem = Instantiate(enemyGolem, enemyGolem.transform.parent);
                secondGolem.name = "Golem 2";
            }
            else
            {
                secondEnemyBody = Instantiate(enemyBody, enemyBody.transform.parent);
                secondEnemyBody.name = "Golem 2";
            }
        }

        internal GolemPhysicsAnimator EnemyRig(int index) => index == 1 ? enemyGolem : index == 2 ? secondGolem : null;
        internal SpriteRenderer EnemyBody(int index) => index == 1 ? enemyBody : index == 2 ? secondEnemyBody : null;
        internal PlayerPhysicsAnimator GoblinRig(int index) =>
            index >= 3 && index < 3 + goblinRigs.Length ? goblinRigs[index - 3] : null;

        private void EnsureGoblinRigs(RectangleCombat world)
        {
            for (int i = 3; i < world.Fighters.Count; i++)
            {
                var role = world.Fighters[i].Goblin;
                if (role == GoblinRole.None || GoblinRig(i) != null) continue;
                GameObject prefab = role == GoblinRole.Shield ? shieldGoblin : role == GoblinRole.Spear ? spearGoblin : axeGoblin;
                if (prefab == null) continue;
                var instance = Instantiate(prefab, transform);
                instance.name = world.Fighters[i].Name;
                var rig = instance.AddComponent<PlayerPhysicsAnimator>();
                rig.ConfigureGoblin(role);
                instance.SetActive(false);
                goblinRigs[i - 3] = rig;
            }
        }

        public void AdvanceRig(float seconds) 
        {
            enemyGolem?.Simulate(Mathf.Min(seconds, 0.1f));
            secondGolem?.Simulate(Mathf.Min(seconds, 0.1f));
            playerAnimator?.Simulate(Mathf.Min(seconds, 0.1f));
            foreach (var rig in goblinRigs)
                if (rig != null && rig.isActiveAndEnabled) rig.Simulate(Mathf.Min(seconds, 0.1f));
        }

        private RectangleGhostPreview ghosts;
        private SpriteRenderer aimMarker;
        private RectangleCombat drawnWorld;
        private int attackOverlayStart;

        public void PreparePreview(RectangleCombat origin, RectanglePlan plan)
        {
            var last = plan.Frames[plan.Frames.Count - 1];
            EnsureSecondGolem(last.Fighters.Count);
            EnsureGoblinRigs(last);
            if (ghosts == null || ghosts.FighterCount != last.Fighters.Count)
            {
                ghosts?.Dispose();
                ghosts = new RectangleGhostPreview(playerAnimator, playerBody, this, last.Fighters.Count);
            }
            ghosts.Capture(origin, plan, playerAnimator, this);
        }

        public RectangleCombat DrawPreview(RectangleCombat origin, RectanglePlan plan, float time)
        {
            if (aimMarker != null) aimMarker.enabled = false;
            var future = ghosts.Draw(origin, plan, time);
            DrawGolemAttacks(future);
            return future;
        }

        public void HidePreview()
        {
            ghosts?.Hide();
            if (aimMarker != null) aimMarker.enabled = true;
            if (drawnWorld != null) DrawGolemAttacks(drawnWorld);
        }

        private void OnDestroy()
        {
            ghosts?.Dispose();
            if (secondGolem != null) Destroy(secondGolem.gameObject);
            if (secondEnemyBody != null) Destroy(secondEnemyBody.gameObject);
        }

        public void ResetRig() 
        {
            enemyGolem?.ResetRig();
            secondGolem?.ResetRig();
            playerAnimator?.ResetRig();
            foreach (var rig in goblinRigs)
            {
                if (rig == null) continue;
                rig.ResetRig();
                rig.gameObject.SetActive(false);
            }
        }

        public void PlaceOnTerrain(WelpTimeToDie.Levels.ProceduralTerrainMap map)
        {
            float center = map.Layout.WorldBounds.center.x;
            
            playerBody.transform.position = new Vector3(center - 1.5f, map.GetSurfaceHeight(center - 1.5f, 0.45f) + 0.9f, 0);
            playerBody.transform.localScale = new Vector3(0.9f, 1.8f, 1);
            
            enemyBody.transform.position = new Vector3(center + 1.5f, map.GetSurfaceHeight(center + 1.5f, 0.45f) + 0.9f, 0);
            
            if (enemyGolem != null)
            {
                float halfWidth = RectangleFighter.BaseHalfWidth * RectangleFighter.GolemSizeMultiplier;
                enemyGolem.PlaceAtFeet(new Vector2(center + 1.5f, map.GetSurfaceHeight(center + 1.5f, halfWidth)), -1);
            }
            if (playerAnimator != null)
            {
                playerAnimator.PlaceAtFeet(new Vector2(center - 1.5f, map.GetSurfaceHeight(center - 1.5f, 0.45f)), 1);
            }
        }

        private readonly List<SpriteRenderer> overlays = new List<SpriteRenderer>();
        private Vector3 initialPlayer, initialEnemy;
        private bool captured;
        private int used;
        public Camera ArenaCamera => arenaCamera;
        internal float SpellTargetTop(int index, RectangleFighter fighter)
        {
            float top = fighter.Y + fighter.BodyHeight;
            return EnemyRig(index)?.VisualTop(top) ?? top;
        }
        public Vector2 EnemyVerticalBounds { get; private set; }
        public Transform PlayerFollowTarget => playerAnimator != null ? playerAnimator.transform : playerBody.transform;
        private static readonly Color Blue = new Color(0.25f, 0.8f, 1f);
        private static readonly Color Amber = new Color(1f, 0.75f, 0.46f);
        private static readonly Color Violet = new Color(0.86f, 0.68f, 1f);

        public void SetStartingPositions(RectangleCombat world)
        {
            if (!captured)
            {
                initialPlayer = playerBody.transform.position;
                initialEnemy = enemyBody.transform.position;
                captured = true;
            }
            SetPosition(world.Player, initialPlayer);
            if (world.Fighters.Count == 3 && world.Fighters[1].IsGolem && world.Fighters[2].IsGolem)
            {
                world.PositionGolemPair();
                return;
            }
            SetPosition(world.Fighters[1], initialEnemy);
            var enemy = world.Fighters[1];
            enemy.Move = CombatMove.None;
            enemy.Elapsed = 0;
            System.Array.Clear(enemy.Cooldowns, 0, enemy.Cooldowns.Length);
            world.PlanEnemies();
        }

        private static void SetPosition(RectangleFighter fighter, Vector3 position)
        {
            fighter.X = Mathf.Clamp(position.x, 0.6f, RectangleCombat.Width - 0.6f);
            fighter.Y = Mathf.Max(RectangleCombat.Ground, position.y - 0.9f);
        }

        public void Draw(RectangleCombat world, float aimDirection = 0, RectangleCombat framing = null, RectangleCombat next = null, float blend = 0)
        {
            used = 0;
            Color playerColor = world.Player.Class == FighterClass.Wizard ? PlayerPhysicsAnimator.WizardTint : Blue;
            float playerBlend = next != null && next.Player.BlinkFrame > world.Player.BlinkFrame ? 0 : blend;
            
            // Draw Player or Physics Rig
            if (playerAnimator != null)
            {
                var fighter = world.Player.Copy();
                fighter.X = Mathf.Lerp(fighter.X, next?.Player.X ?? fighter.X, playerBlend);
                fighter.Y = Mathf.Lerp(fighter.Y, next?.Player.Y ?? fighter.Y, playerBlend);
                if (aimDirection != 0) fighter.Facing = aimDirection < 0 ? -1 : 1;
                playerAnimator.Show(fighter, world.Frame, false);
                DrawHealthBar(fighter.X, fighter.Y + fighter.BodyHeight, fighter, playerColor);
                playerBody.enabled = false;
            }
            else 
            {
                DrawBody(playerBody, world.Player, next?.Player, playerBlend, playerColor, aimDirection);
            }

            EnsureSecondGolem(world.Fighters.Count);
            EnsureGoblinRigs(world);
            DrawFinishPoint(world);
            float enemyFeet = float.PositiveInfinity, enemyTop = float.NegativeInfinity;
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                var fighter = world.Fighters[i].Copy();
                var following = next != null && i < next.Fighters.Count ? next.Fighters[i] : fighter;
                fighter.X = Mathf.Lerp(fighter.X, following.X, blend);
                fighter.Y = Mathf.Lerp(fighter.Y, following.Y, blend);
                var rig = EnemyRig(i);
                var body = EnemyBody(i);
                Color color = i == 1 ? Amber : Violet;
                float visualTop = fighter.Y + fighter.BodyHeight;
                if (rig != null)
                {
                    rig.Show(fighter, world.Frame, false);
                    visualTop = rig.VisualTop(visualTop);
                    DrawHealthBar(fighter.X, visualTop, fighter, color);
                    if (body != null) body.enabled = false;
                }
                else if (GoblinRig(i) is { } goblin)
                {
                    fighter.VelocityX = Mathf.Lerp(fighter.VelocityX, following.VelocityX, blend);
                    fighter.GoblinTravelSpeed = Mathf.Lerp(fighter.GoblinTravelSpeed, following.GoblinTravelSpeed, blend);
                    fighter.GoblinStridePhase = Mathf.LerpAngle(fighter.GoblinStridePhase * Mathf.Rad2Deg,
                        following.GoblinStridePhase * Mathf.Rad2Deg, blend) * Mathf.Deg2Rad;
                    goblin.gameObject.SetActive(true);
                    goblin.Show(fighter, world.Frame, false);
                    if (fighter.IsAlive) DrawHealthBar(fighter.X, visualTop, fighter, color);
                }
                else if (body != null) DrawBody(body, fighter, null, 0, color);

                if (!fighter.IsAlive) continue;
                enemyFeet = Mathf.Min(enemyFeet, fighter.Y);
                enemyTop = Mathf.Max(enemyTop, visualTop);
            }
            EnemyVerticalBounds = float.IsPositiveInfinity(enemyFeet)
                ? new Vector2(world.Player.Y, world.Player.Y + world.Player.BodyHeight)
                : new Vector2(enemyFeet, enemyTop);

            aimMarker = aimDirection != 0 && world.Player.IsAlive
                ? Box(world.Player.X + aimDirection * 0.9f, world.Player.Y + 0.9f, 0.35f, 0.08f, playerColor)
                : null;
            
            drawnWorld = world;
            attackOverlayStart = used;
            DrawGolemAttacks(world);
            
            if (!useMapCamera) FitCamera(framing ?? world);
        }

        private void DrawGolemAttacks(RectangleCombat world)
        {
            used = attackOverlayStart;
            var amber = new Color(1f, 0.63f, 0.28f);
            Color magic = PlayerPhysicsAnimator.WizardTint;
            foreach (var shot in world.Projectiles)
            {
                var direction = new Vector2(shot.VelocityX, shot.VelocityY).normalized;
                if (shot.IsFireball)
                {
                    for (int i = 3; i >= 1; i--)
                        Box(shot.X - direction.x * i * 0.18f, shot.Y - direction.y * i * 0.18f,
                            0.42f - i * 0.075f, 0.42f - i * 0.075f, new Color(1f, 0.34f, 0.09f, 0.8f - i * 0.16f), 45);
                    Box(shot.X, shot.Y, 0.44f, 0.44f, new Color(1f, 0.43f, 0.18f), 45);
                    Box(shot.X, shot.Y, 0.21f, 0.21f, new Color(1f, 0.9f, 0.48f), 45);
                }
                else if (shot.MissileTarget >= 0)
                {
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    Box(shot.X - direction.x * 0.23f, shot.Y - direction.y * 0.23f,
                        0.58f, 0.14f, new Color(1f, 0.13f, 0.22f, 0.60f), angle);
                    Box(shot.X, shot.Y, 0.38f, 0.16f, new Color(1f, 0.16f, 0.27f), angle);
                    Box(shot.X, shot.Y, 0.19f, 0.075f, new Color(1f, 0.77f, 0.72f), angle);
                }
            }
            foreach (var burst in world.SpellBursts)
            {
                float phase = (world.Frame - burst.Frame + 1f) / RectangleCombat.SpellBurstFrames;
                float radius = (burst.IsFireball ? RectangleCombat.FireballRadius : RectangleCombat.ArcanePushRadius) *
                    Mathf.Lerp(0.18f, 1, Mathf.Sqrt(phase));
                var tint = burst.IsFireball ? new Color(1f, 0.48f, 0.15f) : magic;
                DrawSpellRing(burst.Center, radius, burst.IsFireball ? 0.90f : 0.48f,
                    Mathf.Lerp(0.25f, 0.04f, phase), new Color(tint.r, tint.g, tint.b, 1 - phase));
                if (burst.IsFireball && phase < 0.5f)
                    Box(burst.Center.x, burst.Center.y, 1.1f, 1.1f, new Color(1f, 0.82f, 0.36f, 1 - 2 * phase), 45);
            }
            foreach (var fighter in world.Fighters)
            {
                if (fighter.IsAlive && fighter.Charmed)
                {
                    float y = fighter.Y + fighter.BodyHeight + 0.35f;
                    Box(fighter.X, y, 0.22f, 0.22f, magic, 45);
                    Box(fighter.X - 0.26f, y - 0.12f, 0.10f, 0.10f, magic, 45);
                    Box(fighter.X + 0.26f, y - 0.12f, 0.10f, 0.10f, magic, 45);
                }
                if (fighter.Move == CombatMove.MagicHit)
                {
                    var spell = RectangleCombat.Spec(fighter, fighter.Move);
                    float pulse = 1f - Mathf.Clamp01(Mathf.Abs(fighter.Elapsed - spell.Startup) / 2f);
                    for (int i = 0; i < fighter.SpellTargets.Length; i++)
                        Box(fighter.X, fighter.Y + fighter.BodyHeight + 0.16f + i * 0.22f, 0.18f, 0.18f,
                            new Color(1f, 0.15f, 0.24f, pulse), 45);
                }
                if (RectangleCombat.IsBlink(fighter))
                {
                    float charge = fighter.Elapsed / (float)(RectangleCombat.Spec(fighter, fighter.Move).Duration - 1);
                    var tint = new Color(magic.r, magic.g, magic.b, Mathf.Lerp(0.3f, 0.9f, charge));
                    DrawSpellRing(RectangleCombat.CorePosition(fighter), Mathf.Lerp(0.95f, 0.45f, charge), 1.7f, 0.06f, tint);
                }
                if (fighter.BlinkFrame > 0 && world.Frame - fighter.BlinkFrame < 3)
                {
                    float alpha = 1 - (world.Frame - fighter.BlinkFrame) / 3f;
                    var tint = new Color(magic.r, magic.g, magic.b, alpha);
                    float halfHeight = fighter.BodyHeight / 2;
                    Box(fighter.BlinkOrigin.x, fighter.BlinkOrigin.y + halfHeight, 0.19f, fighter.BodyHeight, tint);
                    Box(fighter.X, fighter.Y + halfHeight, 0.32f, fighter.BodyHeight, tint);
                }
                if (fighter.Move == CombatMove.FlyUp)
                {
                    var trail = new Color(magic.r, magic.g, magic.b, 0.6f);
                    Box(fighter.X - 0.30f, fighter.Y - 0.18f, 0.06f, 0.45f, trail);
                    Box(fighter.X + 0.30f, fighter.Y - 0.18f, 0.06f, 0.45f, trail);
                }
                if (fighter.RockSpikeUntil > world.Frame)
                {
                    Rect spike = fighter.RockSpike;
                    Box(spike.center.x, spike.yMin + spike.height * 0.30f, spike.width * 0.30f, spike.height * 0.62f,
                        new Color(0.54f, 0.33f, 0.23f), -25);
                    Box(spike.center.x, spike.yMin + spike.height * 0.42f, spike.width * 0.42f, spike.height * 0.67f,
                        new Color(0.76f, 0.49f, 0.30f), 18);
                    Box(spike.center.x - spike.width * 0.12f, spike.yMin + spike.height * 0.72f,
                        spike.width * 0.30f, spike.height * 0.30f, amber, 45);
                }

                if (fighter.Move == CombatMove.RaiseRock)
                {
                    Rect spike = fighter.RockSpike;
                    Box(spike.center.x, spike.yMin + 0.04f, spike.width, 0.08f, amber);
                }
                else if (fighter.Move == CombatMove.CoreLaser)
                {
                    var start = RectangleCombat.CorePosition(fighter);
                    var delta = world.LaserEnd(fighter) - start;
                    bool firing = fighter.Elapsed >= RectangleCombat.Spec(fighter, fighter.Move).Startup;
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    var midpoint = start + delta / 2;
                    float glowSize = firing ? 0.32f : 0.24f;
                    Box(start.x, start.y, glowSize, glowSize, amber, 45);
                    var beam = firing ? amber : new Color(amber.r, amber.g, amber.b, 0.48f);
                    Box(midpoint.x, midpoint.y, delta.magnitude, firing ? 0.22f : 0.035f, beam, angle);
                    if (firing) Box(midpoint.x, midpoint.y, delta.magnitude, 0.08f, Color.white, angle);
                }
            }
            foreach (var shot in world.Projectiles)
            {
                var weapon = GoblinRig(shot.Owner)?.WeaponSprite;
                if (weapon == null) continue;
                bool axe = world.Fighters[shot.Owner].Goblin == GoblinRole.Axe;
                float angle = axe ? world.Frame * 36f : Mathf.Atan2(shot.VelocityY, shot.VelocityX) * Mathf.Rad2Deg - 90;
                float scale = (axe ? 0.65f : 1.2f) / Mathf.Max(weapon.bounds.size.x, weapon.bounds.size.y);
                Box(shot.X, shot.Y, scale, scale, Color.white, angle).sprite = weapon;
            }
            for (int i = used; i < overlays.Count; i++) overlays[i].enabled = false;
        }

        private void DrawSpellRing(Vector2 center, float radius, float heightRatio, float thickness, Color color)
        {
            const int segments = 24;
            Vector2 previous = center + Vector2.right * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                Vector2 point = center + radius * new Vector2(Mathf.Cos(angle), heightRatio * Mathf.Sin(angle));
                Vector2 delta = point - previous;
                Vector2 middle = (point + previous) * 0.5f;
                Box(middle.x, middle.y, delta.magnitude + thickness, thickness, color, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                previous = point;
            }
        }

        private void DrawFinishPoint(RectangleCombat world)
        {
            if (!world.HasFinishPoint) return;
            float x = world.FinishX;
            float y = world.FinishGroundY + 1;
            for (int i = 5; i >= 1; i--)
                Box(x, y, 0.55f + i * 0.17f, 1.95f + i * 0.17f, new Color(0.10f, 0.52f, 1f, 0.075f));
            Box(x, y, 0.55f, 1.95f, new Color(0.25f, 0.72f, 1f, 0.85f));
            Box(x, y, 0.38f, 1.78f, new Color(0.67f, 0.91f, 1f, 0.80f));
        }
        private void DrawBody(SpriteRenderer body, RectangleFighter fighter, RectangleFighter next, float blend, Color color, float aim = 0)
        {
            float x = Mathf.Lerp(fighter.X, next?.X ?? fighter.X, blend);
            float y = Mathf.Lerp(fighter.Y, next?.Y ?? fighter.Y, blend);
            CombatMove action = fighter.Move;
            float elapsed = fighter.Elapsed + (next != null ? blend : 0);
            if (action == CombatMove.None && next != null && next.Move != CombatMove.None && next.Elapsed == 1)
            { action = next.Move; elapsed = blend; }
            int facing = fighter.Move == CombatMove.None && next != null && next.Elapsed == 1 ? next.Facing : fighter.Facing;
            if (aim != 0) facing = aim < 0 ? -1 : 1;
            var spec = RectangleCombat.Spec(fighter, action);
            float strike = spec.Damage > 0 && !spec.Projectile
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(spec.Startup - 1, spec.Startup, elapsed))
                    * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(spec.Startup + spec.Active, spec.Duration, elapsed))) : 0;
            body.transform.position = new Vector3(x, y + (fighter.IsAlive ? fighter.BodyHeight / 2 : 0.15f), 0);
            body.transform.localScale = fighter.IsAlive
                ? new Vector3(2 * fighter.HalfWidth, fighter.BodyHeight, 1)
                : new Vector3(fighter.BodyHeight, 0.3f, 1);
            body.transform.rotation = Quaternion.identity;
            body.color = !fighter.IsAlive ? Color.gray : fighter.HurtFlash > 0 ? Color.Lerp(color, Color.white, fighter.HurtFlash / 4f) : color;
            if (!fighter.IsAlive) return;
            DrawHealthBar(x, y + fighter.BodyHeight, fighter, color);
            Box(x + facing * 0.33f, y + 1.15f, 0.12f, 0.18f, Color.white);
            if (fighter.HurtFlash > 0)
            {
                float flash = fighter.HurtFlash / 4f;
                float side = fighter.VelocityX < 0 ? 1 : -1;
                for (int i = -1; i <= 1; i++)
                    Box(x + side * (0.55f + (1 - flash) * 0.3f), y + 0.9f + i * 0.24f,
                        0.28f * flash, 0.055f, new Color(1, 0.85f, 0.45f, flash), i * 35);
            }
            if (action == CombatMove.Block && fighter.Stun == 0)
                Box(x + facing * 0.62f, y + 0.9f, 0.08f, 1.65f, new Color(0.55f, 0.9f, 1, 0.8f));
            if (fighter.Stun > 0 || spec.Damage <= 0 || spec.Projectile || strike <= 0.001f ||
                RectangleCombat.IsGolemRangedMove(action)) return;
            
            bool kick = action == CombatMove.Kick || action == CombatMove.DashKick || action == CombatMove.Sweep;
            float height = action == CombatMove.Sweep ? 0.25f : kick ? 0.55f : 1.15f;
            float extension = spec.Reach * strike;
            float swing = Mathf.InverseLerp(spec.Startup - 1, spec.Startup + spec.Active, elapsed);
            float angle = spec.Launch > 0 ? facing * Mathf.Lerp(-25, 65, swing) : 0;
            Color strikeColor = new Color(color.r, color.g, color.b, Mathf.Clamp01(strike * 4));
            float dx = Mathf.Cos(angle * Mathf.Deg2Rad) * extension * facing;
            float dy = Mathf.Sin(angle * Mathf.Deg2Rad) * extension * facing;
            float shoulderX = x + facing * 0.38f;
            Box(shoulderX + dx / 2, y + height + dy / 2,
                extension, (kick ? 0.23f : 0.18f) * Mathf.Sqrt(strike), strikeColor, angle);
            Box(shoulderX + dx, y + height + dy,
                (kick ? 0.32f : 0.24f) * strike, 0.27f * strike, strikeColor, angle);
            if (strike > 0.5f)
                Box(shoulderX + dx / 2, y + height + dy / 2 - 0.18f,
                    extension * 0.75f, 0.045f, new Color(color.r, color.g, color.b, strike * 0.25f), angle);
        }

        private void DrawHealthBar(float x, float top, RectangleFighter fighter, Color color)
        {
            float barY = top + 0.3f;
            float barWidth = 1.1f * fighter.SizeMultiplier;
            Box(x, barY, barWidth, 0.07f, new Color(0.2f, 0.25f, 0.3f));
            float fill = barWidth * fighter.Health / fighter.MaxHealth;
            if (fill > 0) Box(x - (barWidth - fill) / 2, barY, fill, 0.07f, color);
        }

        private SpriteRenderer Box(float x, float y, float width, float height, Color color, float angle = 0)
        {
            if (used == overlays.Count)
            {
                var go = new GameObject("Combat overlay");
                go.transform.SetParent(transform, false);
                var sprite = go.AddComponent<SpriteRenderer>();
                sprite.sprite = playerBody.sprite;
                sprite.sharedMaterial = playerBody.sharedMaterial;
                sprite.sortingOrder = 10;
                overlays.Add(sprite);
            }
            var item = overlays[used++];
            item.enabled = true;
            item.sprite = playerBody.sprite;
            item.transform.position = new Vector3(x, y, 0);
            item.transform.localScale = new Vector3(width, height, 1);
            item.transform.rotation = Quaternion.Euler(0, 0, angle);
            item.color = color;
            return item;
        }

        private void FitCamera(RectangleCombat world)
        {
            if (arenaCamera == null) return;
            float left = world.Player.X, right = world.Player.X;
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                var enemy = world.Fighters[i];
                if (!enemy.IsAlive) continue;
                left = Mathf.Min(left, enemy.X);
                right = Mathf.Max(right, enemy.X);
            }
            float size = Mathf.Max(4.2f, (right - left + 7) / (2 * Mathf.Max(0.3f, arenaCamera.aspect)));
            float smoothing = Application.isPlaying ? 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime) : 1;
            arenaCamera.orthographicSize = Mathf.Lerp(arenaCamera.orthographicSize, size, smoothing);
            arenaCamera.transform.position = Vector3.Lerp(arenaCamera.transform.position,
                new Vector3((left + right) / 2, size + 0.2f, -10), smoothing);
        }
    }
}
