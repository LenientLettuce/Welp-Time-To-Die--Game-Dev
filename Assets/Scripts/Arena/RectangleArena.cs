using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class RectangleArena : MonoBehaviour
    {
        [SerializeField] private RectangleStage stage;
        private readonly Dictionary<CombatMove, Button> moves = new Dictionary<CombatMove, Button>();
        private RectangleCombat world, playbackOrigin;
        private readonly ArenaAnalytics analytics = new ArenaAnalytics();
        [SerializeField] private UnityEngine.UIElements.VisualTreeAsset hudAsset;
        [SerializeField] private PanelSettings savedPanel;
        [SerializeField] private WelpTimeToDie.Levels.ProceduralTerrainMap terrain;
        [SerializeField] private WelpTimeToDie.Cameras.MapCameraController mapCamera;
        private const float DefaultMovementPower = 0.6f;
        private readonly Dictionary<CombatMove, Vector2> movementAims = new Dictionary<CombatMove, Vector2>();
        private bool paused;
        private FighterClass? playerClass;
        private VisualElement classOverlay;
        private VisualElement root;
        public RectangleCombat World => world;
        public RectanglePlan CurrentPlan => plan;
        public bool IsPlaying => playing;
        public bool IsWatching => previewPlan != null;
        public bool IsPaused => paused;
        public UIDocument Document => document;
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
        private UIDocument document;
        private Label status, help;
        private Label playerHealth, enemyHealth, secondEnemyHealth, resultTitle, resultDetails;
        private VisualElement playerHealthFill, enemyHealthFill, secondEnemyHealthFill, resultOverlay, header, footer;
        private Button rematchButton, resetButton;
        private Button goButton, aimLeft, aimRight;
        private Toggle previewToggle;
        private VisualElement movementPanel;
        private Label movementTitle, movementReadout;
        private MovementAimDial movementDial;
        private VisualElement blockPanel;
        private SliderInt blockDuration;
        private Label blockReadout;
        private Button blockRecommendation;
        private int recommendedBlockFrames;

        private bool Choosing => !playing && world != null && !world.Finished && world.Player.IsReady;
        private bool UsesMovementAim => RectangleCombat.UsesMovementAim(selected);

        private void OnEnable()
        {
            if (stage == null)
            {
                Debug.LogError("Assign the combat stage in Main before starting playback.", this);
                return;
            }
            document = GetComponent<UIDocument>();
            if (document == null) document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = savedPanel;
            document.visualTreeAsset = hudAsset;
            root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            status = root.Q<Label>("arenaStatus"); help = root.Q<Label>("arenaHelp");
            header = root.Q("arenaHeader");
            footer = root.Q("arenaFooter");
            classOverlay = root.Q("classOverlay");
            root.Q<Button>("chooseMelee").clicked += () => ChooseClass(FighterClass.Barbarian);
            root.Q<Button>("chooseWizard").clicked += () => ChooseClass(FighterClass.Wizard);
            playerHealth = root.Q<Label>("playerHealth");
            enemyHealth = root.Q<Label>("enemyHealth");
            secondEnemyHealth = root.Q<Label>("secondEnemyHealth");
            playerHealthFill = root.Q("playerHealthFill");
            enemyHealthFill = root.Q("enemyHealthFill");
            secondEnemyHealthFill = root.Q("secondEnemyHealthFill");
            resultOverlay = root.Q("resultOverlay");
            resultTitle = root.Q<Label>("resultTitle");
            resultDetails = root.Q<Label>("resultDetails");
            rematchButton = root.Q<Button>("rematchButton");
            rematchButton.clicked += Restart;
            foreach (CombatMove move in new[] { CombatMove.Move, CombatMove.Punch, CombatMove.Uppercut,
                CombatMove.Kick, CombatMove.DashKick, CombatMove.Heavy, CombatMove.Sweep, CombatMove.Backstep,
                CombatMove.Block, CombatMove.Wait, CombatMove.Dash, CombatMove.Jump,
                CombatMove.MagicHit, CombatMove.Charm, CombatMove.Special, CombatMove.FlyUp })
            {
                var choice = move;
                var button = root.Q<Button>("move" + move);
                button.clicked += () => Select(choice);
                moves.Add(move, button);
            }
            goButton = root.Q<Button>("goAction"); goButton.clicked += Commit;
            previewToggle = root.Q<Toggle>("showPreview");
            previewToggle.SetValueWithoutNotify(showPreview);
            previewToggle.RegisterValueChangedCallback(OnPreviewChanged);
            resetButton = root.Q<Button>("resetEncounter");
            resetButton.clicked += Restart;
            root.Q<Button>("pauseAction").clicked += () => paused = !paused;
            root.Q<Button>("stepFrame").clicked += StepFrame;
            aimLeft = root.Q<Button>("aimLeft"); aimLeft.clicked += () => Aim(-1);
            aimRight = root.Q<Button>("aimRight"); aimRight.clicked += () => Aim(1);
            movementPanel = root.Q("movementPanel");
            movementTitle = movementPanel.Q<Label>("movementTitle");
            movementReadout = movementPanel.Q<Label>("movementReadout");
            movementDial = new MovementAimDial();
            movementPanel.Insert(1, movementDial);
            movementDial.AimChanged += SetMovementAim;
            blockPanel = root.Q("blockPanel");
            blockDuration = blockPanel.Q<SliderInt>("blockDuration");
            blockDuration.lowValue = 1;
            blockDuration.highValue = RectangleCombat.MaxBlockFrames;
            blockDuration.RegisterValueChangedCallback(OnBlockDurationChanged);
            blockReadout = blockPanel.Q<Label>("blockReadout");
            blockRecommendation = blockPanel.Q<Button>("blockRecommendation");
            blockRecommendation.clicked += UseRecommendedBlock;
            if (terrain != null) terrain.Generated += RestartForNewMap;
            Application.wantsToQuit += FinishRunOnQuit;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += FinishRunOnPlayModeExit;
#endif
            world = null;
            plan = null;
            playerClass = null;
            header.AddToClassList("hidden");
            footer.AddToClassList("hidden");
            classOverlay.RemoveFromClassList("hidden");
            root.Q<Button>("chooseMelee").Focus();
        }

        private void ChooseClass(FighterClass choice)
        {
            if (playerClass.HasValue) return;
            playerClass = choice;
            classOverlay.AddToClassList("hidden");
            header.RemoveFromClassList("hidden");
            footer.RemoveFromClassList("hidden");
            bool wizard = choice == FighterClass.Wizard;
            root.Q<Label>("strikeHeading").text = wizard ? "SPELLS" : "STRIKE";
            if (wizard)
            {
                blockPanel.Q<Label>(className: "block-title").text = "WARD DURATION";
                blockDuration.tooltip = "Set how long the ward absorbs attacks from both sides. Recharge is 3 frames.";
                blockRecommendation.tooltip = "Use the shortest ward that covers the predicted attacks.";
                moves[CombatMove.Block].tooltip = "Absorb attacks from both sides with no chip damage. Set the ward duration.";
                moves[CombatMove.Backstep].tooltip = "Retreat opposite your aim and evade attacks during the retreat.";
                moves[CombatMove.Dash].tooltip = "Evade attacks while dashing in the direction set on the movement dial.";
            }
            foreach (var pair in moves)
            {
                bool available = pair.Key switch
                {
                    CombatMove.MagicHit or CombatMove.Charm or CombatMove.Special or CombatMove.FlyUp => wizard,
                    CombatMove.Punch or CombatMove.Uppercut or CombatMove.Kick or CombatMove.DashKick or
                    CombatMove.Sweep or CombatMove.Heavy or CombatMove.Jump => !wizard,
                    _ => true
                };
                pair.Value.EnableInClassList("hidden", !available);
            }
            Restart("game_start");
        }

        private bool IsOverHud(Vector2 screen)
        {
            if (root?.panel == null) return false;
            var picked = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y)));
            return picked != null && picked != root && picked.name != "arenaRoot";
        }

        public void Aim(float facing)
        {
            if (!Choosing) return;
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
            if (!Choosing || !UsesMovementAim || movementAims[selected] == aim) return;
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
            if (playbackIndex == activePlan.Frames.Count) { playing = false; RefreshPrediction(); }
            else Render();
            stage.AdvanceRig(1f / RectangleStage.PlaybackRate);
        }

        public void Restart() => Restart("reset");

        private void RestartForNewMap() => Restart("map_changed");

        private void Restart(string reason)
        {
            if (!playerClass.HasValue) return;
            analytics.EndRun(reason);
            HidePreview();
            paused = false;
            world = RectangleCombat.CreateGolemPair(playerClass.Value);
            if (terrain != null && terrain.HeightMap != null)
            {
                if (initialMap != terrain.HeightMap)
                { initialMap = terrain.HeightMap; initialTerrain = terrain.Features.State.Copy(); }
                terrain.Features.RestoreCommitted(initialTerrain);
                world.Terrain = new RectangleTerrain(terrain);
                float center = terrain.Layout.WorldBounds.center.x;
                world.Player.X = center - 1.5f;
                world.Player.Y = world.Terrain.Surface(world.Player.X);
                world.Player.TerrainGrounded = true;
                world.PositionGolemPair();
            }
            else stage.SetStartingPositions(world);
            stage.ResetRig();
            selected = playerClass == FighterClass.Wizard ? CombatMove.MagicHit : CombatMove.Punch;
            direction = 1;
            movementAims[CombatMove.Dash] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.DashKick] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Heavy] = Vector2.right * DefaultMovementPower;
            movementAims[CombatMove.Jump] = new Vector2(0.2f, 1f).normalized * DefaultMovementPower;
            blockDuration.SetValueWithoutNotify(world.Player.IsWizardPlayer ? 14 : RectangleCombat.DefaultBlockFrames);
            playing = false;
            activePlan = null;
            playbackTime = 0;
            if (Application.isPlaying) analytics.StartRun(world, reason);
            RefreshPrediction();
            mapCamera?.FollowPlayer(stage.PlayerFollowTarget);
        }

        public void Select(CombatMove move)
        {
            if (playing || world == null || world.Finished || selected == move) return;
            if (moves.TryGetValue(move, out var button) && button.ClassListContains("hidden")) return;
            selected = move;
            RefreshPrediction();
        }

        private void OnPreviewChanged(ChangeEvent<bool> change)
        {
            showPreview = change.newValue;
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

        private void OnBlockDurationChanged(ChangeEvent<int> change) => RefreshPrediction();

        private void UseRecommendedBlock()
        {
            if (recommendedBlockFrames > 0) blockDuration.value = recommendedBlockFrames;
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
            else if (selected == CombatMove.Block)
            {
                plan = RectanglePlan.Create(world, selected, direction, 0, 1, blockDuration.value);
                if (Choosing) recommendedBlockFrames = RectanglePlan.RecommendBlockDuration(world, direction);
            }
            else plan = RectanglePlan.Create(world, selected, direction);
            Render();
        }

        public void Commit()
        {
            if (playing || world == null || plan == null) return;
            activePlan = plan;
            playbackOrigin = world;
            playing = true;
            paused = false;
            playbackIndex = 0;
            playbackTime = 0;
            Render();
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
            analytics.SendStartupEvents();
            if (world == null) return;
            var keyboard = Keyboard.current;
            var focused = root?.focusController?.focusedElement as VisualElement;
            if (keyboard != null && !(focused is TextField) && focused?.GetFirstAncestorOfType<TextField>() == null)
            {
                if (keyboard.rKey.wasPressedThisFrame) { Restart(); return; }
                if (keyboard.enterKey.wasPressedThisFrame && !(focused is TextElement)) Commit();
            }
            if (!playing)
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && world.Player.IsReady && !world.Finished)
                {
                    Vector2 screen = mouse.position.ReadValue();
                    if (stage.ArenaCamera.pixelRect.Contains(screen) && !IsOverHud(screen))
                    {
                        Vector3 point = stage.ArenaCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
                        if (UsesMovementAim)
                        {
                            Vector2 offset = (Vector2)point - new Vector2(world.Player.X, world.Player.Y + 0.9f);
                            if (offset.sqrMagnitude > 0.001f)
                                SetMovementAim(offset.normalized * movementAims[selected].magnitude);
                        }
                        else Aim(point.x < world.Player.X ? -1 : 1);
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
                    playbackTime = 0;
                    playing = false;
                    RefreshPrediction();
                    break;
                }
                else Render();
                if (impact) { playbackTime = -0.065; break; }
            }
            if (playing) Render();
        }

        private void LateUpdate()
        {
            if (mapCamera == null || world == null || root?.panel == null) return;
            Rect panel = root.worldBound;
            if (panel.height <= 0) return;
            float bottom = (panel.yMax - footer.worldBound.yMin + 6f) / panel.height;
            float top = (panel.yMax - header.worldBound.yMax - 6f) / panel.height;
            if (float.IsNaN(bottom) || float.IsNaN(top)) return;
            Vector2 enemyBounds = stage.EnemyVerticalBounds;
            mapCamera.SetCombatFraming(new Vector2(Mathf.Clamp01(bottom), Mathf.Clamp01(top)),
                new Vector2(world.Player.Y, enemyBounds.x),
                new Vector2(world.Player.BodyHeight, enemyBounds.y - enemyBounds.x));
        }

        private static string EnemyIntent(RectangleFighter enemy)
        {
            var enemyMove = RectangleCombat.Spec(enemy, enemy.Move);
            int untilStrike = enemyMove.Startup - enemy.Elapsed;
            return !enemy.IsAlive ? "Defeated" : enemy.Charmed ? "Charmed · skips next turn"
                : enemy.Stun > 0 ? $"Stunned · {enemy.Stun}f"
                : enemy.Move == CombatMove.None ? "Ready"
                : untilStrike > 0 ? $"{enemyMove.Name} · hits in {untilStrike}f"
                : enemyMove.Damage > 0 && enemy.Elapsed >= enemyMove.Startup + enemyMove.Active ? $"Recovering · {enemy.Remaining}f"
                : $"{enemyMove.Name} · {enemy.Remaining}f left";
        }

        private static void ShowHealth(RectangleFighter fighter, Label label, VisualElement fill)
        {
            label.text = $"{fighter.Health} / {fighter.MaxHealth} HP";
            fill.style.width = Length.Percent(100f * fighter.Health / fighter.MaxHealth);
        }

        private WelpTimeToDie.Levels.TerrainFeatureState renderedTerrain;
        private void Render()
        {
            var first = world.Fighters[1];
            var second = world.Fighters[2];
            status.text = $"{first.Name} · {EnemyIntent(first)}\n{second.Name} · {EnemyIntent(second)}";
            status.tooltip = world.LastEvent;
            ShowHealth(world.Player, playerHealth, playerHealthFill);
            ShowHealth(first, enemyHealth, enemyHealthFill);
            ShowHealth(second, secondEnemyHealth, secondEnemyHealthFill);
            RenderResult();
            bool choosing = Choosing;
            foreach (var pair in moves)
            {
                var move = RectangleCombat.Spec(world.Player, pair.Key);
                int recharge = world.Player.Cooldowns[(int)pair.Key];
                int duration = pair.Key == CombatMove.Block ? blockDuration.value : move.Duration;
                string name = pair.Key == CombatMove.Wait ? "Wait" : move.Name;
                pair.Value.text = recharge > 0 ? $"{name}\nRecharge {recharge}f" : $"{name}\n{duration}f";
                pair.Value.SetEnabled(choosing && world.CanStart(0, pair.Key));
                pair.Value.EnableInClassList("selected", selected == pair.Key);
            }
            goButton.text = !world.Player.IsReady && !world.Finished ? "Continue  ›" : "Execute move  ›";
            goButton.SetEnabled(!playing && plan != null);
            string moveName = plan?.MoveName ?? RectangleCombat.Spec(world.Player, selected).Name;
            string aim = direction < 0 ? "left" : "right";
            string choice = UsesMovementAim || (world.Player.IsWizardPlayer &&
                (selected == CombatMove.MagicHit || selected == CombatMove.Block || selected == CombatMove.FlyUp))
                ? moveName : selected == CombatMove.Backstep
                ? $"{moveName} {(direction < 0 ? "right" : "left")} · face {aim}"
                : $"{moveName} · aim {aim}";
            help.text = world.Finished ? "Reset to try again."
                : playing ? "Resolving your move..."
                : plan == null ? $"{moveName} is unavailable. Check its cooldown or ground requirement."
                : $"{(choosing ? choice : moveName)}. {plan.Summary}";
            if (choosing && world.Player.IsWizardPlayer)
            {
                string purpose = selected switch
                {
                    CombatMove.MagicHit => "5 damage · knocks back and stuns nearby Golems on both sides.",
                    CombatMove.Charm => "Interrupt one Golem and stop it from acting through your next move.",
                    CombatMove.Special => "6 damage · aims at a visible Golem on the chosen side.",
                    CombatMove.FlyUp => "Evade attacks while rising. Works in midair.",
                    CombatMove.Block => "Absorb attacks from both sides.",
                    CombatMove.Backstep => "Evade attacks while retreating opposite your aim.",
                    CombatMove.Dash => "Evade attacks while dashing along the arrow.",
                    _ => ""
                };
                if (purpose.Length > 0) help.text += $"\n{purpose}";
            }
            aimLeft.SetEnabled(choosing);
            aimRight.SetEnabled(choosing);
            bool showBlock = selected == CombatMove.Block && !world.Finished;
            blockPanel.EnableInClassList("hidden", !showBlock);
            blockPanel.SetEnabled(choosing);
            if (showBlock)
            {
                int duration = blockDuration.value;
                blockReadout.text = $"{duration}f guard · {RectangleCombat.GuardRecharge(world.Player, duration)}f recharge";
                blockRecommendation.text = recommendedBlockFrames > 0 ? $"Use recommended {recommendedBlockFrames}f"
                    : world.Player.Cooldowns[(int)CombatMove.Block] > 0 ? $"{moveName} is recharging"
                    : "No blockable hit forecast";
                blockRecommendation.SetEnabled(recommendedBlockFrames > 0);
            }
            movementPanel.EnableInClassList("hidden", !UsesMovementAim || world.Finished);
            movementPanel.SetEnabled(choosing && plan != null);
            float facing = direction;
            bool horizontalAim = true;
            if (UsesMovementAim)
            {
                Vector2 aimVector = movementAims[selected];
                Vector2 unit = aimVector.normalized;
                facing = Mathf.Abs(unit.x) > 0.01f ? Mathf.Sign(unit.x) : world.Player.Facing;
                horizontalAim = Mathf.Abs(unit.y) < 0.01f;
                int degrees = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(unit.y, unit.x) * Mathf.Rad2Deg, 360f)) % 360;
                movementTitle.text = RectangleCombat.Spec(world.Player, selected).Name;
                movementReadout.text = $"{degrees}°  ·  {Mathf.RoundToInt(aimVector.magnitude * 100f)}% power";
                movementDial.SetAim(aimVector);
            }
            aimLeft.EnableInClassList("selected", horizontalAim && facing < 0);
            aimRight.EnableInClassList("selected", horizontalAim && facing > 0);
            RectangleCombat nextVisual = playing && playbackIndex < activePlan.Frames.Count
                ? activePlan.Frames[playbackIndex] : null;
            root.Q<Label>("frameCount").text = $"Frame {world.Frame} · {RectangleCombat.FramesPerSecond} Hz combat";
            root.Q<Button>("generateMap").SetEnabled(!playing);
            root.Q<Button>("randomizeMap").SetEnabled(!playing);
            if (terrain != null && world.Terrain != null && renderedTerrain != world.Terrain.State)
            {
                terrain.Features.RestoreCommitted(world.Terrain.State);
                renderedTerrain = world.Terrain.State;
                previewTerrainRevision = -1;
            }
            stage.Draw(world, choosing ? facing : 0, playing ? playbackOrigin : null,
                nextVisual, Mathf.Clamp01((float)playbackTime * RectangleStage.PlaybackRate));
            if ((playing || plan == null) && previewPlan != null) HidePreview();
        }

        private void RenderResult()
        {
            bool finished = world.Finished && !playing;
            if (finished == !resultOverlay.ClassListContains("hidden")) return;

            resultOverlay.EnableInClassList("hidden", !finished);
            header.SetEnabled(!finished);
            footer.SetEnabled(!finished);
            if (!finished)
            {
                rematchButton.Blur();
                return;
            }

            resultOverlay.EnableInClassList("result-loss", world.Lost);
            resultTitle.text = world.Lost ? "You Lose" : "You Win";
            resultDetails.text = world.Lost
                ? world.Won ? "You and both golems fell." : "The golems won this round."
                : $"Both golems fell. You finished with {world.Player.Health} HP.";
            rematchButton.Focus();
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
            analytics.EndRun("arena_closed");
            playing = false;
            if (rematchButton != null) rematchButton.clicked -= Restart;
            if (resetButton != null) resetButton.clicked -= Restart;
            previewToggle?.UnregisterValueChangedCallback(OnPreviewChanged);
            if (movementDial != null) movementDial.AimChanged -= SetMovementAim;
            blockDuration?.UnregisterValueChangedCallback(OnBlockDurationChanged);
            if (blockRecommendation != null) blockRecommendation.clicked -= UseRecommendedBlock;
            moves.Clear();
            if (terrain != null) terrain.Generated -= RestartForNewMap;
            HidePreview();
        }
    }
}
