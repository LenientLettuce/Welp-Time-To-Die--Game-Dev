using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using WelpTimeToDie.Cameras;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    [ExecuteAlways]
    public sealed partial class RectangleArena : MonoBehaviour
    {
        [SerializeField] private RectangleStage stage;
        [SerializeField] private TMPro.TMP_FontAsset hudFont;
        private ProceduralTerrainMap terrain;
        private MapCameraController mapCamera;
        private bool practice;
        private float? bossSpawnX;
        private VisorPhysics visors;

        private readonly ArenaAnalytics analytics = new ArenaAnalytics();
        private readonly ArenaActionSelection action = new ArenaActionSelection();
        private readonly ArenaPreview preview = new ArenaPreview();

        private RectangleCombat world;
        public static FighterClass FirstClass = FighterClass.Barbarian;
        public static FighterClass SecondClass = FighterClass.Wizard;
        public static bool TwoPlayers;
        private RectanglePlan.Order? lockedOrder;
        private bool tutorial;
        private bool partnerGuidePending;
        private bool HasBoundLevel => stage != null && terrain != null && mapCamera != null;
        private FighterClass? playerClass;
        private RectanglePlan plan;
        private TerrainHeightMap initialMap;
        private TerrainFeatureState initialTerrain;
        private bool runtimeHud;
        private MapCameraInput mapInput;
        private ArenaHud hud;
        private GameObject fallbackEventSystem;

        private RectanglePlan activePlan;
        private int playbackIndex;
        private double playbackTime;
        private bool playing;
        private bool paused;

        public RectangleCombat World => world;
        public RectanglePlan CurrentPlan => plan;
        public bool IsPlaying => playing;
        public bool IsWatching => preview.Visible;
        public bool IsPaused => paused || Time.timeScale == 0;
        public event System.Action PauseRequested;
        public event System.Action<bool> ContinueRequested;

        private bool Choosing => !playing && world != null && !world.Finished && world.Player.IsReady;
        private bool UsesMovementAim => action.UsesMovementAim(world.Player);
        private int DefenseDuration => (int)(action.Move == CombatMove.MiniShield ? hud.ShieldDuration.value : hud.BlockDuration.value);
        private bool IsArcanePush => action.IsArcanePush(world.Player);
        private bool WaitingForPartner => world.HasLivingPartner && world.ActiveIndex == 0 &&
            world.Player.IsReady && world.Fighters[world.PartnerIndex].IsReady && !lockedOrder.HasValue;

        internal void BindLevel(ProceduralTerrainMap map, MapCameraController camera, bool isPractice,
            Transform spawn, SpriteRenderer enemyBody, GolemPhysicsAnimator enemyGolem, GameObject shieldGoblin,
            GameObject spearGoblin, GameObject axeGoblin, BossMagePhysicsAnimator mage,
            GundamPhysicsAnimator turret, GameObject summonedGolem)
        {
            terrain = map;
            mapCamera = camera;
            practice = isPractice;
            bossSpawnX = mage != null ? mage.transform.position.x : (float?)null;
            stage.BindDungeon(mage, turret, summonedGolem);
            tutorial = camera.gameObject.scene.name == "Tutorial";
            partnerGuidePending = tutorial && TwoPlayers;
            playerClass = FirstClass;
            stage.BindLevel(camera.GetComponent<Camera>(), spawn, enemyBody, enemyGolem, shieldGoblin, spearGoblin, axeGoblin, map);
        }

        internal void UnbindLevel()
        {
            hud?.CloseGuide();
            partnerGuidePending = false;
            if (stage != null) stage.UnbindLevel();
            terrain = null;
            mapCamera = null;
            initialMap = null;
            initialTerrain = null;
            renderedTerrain = null;
        }

        private void OnEnable()
        {
            if (stage == null || hudFont == null || terrain == null) return;
            runtimeHud = Application.IsPlaying(gameObject);
            if (hud == null)
            {
                hud = new ArenaHud(transform, hudFont, runtimeHud);
                if (runtimeHud) BindHudInputs();
            }
            hud.Root.gameObject.SetActive(true);
            terrain.Generated += OnMapGenerated;
            if (!runtimeHud)
            {
                if (terrain.HeightMap != null) stage.PlaceOnTerrain(terrain);
                mapCamera.FollowPlayer(stage.PlayerFollowTarget);
                RefreshEditorHud();
                return;
            }

            EnsureEventSystem();
            mapInput = mapCamera.GetComponent<MapCameraInput>();
            if (mapInput != null)
            {
                mapInput.IsPointerOverHud = hud.Contains;
                mapInput.IsRightClickCaptured = point => Choosing && action.TargetsEnemies && hud.SpellTargetAt(point) > 0;
            }
            Application.wantsToQuit += FinishRunOnQuit;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += FinishRunOnPlayModeExit;
#endif
            Restart("game_start");
            if (tutorial) hud.BeginGuide(world.Player.Class, Select, coOp: world.HasLivingPartner);
        }

        private void EnsureEventSystem()
        {
            foreach (var input in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (input.gameObject.scene == terrain.gameObject.scene) return;
            fallbackEventSystem = new GameObject("Combat HUD Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            fallbackEventSystem.transform.SetParent(terrain.transform, false);
        }

        private void BindHudInputs()
        {
            foreach (var pair in hud.Moves)
            {
                var move = pair.Key;
                pair.Value.onClick.AddListener(() => Select(move));
            }
            hud.Go.onClick.AddListener(Commit);
            hud.Preview.onClick.AddListener(TogglePreview);
            hud.Reset.onClick.AddListener(Restart);
            hud.Rematch.onClick.AddListener(Restart);
            hud.ContinueLevel.onClick.AddListener(() => ContinueRequested?.Invoke(world.Won && !world.IsFinal));
            hud.GamePause.onClick.AddListener(() => PauseRequested?.Invoke());
            hud.Pause.onClick.AddListener(TogglePlaybackPause);
            hud.StepFrame.onClick.AddListener(StepFrame);
            hud.AimLeft.onClick.AddListener(() => Aim(-1));
            hud.AimRight.onClick.AddListener(() => Aim(1));
            hud.Dial.AimChanged += SetMovementAim;
            hud.WaitDuration.onValueChanged.AddListener(SetWaitDuration);
            hud.BlockDuration.onValueChanged.AddListener(_ => RefreshPrediction());
            hud.ShieldDuration.onValueChanged.AddListener(_ => RefreshPrediction());
            hud.PushStrength.onValueChanged.AddListener(_ => RefreshPrediction());
            hud.Recommendation.onClick.AddListener(UseRecommendedBlock);
            hud.Generate.onClick.AddListener(() => { terrain?.Generate(hud.Seed.text); mapCamera?.RecenterOnPlayer(); });
            hud.Randomize.onClick.AddListener(() => { terrain?.GenerateRandomMap(); mapCamera?.RecenterOnPlayer(); });
            hud.Recenter.onClick.AddListener(() => mapCamera?.RecenterOnPlayer());

        }

        public void Aim(float facing)
        {
            if (!Choosing || action.TargetsEnemies || IsArcanePush) return;

            if (UsesMovementAim)
            {
                float direction = facing < 0 ? -1 : 1;
                SetMovementAim(new Vector2(direction * action.MovementAim.magnitude, 0));
            }
            else if (action.SetDirection(facing))
            {
                RefreshPrediction();
            }
        }

        private void SetMovementAim(Vector2 aim)
        {
            if (Choosing && UsesMovementAim && action.SetMovementAim(aim))
            {
                RefreshPrediction();
            }
        }

        public void StepFrame()
        {
            if (Time.timeScale == 0 || hud == null || hud.Guiding || !HasBoundLevel) return;
            if (world == null || world.Finished) return;
            if (!playing && plan == null)
            {
                if (WaitingForPartner || lockedOrder.HasValue) return;
                var next = world.Copy();
                next.Step();
                next.PlanEnemies();
                ApplyCombatFrame(next);
                if (!world.Player.IsAlive && !world.Finished)
                {
                    world.PassTurn();
                    action.Reset(world.Player);
                }
                paused = true;
                RefreshPrediction();
                stage.AdvanceRig(1f / RectangleStage.PlaybackRate);
                return;
            }
            if (!playing) Commit();
            if (!playing) return;
            paused = true;
            AdvancePlanFrame();
            playbackTime = 0;
            if (playbackIndex == activePlan.Frames.Count) FinishPlayback();
            else Render();
            stage.AdvanceRig(1f / RectangleStage.PlaybackRate);
        }

        public void Restart()
        {
            hud?.CloseGuide();
            partnerGuidePending = tutorial && TwoPlayers;
            Restart("reset");
            if (tutorial) hud.BeginGuide(world.Player.Class, Select, coOp: world.HasLivingPartner);
        }

        public void StyleNavigationButton(UnityEngine.UI.Button button) => hud?.StyleNavigationButton(button);

        public void SelectClass(FighterClass character)
        {
            if (!runtimeHud || playing || playerClass == character) return;
            if (character is not (FighterClass.Barbarian or FighterClass.Rogue or FighterClass.Wizard)) return;
            FirstClass = character;
            playerClass = character;
            Restart("character_changed");
        }

        private void OnMapGenerated()
        {
            if (runtimeHud) Restart("map_changed");
            else RefreshEditorHud();
        }

        private void RefreshEditorHud()
        {
            if (hud == null) return;
            world = CreateStartingWorld(false);
            action.Select(practice ? CombatMove.Move : CombatMove.Punch);
            plan = null;
            Render();
        }

        private void Restart(string reason)
        {
            analytics.EndRun(reason);
            preview.Hide(stage, terrain);
            paused = false;
            world = CreateStartingWorld(true);
            lockedOrder = null;
            stage.ResetRig();
            ResetAction();
            playing = false;
            activePlan = null;
            playbackTime = 0;
            if (runtimeHud && !practice) analytics.StartRun(world, reason);
            RefreshPrediction();
            mapCamera?.FollowPlayer(stage.PlayerFollowTarget);
        }

        private RectangleCombat CreateStartingWorld(bool restoreTerrain)
        {
            FighterClass character = playerClass ?? FighterClass.Barbarian;
            var world = bossSpawnX.HasValue ? RectangleCombat.CreateDungeon(character)
                : practice ? RectangleCombat.CreatePractice(character) : RectangleCombat.CreateGolemPair(character);
            if (restoreTerrain && bossSpawnX.HasValue) world.Visors = visors ??= new VisorPhysics();
            float? spawnHeight = null;
            if (terrain != null && terrain.HeightMap != null)
            {
                if (restoreTerrain)
                {
                    if (initialMap != terrain.HeightMap)
                    {
                        initialMap = terrain.HeightMap;
                        initialTerrain = terrain.Features.State.Copy();
                    }
                    terrain.Features.RestoreCommitted(initialTerrain);
                }
                world.Terrain = new RectangleTerrain(terrain);
                Vector2 spawn = stage.PlayerSpawn(terrain, world.Terrain, world.Player);
                world.Player.X = spawn.x;
                world.Player.Y = spawn.y;
                world.Player.TerrainGrounded = !world.Terrain.Fits(spawn.x, spawn.y - 0.035f, world.Player);
                if (stage.HasAuthoredSpawn) spawnHeight = spawn.y;
                if (tutorial) world.Fighters.RemoveAt(2);
                if (bossSpawnX.HasValue) world.PopulateDungeon(terrain.TrailingSurfaceWidth, bossSpawnX.Value);
                else if (!practice) world.PositionGolemPair(spawnHeight);
            }
            else if (!practice && !bossSpawnX.HasValue) stage.SetStartingPositions(world);
            if (!practice && !tutorial && !bossSpawnX.HasValue) world.SetUpMapEncounter();
            if (restoreTerrain && TwoPlayers) world.AddPartner(SecondClass, spawnHeight);
            return world;
        }

        public void Select(CombatMove move)
        {
            if (playing || world == null || world.Finished || action.Move == move) return;

            action.Select(move);
            RefreshPrediction();
        }

        private void SetWaitDuration(float frames)
        {
            if (!Choosing || action.Move != CombatMove.Wait) return;

            action.SetWaitFrames((int)frames);
            RefreshPrediction();
        }

        private void TogglePreview()
        {
            preview.Toggle();
            ArenaHud.Label(hud.Preview, preview.Enabled ? "[x] Preview" : "[ ] Preview");
            if (!preview.Enabled && preview.Visible) preview.Hide(stage, terrain);
        }

        private void UseRecommendedBlock()
        {
            if (action.RecommendedBlockFrames > 0) hud.BlockDuration.value = action.RecommendedBlockFrames;
        }

        private void RefreshPrediction()
        {
            if (world == null) return;

            plan = action.CreatePlan(world, DefenseDuration, hud.PushStrength.value / 100f, Choosing, lockedOrder);
            Render();
        }

        public void Commit()
        {
            if (Time.timeScale == 0 || hud == null || hud.Guiding || !HasBoundLevel) return;
            if (playing)
            {
                if (paused) TogglePlaybackPause();
                return;
            }
            if (world == null || plan == null) return;
            if (WaitingForPartner)
            {
                lockedOrder = action.CreateOrder(world, DefenseDuration, hud.PushStrength.value / 100f);
                world.PassTurn();
                ResetAction();
                RefreshPrediction();
                ShowPartnerGuide();
                return;
            }
            activePlan = plan;
            playing = true;
            paused = false;
            playbackIndex = 0;
            playbackTime = 0;
            Render();
        }

        private void TogglePlaybackPause()
        {
            if (!playing) return;
            paused = !paused;
            Render();
        }

        private void FinishPlayback()
        {
            bool acted = activePlan.StartedMove != CombatMove.None || activePlan.TeammateOrder.HasValue;
            lockedOrder = null;
            world.FocusNextRound();
            if (!world.Finished && (acted || world.Player.IsReady)) ResetAction();
            playing = paused = false;
            activePlan = null;
            playbackTime = 0;
            RefreshPrediction();
            ShowPartnerGuide();
        }

        private void ResetAction()
        {
            action.Reset(world.Player);
            if (practice) action.Select(CombatMove.Move);
            hud.BlockDuration.SetValueWithoutNotify(RectangleCombat.DefaultBlockFrames);
            hud.ShieldDuration.SetValueWithoutNotify(RectangleCombat.MaxMiniShieldFrames);
            hud.PushStrength.SetValueWithoutNotify(60);
        }

        private void ShowPartnerGuide()
        {
            if (!partnerGuidePending || !Choosing || world.ActiveIndex != world.PartnerIndex) return;
            partnerGuidePending = false;
            if (world.Player.Class != world.Fighters[0].Class)
                hud.BeginGuide(world.Player.Class, Select, coOp: true, classOnly: true);
        }

        private bool AdvancePlanFrame()
        {
            var next = activePlan.Frames[playbackIndex];
            bool impact = false;
            for (int i = 0; i < world.Fighters.Count; i++) impact |= next.Fighters[i].Health < world.Fighters[i].Health;
            if (playbackIndex == 0)
            {
                if (activePlan.TeammateOrder is { } teammate)
                    analytics.RecordMove(world.Fighters[teammate.FighterIndex], teammate.Move);
                analytics.RecordMove(world.Player, activePlan.StartedMove);
            }
            playbackIndex++;
            ApplyCombatFrame(next.Copy());
            return impact;
        }

        private void ApplyCombatFrame(RectangleCombat next)
        {
            var previous = world;
            world = next;
            GameSound.Resolve(next);
            analytics.RecordFrame(previous, next);
        }

        private void Update()
        {
            if (!runtimeHud || !HasBoundLevel) return;
            if (Time.timeScale == 0) return;
            analytics.SendStartupEvents();
            if (world == null) return;
            ShowPartnerGuide();
            if (hud.Guiding || HandleKeyboardInput()) return;
            if (!playing)
            {
                HandleArenaPointerInput();
                preview.Update(stage, terrain, world, plan, Time.unscaledDeltaTime);
                return;
            }
            if (paused) { Render(); return; }
            stage.AdvanceRig(Time.unscaledDeltaTime);
            playbackTime += Time.unscaledDeltaTime;
            while (playing && playbackTime >= 1d / RectangleStage.PlaybackRate)
            {
                playbackTime -= 1d / RectangleStage.PlaybackRate;
                bool impact = AdvancePlanFrame();
                if (playbackIndex == activePlan.Frames.Count)
                {
                    FinishPlayback();
                    break;
                }
                else Render();
                if (impact) { playbackTime = -0.065; break; }
            }
            if (playing) Render();
        }

        private bool HandleKeyboardInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || hud.Seed.isFocused) return false;

            if (keyboard.rKey.wasPressedThisFrame)
            {
                Restart();
                return true;
            }

            if (!playing && !world.Finished)
            {
                bool first = world.ActiveIndex == 0;
                if ((first ? keyboard.aKey : keyboard.jKey).wasPressedThisFrame) Aim(-1);
                if ((first ? keyboard.dKey : keyboard.lKey).wasPressedThisFrame) Aim(1);
                if ((first ? keyboard.sKey : keyboard.kKey).wasPressedThisFrame)
                {
                    Commit();
                    return true;
                }
            }

            var focused = EventSystem.current?.currentSelectedGameObject;
            if (keyboard.enterKey.wasPressedThisFrame && (focused == null || focused.GetComponent<Button>() == null))
                Commit();
            return false;
        }

        private void HandleArenaPointerInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Choosing) return;

            bool leftClick = mouse.leftButton.wasPressedThisFrame;
            if (!leftClick && !mouse.rightButton.wasPressedThisFrame) return;

            var camera = stage.ArenaCamera;
            Vector2 screen = mouse.position.ReadValue();
            if (!camera.pixelRect.Contains(screen) || hud.Contains(screen)) return;

            if (action.TargetsEnemies)
            {
                if (action.ChangeSpellTarget(world, hud.SpellTargetAt(screen), leftClick))
                {
                    RefreshPrediction();
                }
                return;
            }

            if (!leftClick || IsArcanePush) return;

            Vector3 point = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
            if (!UsesMovementAim)
            {
                Aim(point.x < world.Player.X ? -1 : 1);
                return;
            }

            Vector2 offset = (Vector2)point - RectangleCombat.CorePosition(world.Player);
            if (offset.sqrMagnitude > 0.001f)
                SetMovementAim(offset.normalized * action.MovementAim.magnitude);
        }

        private void LateUpdate()
        {
            if (!runtimeHud || !HasBoundLevel || world == null || hud?.Root == null) return;
            if (Time.timeScale == 0) return;
            hud.UpdateStatusLayout();
            hud.ShowSpellTargets(world, stage, Choosing && action.TargetsEnemies && world.CanStart(world.ActiveIndex, action.Move),
                action.Move, action.SpellTargets);
            if (mapCamera == null) return;
            hud.Recenter.gameObject.SetActive(mapCamera.IsBrowsing);
            float height = hud.Root.rect.height;
            if (height <= 0) return;
            var lowerPanel = hud.Advanced.gameObject.activeSelf ? hud.Advanced : hud.Footer;
            float bottom = (lowerPanel.offsetMax.y + 6f) / height;
            float top = 1f + (hud.Header.offsetMin.y - 6f) / height;
            Vector2 enemyBounds = stage.EnemyVerticalBounds;
            mapCamera.SetCombatFraming(new Vector2(Mathf.Clamp01(bottom), Mathf.Clamp01(top)),
                new Vector2(world.Player.Y, enemyBounds.x),
                new Vector2(world.Player.BodyHeight, enemyBounds.y - enemyBounds.x));
        }

        private bool FinishRunOnQuit()
        {
            analytics.EndRun("quit");
            return true;
        }

#if UNITY_EDITOR
        private void FinishRunOnPlayModeExit(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) FinishRunOnQuit();
        }
#endif

        private void OnDisable()
        {
            Application.wantsToQuit -= FinishRunOnQuit;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= FinishRunOnPlayModeExit;
#endif
            if (mapInput != null)
            {
                mapInput.IsPointerOverHud = null;
                mapInput.IsRightClickCaptured = null;
            }
            mapInput = null;
            if (terrain != null) terrain.Generated -= OnMapGenerated;
            if (runtimeHud)
            {
                analytics.EndRun("arena_closed");
                preview.Reset();
                hud?.CloseGuide();
                if (fallbackEventSystem != null)
                {
                    fallbackEventSystem.SetActive(false);
                    Destroy(fallbackEventSystem);
                    fallbackEventSystem = null;
                }
                if (hud?.Root != null) hud.Root.gameObject.SetActive(false);
            }
            else
            {
                hud?.Dispose();
                hud = null;
            }
            visors?.Release();
            visors = null;
            runtimeHud = false;
            playing = paused = false;
            displayedSeed = null;
            world = null;
            plan = null;
            activePlan = null;
            lockedOrder = null;
        }

        private void OnDestroy() => hud?.Dispose();
    }
}
