using System.Collections.Generic;
using UnityEngine;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleStage : MonoBehaviour
    {
        public const float PlaybackRate = RectangleCombat.FramesPerSecond;
        private Camera arenaCamera;
        private Transform playerSpawn;
        private ProceduralTerrainMap blockArt;
        [SerializeField] private SpriteRenderer playerBody;
        private SpriteRenderer enemyBody;
        private GolemPhysicsAnimator enemyGolem;
        [SerializeField] private PlayerPhysicsAnimator playerAnimator;
        private GameObject shieldGoblin;
        private GameObject spearGoblin;
        private GameObject axeGoblin;
        private GolemPhysicsAnimator secondGolem;
        private SpriteRenderer secondEnemyBody;
        private readonly PlayerPhysicsAnimator[] goblinRigs = new PlayerPhysicsAnimator[4];
        private PlayerPhysicsAnimator partnerRig;
        private int partnerSlot = -1;
        private int displayedPlayer;

        internal void BindLevel(Camera camera, Transform spawn, SpriteRenderer body, GolemPhysicsAnimator golem,
            GameObject shield, GameObject spear, GameObject axe, ProceduralTerrainMap terrain = null)
        {
            arenaCamera = camera;
            blockArt = terrain;
            playerSpawn = spawn;
            enemyBody = body;
            enemyGolem = golem;
            shieldGoblin = shield;
            spearGoblin = spear;
            axeGoblin = axe;
            captured = false;
        }

        internal void UnbindLevel()
        {
            // Forget all scene references before releasing any surviving preview objects.
            ReleaseDungeon();
            BindLevel(null, null, null, null, null, null, null);
            var previousGhosts = ghosts;
            ghosts = null;
            drawnWorld = null;
            aimMarker = null;
            ReleaseRig(partnerRig);
            partnerRig = null;
            partnerSlot = -1;
            ReleaseRig(secondGolem);
            ReleaseRig(secondEnemyBody);
            secondGolem = null;
            secondEnemyBody = null;
            for (int i = 0; i < goblinRigs.Length; i++)
            {
                ReleaseRig(goblinRigs[i]);
                goblinRigs[i] = null;
            }
            displayedPlayer = 0;
            previousGhosts?.Dispose();
        }

        private static void ReleaseRig(Component rig)
        {
            if (rig == null) return;
            rig.gameObject.SetActive(false);
            Destroy(rig.gameObject);
        }

        private void EnsurePlayers(RectangleCombat world, bool preview = false)
        {
            partnerSlot = world.PartnerIndex;
            if (world.IsFinal) EnsureDungeon(world, preview);
            if (partnerSlot >= 0 && partnerRig == null && playerAnimator != null)
            {
                partnerRig = Instantiate(playerAnimator, playerAnimator.transform.parent);
                partnerRig.name = "Partner";
            }
            if (world.Fighters.Count > 2 && world.Fighters[2].IsGolem)
                EnsureSecondGolem(world.Fighters.Count);
        }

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

        // A destroyed Unity component compares equal to null but still passes C# ?. and ?? checks.
        private static T Live<T>(T component) where T : Component => component == null ? null : component;

        internal GolemPhysicsAnimator EnemyRig(int index) =>
            Live(index == firstGolemSlot ? enemyGolem : index == firstGolemSlot + 1 ? secondGolem : null);
        internal SpriteRenderer EnemyBody(int index) =>
            Live(index == 1 ? enemyBody : index == 2 ? secondEnemyBody : null);
        internal PlayerPhysicsAnimator GoblinRig(int index) =>
            Live(index == partnerSlot ? partnerRig : index >= 3 && index < 3 + goblinRigs.Length ? goblinRigs[index - 3] : null);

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
            if (enemyGolem != null) enemyGolem.Simulate(Mathf.Min(seconds, 0.1f));
            if (secondGolem != null) secondGolem.Simulate(Mathf.Min(seconds, 0.1f));
            if (partnerRig != null) partnerRig.Simulate(Mathf.Min(seconds, 0.1f));
            if (playerAnimator != null) playerAnimator.Simulate(Mathf.Min(seconds, 0.1f));
            foreach (var rig in goblinRigs)
                if (rig != null && rig.isActiveAndEnabled) rig.Simulate(Mathf.Min(seconds, 0.1f));
        }

        private RectangleGhostPreview ghosts;
        private SpriteRenderer aimMarker;
        private RectangleCombat drawnWorld;
        private int attackOverlayStart;

        public void PreparePreview(RectanglePlan plan)
        {
            var last = plan.Frames[plan.Frames.Count - 1];
            EnsurePlayers(last, preview: true);
            EnsureGoblinRigs(last);
            if (ghosts == null || ghosts.FighterCount != last.Fighters.Count)
            {
                ghosts?.Dispose();
                ghosts = new RectangleGhostPreview(playerAnimator, playerBody, this, last.Fighters.Count);
            }
            ghosts.Capture(plan, playerAnimator, this);
        }

        public RectangleCombat DrawPreview(RectanglePlan plan, float time)
        {
            if (aimMarker != null) aimMarker.enabled = false;
            var future = ghosts.Draw(plan, time, out float blend);
            if (future.IsFinal) ShowDungeonPreview(future);
            DrawAttackEffects(future, blend);
            return future;
        }

        public void HidePreview()
        {
            ghosts?.Hide();
            if (aimMarker != null) aimMarker.enabled = true;
            if (drawnWorld?.IsFinal == true) ShowDungeonPreview(drawnWorld);
            if (drawnWorld != null) DrawAttackEffects(drawnWorld);
        }

        private void OnDestroy()
        {
            UnbindLevel();
            if (particleSprite != null) Destroy(particleSprite);
            if (particleTexture != null) Destroy(particleTexture);
        }

        public void ResetRig() 
        {
            if (mage != null) mage.ResetRig();
            if (enemyGolem != null) enemyGolem.ResetRig();
            if (secondGolem != null) secondGolem.ResetRig();
            if (playerAnimator != null) playerAnimator.ResetRig();
            if (partnerRig != null) partnerRig.ResetRig();
            foreach (var rig in goblinRigs)
            {
                if (rig == null) continue;
                rig.ResetRig();
                rig.gameObject.SetActive(false);
            }
        }

        internal bool HasAuthoredSpawn => playerSpawn != null;

        internal Vector2 PlayerSpawn(ProceduralTerrainMap map, RectangleTerrain collision, RectangleFighter fighter)
        {
            float x = HasAuthoredSpawn ? playerSpawn.position.x : map.Layout.WorldBounds.center.x - 1.5f;
            return collision.GroundedSpawn(x, HasAuthoredSpawn ? playerSpawn.position.y : null, fighter);
        }

        public void PlaceOnTerrain(ProceduralTerrainMap map)
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            world.Terrain = new RectangleTerrain(map);
            Vector2 spawn = PlayerSpawn(map, world.Terrain, world.Player);
            world.Player.X = spawn.x;
            world.Player.Y = spawn.y;
            world.PositionGolemPair(HasAuthoredSpawn ? spawn.y : null);
            var golem = world.Fighters[1];
            
            playerBody.transform.position = new Vector3(spawn.x, spawn.y + 0.9f, 0);
            playerBody.transform.localScale = new Vector3(0.9f, 1.8f, 1);
            
            if (enemyBody != null)
                enemyBody.transform.position = new Vector3(golem.X, golem.Y + 0.9f, 0);
            
            if (enemyGolem != null)
            {
                enemyGolem.PlaceAtFeet(new Vector2(golem.X, golem.Y), golem.Facing);
            }
            if (playerAnimator != null)
            {
                playerAnimator.PlaceAtFeet(spawn, 1);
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

        public void Draw(RectangleCombat world, float aimDirection = 0, RectangleCombat next = null, float blend = 0)
        {
            used = 0;
            EnsurePlayers(world);
            if (displayedPlayer != world.ActiveIndex)
            {
                displayedPlayer = world.ActiveIndex;
                if (playerAnimator != null) playerAnimator.ResetRig();
                if (partnerRig != null) partnerRig.ResetRig();
            }
            Color playerColor = PlayerPhysicsAnimator.ClassTint(world.Player.Class, world.IsFinal);
            float playerBlend = next != null && next.Player.BlinkFrame > world.Player.BlinkFrame ? 0 : blend;
            
            // Draw Player or Physics Rig
            if (playerAnimator != null)
            {
                var fighter = world.Player.Copy();
                fighter.X = Mathf.Lerp(fighter.X, next?.Player.X ?? fighter.X, playerBlend);
                fighter.Y = Mathf.Lerp(fighter.Y, next?.Player.Y ?? fighter.Y, playerBlend);
                if (aimDirection != 0) fighter.Facing = aimDirection < 0 ? -1 : 1;
                playerAnimator.Show(fighter, world.Frame, false, world.IsFinal);
                playerBody.enabled = false;
            }
            else 
            {
                DrawBody(playerBody, world.Player, next?.Player, playerBlend, playerColor, aimDirection);
            }

            EnsureGoblinRigs(world);
            DrawFinishPoint(world);
            float enemyFeet = float.PositiveInfinity, enemyTop = float.NegativeInfinity;
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                var fighter = world.DisplayFighter(i).Copy();
                var following = next != null && i < next.Fighters.Count ? next.DisplayFighter(i) : fighter;
                fighter.X = Mathf.Lerp(fighter.X, following.X, blend);
                fighter.Y = Mathf.Lerp(fighter.Y, following.Y, blend);
                var rig = EnemyRig(i);
                var body = EnemyBody(i);
                Color color = fighter.Charmed ? Violet : Amber;
                float visualTop = fighter.Y + fighter.BodyHeight;
                if (fighter.IsPlayer)
                {
                    if (partnerRig != null) partnerRig.Show(fighter, world.Frame, false, world.IsFinal);
                }
                else if (fighter.IsBossMage)
                {
                    mage.Show(fighter);
                    if (world.BossAwake && fighter.IsAlive) DrawHealthBar(fighter.X, visualTop, fighter, Violet);
                }
                else if (fighter.IsTurret)
                {
                    ShowTurret(turrets[i], fighter);
                    if (fighter.IsAlive && !fighter.Concealed) DrawHealthBar(fighter.X, visualTop, fighter, color);
                }
                else if (rig != null)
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

                if (!fighter.IsAlive || !world.InEncounter(fighter)) continue;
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
            DrawAttackEffects(world, blend);
            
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
            if (fighter.IsHidden) color = Color.Lerp(color, PlayerPhysicsAnimator.HiddenTint, 0.6f);
            body.color = !fighter.IsAlive ? Color.Lerp(color, Color.gray, 0.65f)
                : fighter.HurtFlash > 0 ? Color.Lerp(color, Color.white, fighter.HurtFlash / 5f) : color;
            if (!fighter.IsAlive) return;
            if (action == CombatMove.Dodge)
            {
                body.transform.rotation = Quaternion.Euler(0, 0, -facing * elapsed * 45);
                body.transform.position = new Vector3(x, y + 0.5f, 0);
                body.transform.localScale *= 0.6f;
            }
            if (!fighter.IsPlayer) DrawHealthBar(x, y + fighter.BodyHeight, fighter, color);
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
            if (fighter.IsPlayer || fighter.Stun > 0 || spec.Damage <= 0 || spec.Projectile || strike <= 0.001f ||
                (action is CombatMove.Punch or CombatMove.Uppercut) || RectangleCombat.IsGolemRangedMove(action)) return;
            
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
            float barWidth = fighter.IsPlayer ? 1.1f : 1.65f;
            Box(x, barY, barWidth, 0.07f, new Color(0.2f, 0.25f, 0.3f));
            float fill = barWidth * fighter.Health / fighter.MaxHealth;
            if (fill > 0) Box(x - (barWidth - fill) / 2, barY, fill, 0.07f, color);
        }

        private SpriteRenderer Box(float x, float y, float width, float height, Color color, float angle = 0, bool glow = false)
        {
            if (used == overlays.Count)
            {
                var go = new GameObject("Combat overlay");
                go.transform.SetParent(transform, false);
                var sprite = go.AddComponent<SpriteRenderer>();
                sprite.sprite = playerBody.sprite;
                sprite.sortingOrder = 10;
                overlays.Add(sprite);
            }
            var item = overlays[used++];
            item.enabled = true;
            item.sprite = playerBody.sprite;
            item.sharedMaterial = glow ? GlowMaterial : playerBody.sharedMaterial;
            item.transform.position = new Vector3(x, y, 0);
            item.transform.localScale = new Vector3(width, height, 1);
            item.transform.rotation = Quaternion.Euler(0, 0, angle);
            item.color = color;
            return item;
        }

    }
}
