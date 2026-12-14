using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using WelpTimeToDie.Cameras;

namespace WelpTimeToDie.RectanglePrototype
{
    [ExecuteAlways]
    public sealed class RectangleArena : MonoBehaviour
    {
        [SerializeField] private RectangleStage stage;
        private RectangleCombat world, playbackOrigin;
        private readonly ArenaAnalytics analytics = new ArenaAnalytics();
        [SerializeField] private Font hudFont;
        [SerializeField] private WelpTimeToDie.Levels.ProceduralTerrainMap terrain;
        [SerializeField] private WelpTimeToDie.Cameras.MapCameraController mapCamera;
        private const float DefaultMovementPower = 0.6f;
        private readonly Dictionary<CombatMove, Vector2> movementAims = new Dictionary<CombatMove, Vector2>();
        private readonly Dictionary<int, int> spellTargets = new Dictionary<int, int>();
        private int assignedMissiles;
        private bool paused;
        private ArenaHud hud;
        private bool runtimeHud;
        private MapCameraInput mapInput;
        private string displayedSeed;
        private FighterClass? playerClass;
        public RectangleCombat World => world;
        public RectanglePlan CurrentPlan => plan;
        public bool IsPlaying => playing;
        public bool IsWatching => previewPlan != null;
        public bool IsPaused => paused;
        private WelpTimeToDie.Levels.TerrainHeightMap initialMap;
        private WelpTimeToDie.Levels.TerrainFeatureState initialTerrain;
        private RectanglePlan plan, activePlan, previewPlan;
        private CombatMove selected = CombatMove.Punch;
        private float direction = 1;
        private int playbackIndex;
        private double playbackTime;
        private float previewTime;
        private int previewTerrainRevision = -1;
        private bool playing, showPreview = true;
        private int recommendedBlockFrames;

        private bool Choosing => !playing && world != null && !world.Finished && world.Player.IsReady;
        private bool UsesMovementAim => RectangleCombat.UsesMovementAim(selected) ||
            (world.Player.IsWizardPlayer && (selected == CombatMove.Backstep || selected == CombatMove.FlyUp || selected == CombatMove.Special));
        private bool TargetsEnemies => selected == CombatMove.MagicHit || selected == CombatMove.Charm;
        private bool IsArcanePush => world.Player.IsWizardPlayer && selected == CombatMove.Block;

        private void OnEnable()
        {
            if (stage == null || hudFont == null || !gameObject.scene.IsValid()) return;
            hud = new ArenaHud(transform, hudFont);
            if (terrain != null) terrain.Generated += OnMapGenerated;
            if (!Application.IsPlaying(gameObject))
            {
                RefreshEditorHud();
                return;
            }

            runtimeHud = true;
            if (EventSystem.current == null)
            {
                var inputSystem = new GameObject("Combat HUD Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                inputSystem.transform.SetParent(hud.Root, false);
            }
            foreach (var pair in hud.Moves)
            {
                var move = pair.Key;
                pair.Value.onClick.AddListener(() => Select(move));
            }
            hud.Go.onClick.AddListener(Commit);
            hud.Preview.onClick.AddListener(TogglePreview);
            hud.Reset.onClick.AddListener(Restart);
            hud.Rematch.onClick.AddListener(Restart);
            hud.Barbarian.onClick.AddListener(() => SelectClass(FighterClass.Barbarian));
            hud.Wizard.onClick.AddListener(() => SelectClass(FighterClass.Wizard));
            hud.Pause.onClick.AddListener(TogglePlaybackPause);
            hud.StepFrame.onClick.AddListener(StepFrame);
            hud.AimLeft.onClick.AddListener(() => Aim(-1));
            hud.AimRight.onClick.AddListener(() => Aim(1));
            hud.Dial.AimChanged += SetMovementAim;
            hud.BlockDuration.onValueChanged.AddListener(_ => RefreshPrediction());
            hud.PushStrength.onValueChanged.AddListener(_ => RefreshPrediction());
            hud.Recommendation.onClick.AddListener(UseRecommendedBlock);
            hud.Generate.onClick.AddListener(() => { terrain?.Generate(hud.Seed.text); mapCamera?.RecenterOnPlayer(); });
            hud.Randomize.onClick.AddListener(() => { terrain?.GenerateRandomMap(); mapCamera?.RecenterOnPlayer(); });
            hud.Recenter.onClick.AddListener(() => mapCamera?.RecenterOnPlayer());

            mapInput = mapCamera != null ? mapCamera.GetComponent<MapCameraInput>() : null;
            if (mapInput != null)
            {
                mapInput.IsPointerOverHud = hud.Contains;
                mapInput.IsRightClickCaptured = point => Choosing && TargetsEnemies && hud.SpellTargetAt(point) > 0;
            }
            Application.wantsToQuit += FinishRunOnQuit;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += FinishRunOnPlayModeExit;
#endif
            world = null;
            plan = null;
            playerClass = null;
            Restart("game_start");
        }

        public void Aim(float facing)
        {
            if (!Choosing || TargetsEnemies || IsArcanePush || selected == CombatMove.FlyUp) return;
            float nextDirection = facing < 0 ? -1 : 1;
            if (UsesMovementAim)
            {
                SetMovementAim(new Vector2(nextDirection * movementAims[selected].magnitude, 0));
                return;
            }
            if (direction == nextDirection) return;
            direction = nextDirection;
            RefreshPrediction();
        }

        private void SetMovementAim(Vector2 aim)
        {
            if (!Choosing || !UsesMovementAim) return;
            if (selected == CombatMove.FlyUp) aim = Vector2.up * aim.magnitude;
            if (movementAims[selected] == aim) return;
            movementAims[selected] = aim;
            if (Mathf.Abs(aim.normalized.x) > 0.01f) direction = Mathf.Sign(aim.x);
            RefreshPrediction();
        }

        public void StepFrame()
        {
            if (world == null || world.Finished) return;
            if (!playing && plan == null)
            {
                var next = world.Copy(); next.Step(); next.PlanEnemies();
                ApplyCombatFrame(next);
                paused = true; RefreshPrediction(); stage.AdvanceRig(1f / RectangleStage.PlaybackRate);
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

        public void Restart() => Restart("reset");

        public void SelectClass(FighterClass character)
        {
            if (!runtimeHud || playing || playerClass == character) return;
            if (character != FighterClass.Barbarian && character != FighterClass.Wizard) return;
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
            selected = CombatMove.Punch;
            plan = null;
            Render();
        }

        private void Restart(string reason)
        {
            analytics.EndRun(reason);
            HidePreview();
            paused = false;
            world = CreateStartingWorld(true);
            stage.ResetRig();
            selected = world.Player.IsWizardPlayer ? CombatMove.MagicHit : CombatMove.Punch;
            ClearSpellTargets();
            direction = 1;
            movementAims[CombatMove.Dash] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.DashKick] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Heavy] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Jump] = new Vector2(0.2f, 1f).normalized * DefaultMovementPower;
            movementAims[CombatMove.Backstep] = Vector2.left * DefaultMovementPower;
            movementAims[CombatMove.FlyUp] = Vector2.up * RectangleCombat.LegacyMovementPower;
            movementAims[CombatMove.Special] = new Vector2(1, 0.45f).normalized * DefaultMovementPower;
            hud.BlockDuration.SetValueWithoutNotify(RectangleCombat.DefaultBlockFrames);
            hud.PushStrength.SetValueWithoutNotify(60);
            playing = false;
            activePlan = null;
            playbackTime = 0;
            if (Application.isPlaying) analytics.StartRun(world, reason);
            RefreshPrediction();
            mapCamera?.FollowPlayer(stage.PlayerFollowTarget);
        }

        private RectangleCombat CreateStartingWorld(bool restoreTerrain)
        {
            var world = RectangleCombat.CreateGolemPair(playerClass ?? FighterClass.Barbarian);
            if (terrain != null && terrain.HeightMap != null)
            {
                if (restoreTerrain)
                {
                    if (initialMap != terrain.HeightMap)
                    { initialMap = terrain.HeightMap; initialTerrain = terrain.Features.State.Copy(); }
                    terrain.Features.RestoreCommitted(initialTerrain);
                }
                world.Terrain = new RectangleTerrain(terrain);
                float center = terrain.Layout.WorldBounds.center.x;
                world.Player.X = center - 1.5f;
                world.Player.Y = world.Terrain.Surface(world.Player.X);
                world.Player.TerrainGrounded = true;
                world.PositionGolemPair();
            }
            else stage.SetStartingPositions(world);
            world.SetUpMapEncounter();
            return world;
        }

        public void Select(CombatMove move)
        {
            if (playing || world == null || world.Finished || selected == move) return;
            if (playerClass.HasValue && world.Player.Class != playerClass.Value) return;

            selected = move;
            ClearSpellTargets();
            RefreshPrediction();
        }

        private void ClearSpellTargets()
        {
            spellTargets.Clear();
            assignedMissiles = 0;
        }

        private void ChangeSpellTarget(int index, bool add)
        {
            if (!world.CanTargetSpell(0, index)) return;
            spellTargets.TryGetValue(index, out int previous);
            if (selected == CombatMove.Charm)
            {
                if (!add && previous == 0) return;
                spellTargets.Clear();
                if (add) spellTargets[index] = 1;
            }
            else if (add && assignedMissiles < RectangleCombat.MaxMissiles)
            {
                spellTargets[index] = previous + 1;
                assignedMissiles++;
            }
            else if (!add && previous > 0)
            {
                if (previous == 1) spellTargets.Remove(index);
                else spellTargets[index] = previous - 1;
                assignedMissiles--;
            }
            else return;
            RefreshPrediction();
        }

        private void TogglePreview()
        {
            showPreview = !showPreview;
            ArenaHud.Label(hud.Preview, showPreview ? "[x] Preview" : "[ ] Preview");
            if (!showPreview && previewPlan != null) HidePreview();
        }

        private void UpdatePreview(float deltaTime)
        {
            if (!showPreview || playing || plan == null)
            {
                if (previewPlan != null) HidePreview();
                return;
            }
            if (previewPlan != plan)
            {
                stage.PreparePreview(world, plan);
                previewPlan = plan;
                previewTime = 0f;
            }
            else previewTime += deltaTime;

            var future = stage.DrawPreview(world, previewPlan, previewTime);
            if (terrain == null || future.Terrain == null) return;
            int revision = future.Terrain.State.Revision == world.Terrain.State.Revision ? -1 : future.Terrain.State.Revision;
            if (revision == previewTerrainRevision) return;
            if (revision < 0) terrain.Features.ClearPreview();
            else terrain.Features.Visuals.RenderPreview(future.Terrain.State);
            previewTerrainRevision = revision;
        }

        private void HidePreview()
        {
            stage?.HidePreview();
            if (previewTerrainRevision >= 0 && terrain != null) terrain.Features?.ClearPreview();
            previewTerrainRevision = -1;
            previewPlan = null;
        }

        private void UseRecommendedBlock()
        {
            if (recommendedBlockFrames > 0) hud.BlockDuration.value = recommendedBlockFrames;
        }

        private void RefreshPrediction()
        {
            if (world == null) return;
            recommendedBlockFrames = 0;
            if (UsesMovementAim)
            {
                Vector2 aim = movementAims[selected];
                Vector2 unit = aim.normalized;
                plan = RectanglePlan.Create(world, selected, unit.x, unit.y, aim.magnitude);
            }
            else if (TargetsEnemies)
            {
                for (int i = 1; i < world.Fighters.Count; i++)
                {
                    if (world.CanTargetSpell(0, i) || !spellTargets.Remove(i, out int count)) continue;
                    if (selected == CombatMove.MagicHit) assignedMissiles -= count;
                }
                plan = RectanglePlan.Create(world, selected, direction, 0, 1, RectangleCombat.DefaultBlockFrames, spellTargets);
            }
            else if (IsArcanePush)
                plan = RectanglePlan.Create(world, selected, direction, 0, hud.PushStrength.value / 100f);
            else if (selected == CombatMove.Block)
            {
                plan = RectanglePlan.Create(world, selected, direction, 0, 1, (int)hud.BlockDuration.value);
                if (Choosing) recommendedBlockFrames = RectanglePlan.RecommendBlockDuration(world, direction);
            }
            else plan = RectanglePlan.Create(world, selected, direction);
            Render();
        }

        public void Commit()
        {
            if (playing)
            {
                if (paused) TogglePlaybackPause();
                return;
            }
            if (world == null || plan == null) return;
            activePlan = plan;
            playbackOrigin = world;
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
            if (activePlan.StartedMove == CombatMove.MagicHit || activePlan.StartedMove == CombatMove.Charm)
                ClearSpellTargets();
            playing = paused = false;
            activePlan = null;
            playbackTime = 0;
            RefreshPrediction();
        }
        private bool AdvancePlanFrame()
        {
            var next = activePlan.Frames[playbackIndex];
            bool impact = false;
            for (int i = 0; i < world.Fighters.Count; i++) impact |= next.Fighters[i].Health < world.Fighters[i].Health;
            if (playbackIndex == 0) analytics.RecordMove(world.Player, activePlan.StartedMove);
            playbackIndex++;
            ApplyCombatFrame(next.Copy());
            return impact;
        }

        private void ApplyCombatFrame(RectangleCombat next)
        {
            var previous = world;
            world = next;
            analytics.RecordFrame(previous, next);
        }

        private void Update()
        {
            if (!runtimeHud) return;
            analytics.SendStartupEvents();
            if (world == null) return;
            var keyboard = Keyboard.current;
            var focused = EventSystem.current?.currentSelectedGameObject;
            if (keyboard != null && !hud.Seed.isFocused)
            {
                if (keyboard.rKey.wasPressedThisFrame) { Restart(); return; }
                if (keyboard.enterKey.wasPressedThisFrame && (focused == null || focused.GetComponent<Button>() == null)) Commit();
            }
            if (!playing)
            {
                var mouse = Mouse.current;
                if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && Choosing)
                {
                    Vector2 screen = mouse.position.ReadValue();
                    if (stage.ArenaCamera.pixelRect.Contains(screen) && !hud.Contains(screen))
                    {
                        bool leftClick = mouse.leftButton.wasPressedThisFrame;
                        if (TargetsEnemies)
                            ChangeSpellTarget(hud.SpellTargetAt(screen), leftClick);
                        else if (leftClick && !IsArcanePush && selected != CombatMove.FlyUp)
                        {
                            Vector3 point = stage.ArenaCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
                            if (UsesMovementAim)
                            {
                                Vector2 offset = (Vector2)point - RectangleCombat.CorePosition(world.Player);
                                if (offset.sqrMagnitude > 0.001f)
                                    SetMovementAim(offset.normalized * movementAims[selected].magnitude);
                            }
                            else Aim(point.x < world.Player.X ? -1 : 1);
                        }
                    }
                }
                UpdatePreview(Time.unscaledDeltaTime);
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

        private void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject) || world == null || hud == null) return;
            hud.ShowSpellTargets(world, stage, Choosing && TargetsEnemies && world.CanStart(0, selected),
                selected == CombatMove.MagicHit, spellTargets);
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

        private string EnemyIntent(RectangleFighter enemy)
        {
            var enemyMove = RectangleCombat.Spec(enemy, enemy.Move);
            int untilStrike = enemyMove.Startup - enemy.Elapsed;
            return !enemy.IsAlive ? "Defeated" : enemy.Charmed ? $"Charmed · {enemy.CharmedUntil - world.Frame}f"
                : enemy.Stun > 0 ? $"Stunned · {enemy.Stun}f"
                : enemy.Move == CombatMove.None ? "Ready"
                : untilStrike > 0 ? $"{enemyMove.Name} · hits in {untilStrike}f"
                : enemyMove.Damage > 0 && enemy.Elapsed >= enemyMove.Startup + enemyMove.Active ? $"Recovering · {enemy.Remaining}f"
                : $"{enemyMove.Name} · {enemy.Remaining}f left";
        }

        private WelpTimeToDie.Levels.TerrainFeatureState renderedTerrain;
        private void Render()
        {
            hud.ShowFighters(world.Fighters, EnemyIntent);
            RenderResult();
            bool choosing = Choosing;
            hud.Barbarian.interactable = hud.Wizard.interactable = runtimeHud && !playing;
            ArenaHud.Selected(hud.Barbarian, world.Player.Class == FighterClass.Barbarian);
            ArenaHud.Selected(hud.Wizard, world.Player.IsWizardPlayer);
            foreach (var pair in hud.Moves)
            {
                bool wizardMove = pair.Key == CombatMove.Special || pair.Key == CombatMove.MagicHit ||
                    pair.Key == CombatMove.Charm || pair.Key == CombatMove.FlyUp;
                bool meleeMove = pair.Key == CombatMove.Punch || pair.Key == CombatMove.Uppercut ||
                    pair.Key == CombatMove.Kick || pair.Key == CombatMove.DashKick ||
                    pair.Key == CombatMove.Sweep || pair.Key == CombatMove.Heavy;
                pair.Value.gameObject.SetActive(wizardMove ? world.Player.IsWizardPlayer : !meleeMove || !world.Player.IsWizardPlayer);
                var move = RectangleCombat.Spec(world.Player, pair.Key);
                int recharge = world.Player.Cooldowns[(int)pair.Key];
                int duration = pair.Key == CombatMove.Block && !world.Player.IsWizardPlayer
                    ? (int)hud.BlockDuration.value : Mathf.Max(1, move.Duration);
                string name = pair.Key == CombatMove.Wait ? "Wait" : move.Name;
                string cost = pair.Key == CombatMove.MagicHit
                    ? (assignedMissiles > 0 ? $"{RectangleCombat.MissileCastFrames(assignedMissiles)}f" : "7–13f")
                    : $"{duration}f";
                ArenaHud.Label(pair.Value, recharge > 0 ? $"{name}  {recharge}f CD" : $"{name}  {cost}");
                pair.Value.interactable = choosing && world.CanStart(0, pair.Key);
                ArenaHud.Selected(pair.Value, selected == pair.Key);
            }
            ArenaHud.Label(hud.Go, paused ? "Resume >" : !world.Player.IsReady && !world.Finished ? "Continue >" : "Execute move >");
            hud.Go.interactable = playing ? paused : plan != null;
            ArenaHud.Label(hud.Pause, paused ? "Resume" : "Pause");
            hud.Pause.interactable = playing;
            hud.Feedback.text = playing ? (paused ? "Playback paused" : "Resolving move")
                : choosing && TargetsEnemies && world.CanStart(0, selected)
                    ? selected == CombatMove.Charm ? "Left-click an enemy to charm" : $"{assignedMissiles}/3 missiles · left-click + / right-click −"
                : choosing && plan == null ? "Choose an available move" : string.Empty;
            hud.AimLeft.interactable = hud.AimRight.interactable = choosing && !TargetsEnemies && !IsArcanePush && selected != CombatMove.FlyUp;
            bool showBlock = selected == CombatMove.Block && !world.Finished;
            hud.Block.SetActive(showBlock);
            hud.BlockDuration.gameObject.SetActive(!IsArcanePush);
            hud.PushStrength.gameObject.SetActive(IsArcanePush);
            hud.Recommendation.gameObject.SetActive(!IsArcanePush);
            hud.BlockDuration.interactable = hud.PushStrength.interactable = choosing;
            if (showBlock)
            {
                hud.BlockTitle.text = IsArcanePush ? "SHOCKWAVE STRENGTH" : "BLOCK DURATION";
                int duration = (int)hud.BlockDuration.value;
                hud.BlockReadout.text = IsArcanePush ? $"{hud.PushStrength.value:0}% strength"
                    : $"{duration}f guard / {RectangleCombat.BlockRecharge(duration)}f recharge";
                ArenaHud.Label(hud.Recommendation, recommendedBlockFrames > 0 ? $"Use recommended {recommendedBlockFrames}f"
                    : world.Player.Cooldowns[(int)CombatMove.Block] > 0 ? "Block is recharging" : "No blockable hit forecast");
                hud.Recommendation.interactable = choosing && recommendedBlockFrames > 0;
            }

            hud.Movement.SetActive(UsesMovementAim && !world.Finished);
            hud.Dial.Interactable = choosing && plan != null;
            float facing = direction;
            bool horizontalAim = true;
            if (UsesMovementAim)
            {
                Vector2 aim = movementAims[selected];
                Vector2 unit = aim.normalized;
                facing = Mathf.Abs(unit.x) > 0.01f ? Mathf.Sign(unit.x) : world.Player.Facing;
                horizontalAim = Mathf.Abs(unit.y) < 0.01f;
                int degrees = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(unit.y, unit.x) * Mathf.Rad2Deg, 360f)) % 360;
                hud.MovementTitle.text = RectangleCombat.Spec(world.Player, selected).Name;
                hud.MovementReadout.text = selected == CombatMove.FlyUp ? $"{Mathf.RoundToInt(aim.magnitude * 100f)}% lift"
                    : $"{degrees}° / {Mathf.RoundToInt(aim.magnitude * 100f)}% power";
                hud.Dial.SetAim(aim);
            }
            ArenaHud.Selected(hud.AimLeft, horizontalAim && facing < 0);
            ArenaHud.Selected(hud.AimRight, horizontalAim && facing > 0);
            hud.FrameCount.text = $"Frame {world.Frame} / {RectangleCombat.FramesPerSecond} Hz combat";
            hud.Generate.interactable = hud.Randomize.interactable = !playing;
            hud.Recenter.gameObject.SetActive(mapCamera != null && mapCamera.IsBrowsing);
            if (terrain != null && displayedSeed != terrain.CurrentSeed)
            {
                displayedSeed = terrain.CurrentSeed;
                hud.MapInfo.text = $"{terrain.Settings.WidthInBlocks} x {terrain.Settings.HeightInBlocks} blocks  |  Current seed {displayedSeed}";
                hud.Seed.SetTextWithoutNotify(displayedSeed);
            }
            if (!Application.IsPlaying(gameObject)) return;
            RectangleCombat nextVisual = playing && playbackIndex < activePlan.Frames.Count
                ? activePlan.Frames[playbackIndex] : null;
            if (terrain != null && world.Terrain != null && renderedTerrain != world.Terrain.State)
            {
                terrain.Features.RestoreCommitted(world.Terrain.State);
                renderedTerrain = world.Terrain.State;
                previewTerrainRevision = -1;
            }
            stage.Draw(world, choosing && !TargetsEnemies && !IsArcanePush && selected != CombatMove.FlyUp ? facing : 0,
                playing ? playbackOrigin : null,
                nextVisual, Mathf.Clamp01((float)playbackTime * RectangleStage.PlaybackRate));
            if ((playing || plan == null) && previewPlan != null) HidePreview();
        }

        private void RenderResult()
        {
            bool finished = world.Finished && !playing;
            if (finished == hud.Result.activeSelf) return;
            hud.Result.SetActive(finished);
            if (!finished)
            {
                if (EventSystem.current?.currentSelectedGameObject == hud.Rematch.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
                return;
            }

            hud.ResultTitle.text = world.Lost ? "You Lose" : "You Win";
            hud.ResultTitle.color = world.Lost ? new Color32(255, 192, 117, 255) : new Color32(116, 228, 246, 255);
            hud.ResultDetails.text = world.Lost
                ? "You fell before completing the run."
                : world.HasFinishPoint ? $"You reached the exit with {world.Player.Health} HP."
                : $"Both golems fell. You finished with {world.Player.Health} HP.";
            hud.Rematch.Select();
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
            if (terrain != null) terrain.Generated -= OnMapGenerated;
            if (runtimeHud)
            {
                analytics.EndRun("arena_closed");
                HidePreview();
            }
            runtimeHud = false;
            playing = false;
            displayedSeed = null;
            world = null;
            hud?.Dispose();
            hud = null;
        }
    }
}
