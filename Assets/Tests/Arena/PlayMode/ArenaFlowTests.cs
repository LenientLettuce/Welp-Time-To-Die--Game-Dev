using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.Tests
{
    public sealed class ArenaFlowTests
    {
        private const string MainScene = "Assets/Scenes/Main.unity";
        private const string FinalBossScene = "Assets/Scenes/FinalBoss.unity";
        private const string LevelSelectScene = "Assets/Scenes/LevelSelect.unity";

        [UnityTest]
        public IEnumerator PauseRestartAndReturnToMenuRestoreInput()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            yield return null;
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var original = arena.World;
            void Press(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Press("Pause  [Esc]");
            Press("Game menus/Menu overlay/Menu card/Controls");
            Assert.That(Time.timeScale, Is.Zero);
            Press("Game menus/Menu overlay/Menu card/Back");
            Press("Game menus/Menu overlay/Menu card/Restart level");
            Assert.That(arena.World, Is.Not.SameAs(original));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return null;
            Press("Pause  [Esc]");
            Press("Game menus/Menu overlay/Menu card/Level Select");
            yield return WaitForScene("LevelSelect");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(GameObject.Find("Game menus/Credits"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator CreditsControlsAndLicenseNavigation()
        {
            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            yield return null;
            void Press(string name) => GameObject.Find(name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Press("Game menus/Credits");
            Press("Game menus/Menu overlay/Menu card/Asset licenses");
            Assert.That(GameObject.Find("License text"), Is.Not.Null);
            Canvas.ForceUpdateCanvases();
            AssertTextFits(GameObject.Find("License text").GetComponent<TMPro.TMP_Text>());
            Assert.That(Resources.Load<TextAsset>("AssetNotices").text, Does.Contain("Pixelify Sans"));
            Press("Game menus/Menu overlay/Menu card/Back to credits");
            Press("Game menus/Menu overlay/Menu card/Back");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator VisorContactReplaysFromTheSameSnapshot()
        {
            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            var physics = new VisorPhysics();
            try
            {
                var actors = new System.Collections.Generic.List<RectangleFighter> {
                    new RectangleFighter { IsPlayer = true, X = 2, Y = 0, Health = 10 }
                };
                int Run()
                {
                    var visor = new RectangleFighter { VisorPosition = Vector2.up,
                        VisorVelocity = new Vector2(8, 3.5f) };
                    for (int i = 1; i < 15; i++)
                        if (physics.Step(visor, actors, 54, 1f / 24)) return i;
                    return -1;
                }
                int impact = Run();
                Assert.That(impact, Is.Positive);
                Assert.That(Run(), Is.EqualTo(impact));
                actors.Clear();
                Assert.That(Run(), Is.EqualTo(-1));
            }
            finally { physics.Release(); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseFreezesPlaybackAndRestoresTime()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            yield return null;
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            arena.Select(CombatMove.Dash);
            arena.Commit();
            if (!arena.IsPlaying) { arena.Select(CombatMove.Move); arena.Commit(); }
            Assert.That(arena.IsPlaying, Is.True);
            GameObject.Find("Pause  [Esc]").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            try
            {
                int frame = arena.World.Frame;
                yield return new WaitForSecondsRealtime(.16f);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(arena.World.Frame, Is.EqualTo(frame));
                GameObject.Find("Game menus/Menu overlay/Menu card/Resume").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
            finally { Time.timeScale = 1f; }
        }

        [UnityTest]
        public IEnumerator PlayerHealthUsesClassStatsInEveryLevel()
        {
            RectangleArena.TwoPlayers = true;
            RectangleArena.SecondClass = FighterClass.Rogue;

            foreach (string scene in new[] { "Assets/Scenes/Tutorial.unity", MainScene, FinalBossScene })
            {
                RectangleArena.FirstClass = FighterClass.Barbarian;
                yield return SceneManager.LoadSceneAsync(scene);
                var arena = Object.FindFirstObjectByType<RectangleArena>();
                Assert.That(arena.World.PartnerIndex, Is.GreaterThan(0), scene);
                AssertStartingHealth(arena.World.Fighters[0], FighterClass.Barbarian, 18);
                AssertStartingHealth(arena.World.Fighters[arena.World.PartnerIndex], FighterClass.Rogue, 13);

                arena.SelectClass(FighterClass.Wizard);
                AssertStartingHealth(arena.World.Fighters[0], FighterClass.Wizard, 11);
            }

            static void AssertStartingHealth(RectangleFighter fighter, FighterClass character, int health)
            {
                Assert.That(fighter.Class, Is.EqualTo(character));
                Assert.That(fighter.MaxHealth, Is.EqualTo(health));
                Assert.That(fighter.Health, Is.EqualTo(health));
            }
        }

        [UnityTest]
        public IEnumerator RegeneratingArenaPlacesEachFighterOnClearGround()
        {
            RectangleArena.TwoPlayers = true;
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var map = Object.FindFirstObjectByType<WelpTimeToDie.Levels.ProceduralTerrainMap>();

            foreach (string seed in new[] { "steep-start", "narrow-shelf", "arena-spawn" })
            {
                map.Generate(seed);
                var world = arena.World;
                Assert.That(world.Frame, Is.Zero);
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    var fighter = world.Fighters[i];
                    Assert.That(world.Terrain.Fits(fighter.X, fighter.Y, fighter), Is.True, $"{seed}: {fighter.Name} intersects terrain.");
                    Assert.That(world.Terrain.Fits(fighter.X, fighter.Y - 0.035f, fighter), Is.False, $"{seed}: {fighter.Name} has no ground.");
                    for (int j = 0; j < i; j++)
                    {
                        var other = world.Fighters[j];
                        bool verticallyAligned = fighter.Y < other.Y + other.BodyHeight && other.Y < fighter.Y + fighter.BodyHeight;
                        if (verticallyAligned)
                            Assert.That(Mathf.Abs(fighter.X - other.X), Is.GreaterThanOrEqualTo(fighter.HalfWidth + other.HalfWidth));
                    }
                }
            }
        }

        [SetUp]
        public void ResetChoices()
        {
            RectangleArena.FirstClass = FighterClass.Barbarian;
            RectangleArena.SecondClass = FighterClass.Wizard;
            RectangleArena.TwoPlayers = false;
        }

        internal static void AssertTextFits(TMPro.TMP_Text label)
        {
            label.ForceMeshUpdate();
            Assert.IsFalse(label.isTextTruncated || label.isTextOverflowing,
                $"{label.transform.parent.name}/{label.name} does not fit: {label.text}");
        }

        [UnityTest]
        public IEnumerator LevelOneRequiresEveryEnemyAndALivingPlayerAtTheExit()
        {
            bool previous = RectangleArena.TwoPlayers;
            try
            {
                foreach (bool duo in new[] { false, true })
                {
                    RectangleArena.TwoPlayers = duo;
                    yield return SceneManager.LoadSceneAsync(MainScene);
                    yield return null;
                    var world = Object.FindFirstObjectByType<RectangleArena>().World.Copy();
                    Assert.IsTrue(world.GoblinsPending);
                    var runner = world.Fighters[duo ? world.PartnerIndex : 0];
                    foreach (var fighter in world.Fighters)
                        if (fighter.IsGolem) fighter.Health = 0;
                    runner.X = world.FinishX;
                    runner.Y = world.FinishGroundY;
                    Assert.IsTrue(world.ExitLocked);
                    Assert.IsFalse(world.Won);
                    world.Step();
                    var guards = world.Fighters.FindAll(f => f.Goblin != GoblinRole.None);
                    Assert.AreEqual(3, guards.Count);
                    foreach (var guard in guards)
                    {
                        Assert.IsTrue(world.ExitLocked);
                        Assert.IsFalse(world.Won);
                        guard.Health = 0;
                    }
                    Assert.IsFalse(world.ExitLocked);
                    runner.X = world.FinishX - 3;
                    Assert.IsFalse(world.Won);
                    runner.X = world.FinishX;
                    runner.Y = world.FinishGroundY;
                    Assert.IsTrue(world.Won);
                    world.Fighters[1].Health = 1;
                    Assert.IsFalse(world.Won);
                }
            }
            finally { RectangleArena.TwoPlayers = previous; }
        }

        [UnityTest]
        public IEnumerator CombatLabelsAndResultFit()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            yield return null;
            var hud = GameObject.Find("Combat HUD");
            Canvas.ForceUpdateCanvases();
            foreach (var label in hud.GetComponentsInChildren<TMPro.TMP_Text>())
                if (!string.IsNullOrEmpty(label.text)) AssertTextFits(label);

            var details = hud.transform.Find("Encounter result/Result card/Outcome details").GetComponent<TMPro.TMP_Text>();
            details.transform.parent.parent.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            foreach (string message in new[] {
                "You defeated the Boss Mage and cleared the run.",
                "You defeated the golem.",
                "Both golems fell. You finished with 17.25 HP.",
                "You fell before completing the run."
            })
            {
                details.text = message;
                AssertTextFits(details);
            }
            details.transform.parent.parent.gameObject.SetActive(false);
        }

        private static IEnumerator FinishGuide(int expected)
        {
            for (int i = 0; i < expected; i++)
            {
                var next = GameObject.Find("Controls guide/Tip/Next");
                Assert.That(next, Is.Not.Null, $"Missing tutorial step {i + 1}");
                Canvas.ForceUpdateCanvases();
                AssertTextFits(next.transform.parent.Find("Instructions").GetComponent<TMPro.TMP_Text>());
                next.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
            }
            Assert.That(GameObject.Find("Controls guide"), Is.Null);
        }

        [UnityTest]
        public IEnumerator WizardFirstOnlyShowsNewBarbarianTipsOnHandoff()
        {
            RectangleArena.TwoPlayers = true;
            RectangleArena.FirstClass = FighterClass.Wizard;
            RectangleArena.SecondClass = FighterClass.Barbarian;
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Tutorial.unity");
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            yield return FinishGuide(14);
            arena.Select(CombatMove.Wait);
            arena.Commit();
            while (arena.IsPlaying) yield return null;
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Barbarian));
            yield return FinishGuide(3);
        }

        [UnityTest]
        public IEnumerator RogueCanHideThroughTheArenaHud()
        {
            RectangleArena.FirstClass = FighterClass.Rogue;
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Rogue));
            Assert.That(arena.World.PartnerIndex, Is.EqualTo(-1));
            Assert.That(GameObject.Find("MiniShield"), Is.Not.Null);
            Assert.That(GameObject.Find("Block"), Is.Null);
            Assert.That(GameObject.Find("DashKick"), Is.Null);
            Assert.That(GameObject.Find("Heavy"), Is.Null);
            Assert.That(GameObject.Find("Backstep"), Is.Null);
            arena.Select(CombatMove.MiniShield);
            var lifetime = GameObject.Find("Shield lifetime slider")?.GetComponent<UnityEngine.UI.Slider>();
            Assert.That(lifetime, Is.Not.Null);
            Assert.That(lifetime.maxValue, Is.EqualTo(12));
            Assert.That(GameObject.Find("Direction and power"), Is.Not.Null);
            var hide = GameObject.Find("Hide").GetComponent<UnityEngine.UI.Button>();
            foreach (var enemy in arena.World.Fighters)
            {
                if (enemy.IsPlayer) continue;
                enemy.Facing = enemy.X < arena.World.Player.X ? -1 : 1;
                enemy.Move = CombatMove.None;
                enemy.Stun = 8;
            }
            arena.Aim(-1);
            Assert.That(hide.interactable, Is.True);
            hide.onClick.Invoke();
            arena.Commit();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (arena.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(arena.IsPlaying, Is.False);
            Assert.That(arena.World.Fighters[0].IsHidden, Is.True);
        }

        [UnityTest]
        public IEnumerator WaitStaysBelowOtherMovesAndUsesTheSelectedDurationForEveryClass()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var wait = GameObject.Find("Wait").GetComponent<Button>();
            var footer = wait.transform.parent.parent;

            foreach (var character in new[] { FighterClass.Barbarian, FighterClass.Rogue, FighterClass.Wizard })
            {
                arena.SelectClass(character);
                foreach (var fighter in arena.World.Fighters)
                    if (!fighter.IsPlayer) fighter.Stun = 100;

                wait.onClick.Invoke();
                var slider = GameObject.Find("Wait duration slider").GetComponent<Slider>();
                Assert.That(slider.wholeNumbers, Is.True);
                Assert.That(slider.minValue, Is.EqualTo(1));
                Assert.That(slider.maxValue, Is.EqualTo(12));
                Assert.That(arena.CurrentPlan.Frames.Count, Is.EqualTo(1), character.ToString());

                foreach (string row in new[] { "Attacks", "Movement and defense" })
                    Assert.That(wait.transform.parent.localPosition.y, Is.LessThan(footer.Find(row).localPosition.y));

                slider.value = 12;
                Assert.That(wait.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("Wait  12f"));
                Assert.That(arena.CurrentPlan.Frames.Count, Is.EqualTo(12), character.ToString());
                arena.Commit();
                for (int frame = 0; frame < 12; frame++) arena.StepFrame();
                Assert.That(arena.World.Frame, Is.EqualTo(12));
                Assert.That(arena.World.Player.IsReady, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator EachCoopPlayerKeepsTheirOwnWaitDuration()
        {
            RectangleArena.TwoPlayers = true;
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            foreach (var fighter in arena.World.Fighters)
                if (!fighter.IsPlayer) fighter.Stun = 100;

            arena.Select(CombatMove.Wait);
            var slider = GameObject.Find("Wait duration slider").GetComponent<Slider>();
            slider.value = 12;
            arena.Commit();
            Assert.That(arena.World.ActiveIndex, Is.EqualTo(arena.World.PartnerIndex));

            arena.Select(CombatMove.Wait);
            Assert.That(slider.value, Is.EqualTo(1));
            slider.value = 3;
            var frames = arena.CurrentPlan.Frames;
            Assert.That(frames.Count, Is.EqualTo(12));
            Assert.That(frames[1].Player.Remaining, Is.EqualTo(1));
            Assert.That(frames[2].Player.IsReady, Is.True);
            Assert.That(frames[2].Fighters[0].Remaining, Is.EqualTo(9));
        }

        [UnityTest]
        public IEnumerator BothPlayersStartOnTheSameFrameAndKeepSeparateCooldowns()
        {
            RectangleArena.TwoPlayers = true;
            RectangleArena.FirstClass = RectangleArena.SecondClass = FighterClass.Wizard;
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var rigs = Object.FindObjectsByType<PlayerPhysicsAnimator>(FindObjectsSortMode.None);
            Assert.That(rigs.Length, Is.EqualTo(2));
            foreach (var rig in rigs)
                Assert.That(rig.GetComponentInChildren<SpriteRenderer>().forceRenderingOff, Is.False);

            foreach (var enemy in arena.World.Fighters)
                if (!enemy.IsPlayer) enemy.Stun = 40;

            arena.Select(CombatMove.Charm);
            yield return null;
            var reticle = GameObject.Find("Target")?.GetComponent<RectTransform>();
            Assert.That(reticle, Is.Not.Null);
            Assert.That(reticle.rect.width, Is.EqualTo(reticle.rect.height).Within(0.01f));
            Assert.That(reticle.rect.width, Is.LessThanOrEqualTo(54));
            arena.Select(CombatMove.FlyUp);
            arena.Aim(-1);
            arena.Commit();
            var live = arena.World;
            Assert.That(arena.IsPlaying, Is.False);
            Assert.That(live.Frame, Is.Zero);
            Assert.That(live.ActiveIndex, Is.EqualTo(live.PartnerIndex));
            Assert.That(live.Fighters[0].Cooldowns[(int)CombatMove.FlyUp], Is.Zero);

            arena.Select(CombatMove.Move);
            arena.Aim(1);
            var firstFrame = arena.CurrentPlan.Frames[0];
            Assert.That(firstFrame.Fighters[0].Move, Is.EqualTo(CombatMove.FlyUp));
            Assert.That(firstFrame.Fighters[0].AimX, Is.LessThan(0));
            Assert.That(firstFrame.Player.Move, Is.EqualTo(CombatMove.Move));
            Assert.That(firstFrame.Player.Elapsed, Is.EqualTo(1));
            Assert.That(firstFrame.Fighters[0].Elapsed, Is.EqualTo(1));

            arena.Commit();
            Assert.That(arena.IsPlaying, Is.True);
            while (arena.IsPlaying) yield return null;
            var world = arena.World;
            Assert.That(world.ActiveIndex, Is.Zero);
            Assert.That(world.Fighters[0].Cooldowns[(int)CombatMove.FlyUp], Is.Positive);
            Assert.That(world.Fighters[world.PartnerIndex].Cooldowns[(int)CombatMove.FlyUp], Is.Zero);
        }

        [UnityTest]
        public IEnumerator MatchingClassesSkipSecondGuide()
        {
            RectangleArena.TwoPlayers = true;
            RectangleArena.SecondClass = FighterClass.Barbarian;
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Tutorial.unity");
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            yield return FinishGuide(14);
            arena.Select(CombatMove.Wait);
            arena.Commit();
            while (arena.IsPlaying) yield return null;
            Assert.That(arena.World.Player.Name, Is.EqualTo("P2"));
            Assert.That(GameObject.Find("Controls guide"), Is.Null);
        }

        [UnityTest]
        public IEnumerator TeammateInAttackPathTakesDamage()
        {
            RectangleArena.TwoPlayers = true;
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var world = Object.FindFirstObjectByType<RectangleArena>().World;
            foreach (var move in new[] { CombatMove.Punch, CombatMove.Special })
            {
                var copy = world.Copy();
                copy.Player.Class = move == CombatMove.Punch ? FighterClass.Barbarian : FighterClass.Wizard;
                var plan = RectanglePlan.Create(copy, move, 1);
                Assert.That(plan.PartnerDamage, Is.GreaterThan(0));
                Assert.That(plan.Frames[plan.Frames.Count - 1].Fighters[copy.PartnerIndex].Health,
                    Is.EqualTo(copy.Fighters[copy.PartnerIndex].Health - plan.PartnerDamage));
                Assert.That(copy.CanTargetSpell(0, copy.PartnerIndex), Is.False);
            }
            Assert.That(RectanglePlan.Create(world, CombatMove.Punch, -1).PartnerDamage, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RogueAndWizardForecastsDrawInFrontOfEnemyForecasts()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var stage = Object.FindFirstObjectByType<RectangleStage>();

            foreach (var character in new[] { FighterClass.Rogue, FighterClass.Wizard, FighterClass.Barbarian })
            {
                arena.SelectClass(character);
                arena.Select(CombatMove.Move);
                stage.PreparePreview(arena.CurrentPlan);
                stage.DrawPreview(arena.CurrentPlan, 0.4f);

                var player = GameObject.Find("Player preview").GetComponent<UnityEngine.Rendering.SortingGroup>();
                var enemy = GameObject.Find("Enemy 1 preview").GetComponent<UnityEngine.Rendering.SortingGroup>();
                if (character == FighterClass.Barbarian)
                    Assert.That(player.sortingOrder, Is.EqualTo(enemy.sortingOrder));
                else
                    Assert.That(player.sortingOrder, Is.GreaterThan(enemy.sortingOrder), character.ToString());
            }
        }

        [UnityTest]
        public IEnumerator StationaryForecastKeepsTheLiveFighterOpaqueInTheirClassColor()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var stage = Object.FindFirstObjectByType<RectangleStage>();
            var rig = Object.FindFirstObjectByType<PlayerPhysicsAnimator>();
            var liveSprite = rig.GetComponentInChildren<SpriteRenderer>();

            var classColors = new[]
            {
                (FighterClass.Barbarian, new Color32(255, 204, 56, 255)),
                (FighterClass.Rogue, new Color32(255, 125, 128, 255)),
                (FighterClass.Wizard, new Color32(218, 165, 255, 255))
            };
            foreach (var (character, classColor) in classColors)
            {
                arena.SelectClass(character);
                foreach (var fighter in arena.World.Fighters)
                    if (!fighter.IsPlayer) fighter.Stun = 100;

                arena.Select(CombatMove.Wait);
                stage.PreparePreview(arena.CurrentPlan);
                stage.DrawPreview(arena.CurrentPlan, 0.4f);

                var ghostSprite = GameObject.Find("Player preview").GetComponentInChildren<SpriteRenderer>();
                Assert.That((Color32)liveSprite.color, Is.EqualTo(classColor), character.ToString());
                Assert.That(ghostSprite.color.a, Is.LessThan(0.30f), character.ToString());
            }
        }

        [UnityTest]
        public IEnumerator SwitchingDuringPreviewAndPlaybackClearsSceneReferences()
        {
            // SDK initialization is asynchronous, so these diagnostics may arrive in any frame.
            void ExpectAnalytics(string message, string trace, LogType type)
            {
                if (type == LogType.Log && (message == "Consent has been provided. The SDK is now collecting data!" ||
                    message.StartsWith("Recording event arena_run_started at ") ||
                    message.StartsWith("Recording event arena_run_ended at ") ||
                    message.StartsWith("Recording event arena_move_used at ")))
                    LogAssert.Expect(type, message);
            }

            Application.logMessageReceived += ExpectAnalytics;
            try { yield return SwitchScenesDuringPlayback(); }
            finally { Application.logMessageReceived -= ExpectAnalytics; }
            LogAssert.NoUnexpectedReceived();
        }

        private static IEnumerator SwitchScenesDuringPlayback()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            arena.Select(CombatMove.Dash);
            yield return null;
            Assert.That(arena.IsWatching, Is.True);
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            arena.Select(CombatMove.Move);
            arena.StepFrame();
            Assert.That(arena.IsPlaying, Is.True);
            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            Assert.That(arena.World, Is.Null);
            Assert.That(arena.IsWatching || arena.IsPlaying, Is.False);
            yield return SceneManager.LoadSceneAsync(MainScene);
            arena.Select(CombatMove.Dash);
            yield return null;
            Assert.That(arena.IsWatching, Is.True);
        }

        [UnityTest]
        public IEnumerator TutorialLocksMovesAndSkipsDeadPlayers()
        {
            RectangleArena.TwoPlayers = true;
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Tutorial.unity");
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(3));
            Assert.That(arena.World.Fighters[1].IsGolem, Is.True);
            Assert.That(arena.World.Player.Name, Is.EqualTo("P1"));
            Canvas.ForceUpdateCanvases();
            var reset = GameObject.Find("Reset").GetComponent<RectTransform>();
            var menu = GameObject.Find("LevelSelectButton").GetComponent<RectTransform>();
            Assert.That(menu.position.y, Is.EqualTo(reset.position.y).Within(1f));
            Assert.That(menu.position.x, Is.GreaterThan(reset.position.x));
            float Width(string name) => GameObject.Find(name + "/Health track").GetComponent<RectTransform>().rect.width;
            Assert.That(Width("Player 1"), Is.EqualTo(Width("Player 2")).Within(0.01f));
            int wheelSteps = 0;
            for (int i = 0; i < 24 && GameObject.Find("Controls guide") != null; i++)
            {
                if (GameObject.Find("Direction and power") != null) wheelSteps++;
                GameObject.Find("Controls guide/Tip/Next").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
            }
            Assert.That(wheelSteps, Is.GreaterThanOrEqualTo(3));
            yield return null;
            Assert.That(GameObject.Find("Controls guide"), Is.Null);
            arena.Select(CombatMove.Wait);
            arena.Commit();
            while (arena.IsPlaying) yield return null;
            Assert.That(arena.World.Player.Name, Is.EqualTo("P2"));
            yield return FinishGuide(3);
            arena.World.Fighters[0].Health = 0;
            Assert.That(arena.World.Lost, Is.False);
            arena.Select(CombatMove.Move);
            arena.Commit();
            while (arena.IsPlaying) yield return null;
            Assert.That(arena.World.Player.Name, Is.EqualTo("P2"));
            Assert.That(GameObject.Find("Controls guide"), Is.Null);
            arena.World.Player.Health = 0;
            Assert.That(arena.World.Lost, Is.True);
        }

        [UnityTest]
        public IEnumerator AimingPreviewsAndStepsTheSamePlan()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            Assert.That(arena, Is.Not.Null);

            arena.Select(CombatMove.Dash);
            arena.Aim(-1);
            var live = arena.World;
            Assert.That(arena.CurrentPlan, Is.Not.Null);
            var firstFrame = arena.CurrentPlan.Frames[0];
            Assert.That(firstFrame.Player.AimX, Is.LessThan(0));

            yield return null;
            Assert.That(arena.IsWatching, Is.True);
            Assert.That(arena.World, Is.SameAs(live));
            Assert.That(live.Frame, Is.Zero);

            arena.StepFrame();
            Assert.That(arena.IsPaused, Is.True);
            Assert.That(arena.World, Is.Not.SameAs(firstFrame));
            Assert.That(arena.World.Frame, Is.EqualTo(firstFrame.Frame));
            Assert.That(arena.World.Player.X, Is.EqualTo(firstFrame.Player.X));
            Assert.That(arena.World.Player.Y, Is.EqualTo(firstFrame.Player.Y));
            Assert.That(arena.IsWatching, Is.False);
        }

        [UnityTest]
        public IEnumerator SharedPlayerMovesInFinalBossAndKeepsOnlyCharacterSelection()
        {
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var rig = arena.GetComponentInChildren<PlayerPhysicsAnimator>();
            var hud = GameObject.Find("Combat HUD");
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(3));
            Assert.That(rig, Is.Not.Null);
            Assert.That(hud, Is.Not.Null);
            arena.SelectClass(FighterClass.Wizard);
            arena.World.Player.Health = 1;
            arena.World.Player.Cooldowns[(int)CombatMove.Dash] = 10;
            arena.World.Player.X = 10;

            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            Assert.That(Object.FindFirstObjectByType<RectangleArena>(), Is.SameAs(arena));
            Assert.That(arena.GetComponentInChildren<PlayerPhysicsAnimator>(), Is.SameAs(rig));
            Assert.That(GameObject.Find("Combat HUD"), Is.SameAs(hud));
            Assert.That(arena.World.Fighters.FindAll(f => f.IsTurret).Count, Is.EqualTo(3));
            Assert.That(arena.World.Fighters.FindAll(f => f.Goblin != GoblinRole.None).Count, Is.EqualTo(3));
            Assert.That(arena.World.Fighters.FindAll(f => f.IsBossMage).Count, Is.EqualTo(1));
            Assert.That(arena.World.Finished, Is.False);
            var player = arena.World.Player;
            Assert.That(player.Class, Is.EqualTo(FighterClass.Wizard));
            Assert.That(player.Health, Is.EqualTo(player.MaxHealth));
            Assert.That(player.Cooldowns[(int)CombatMove.Dash], Is.Zero);
            Assert.That(player.X, Is.EqualTo(-45.5f));
            Assert.That(player.Y, Is.EqualTo(0f).Within(0.01f));

            arena.Select(CombatMove.Move);
            arena.Aim(1);
            arena.Commit();
            Assert.That(arena.IsPlaying, Is.True);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (arena.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(arena.IsPlaying, Is.False);
            Assert.That(arena.World.Fighters[0].X, Is.GreaterThan(player.X));
            Assert.That(arena.World.ActiveIndex, Is.Zero);
            Assert.That(rig.transform.position.x, Is.EqualTo(arena.World.Player.X).Within(0.05f));

            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            Assert.That(arena.gameObject.activeInHierarchy, Is.False);
            Assert.That(hud.activeInHierarchy, Is.False);
            yield return SceneManager.LoadSceneAsync(MainScene);
            Assert.That(Object.FindFirstObjectByType<RectangleArena>(), Is.SameAs(arena));
            Assert.That(GameObject.Find("Combat HUD"), Is.SameAs(hud));
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Wizard));
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator PlayerSelectChangesPartySizeAndReturnsToTheCurrentLevel()
        {
            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            yield return null;
            Click("PlayerSelectTab");
            Click("TutorialButton"); // Solo
            Click("FinalBossButton"); // Rogue
            Click("Level1Button");
            yield return WaitForScene("Main");
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            Assert.That(arena.World.PartnerIndex, Is.EqualTo(-1));
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Rogue));

            var levelSelect = GameObject.Find("LevelSelectButton").transform.position;
            var playerSelect = GameObject.Find("PlayerSelectButton").transform.position;
            Assert.That(playerSelect.x, Is.LessThan(levelSelect.x));
            Assert.That(playerSelect.y, Is.EqualTo(levelSelect.y).Within(1f));
            Click("PlayerSelectButton");
            yield return WaitForScene("LevelSelect");
            Click("Level1Button"); // Two Players
            Click("TutorialButton"); // Barbarian
            Click("Level1Button"); // Wizard
            yield return WaitForScene("Main");
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Barbarian));
            Assert.That(arena.World.PartnerIndex, Is.GreaterThan(0));
            Assert.That(arena.World.Fighters[arena.World.PartnerIndex].Class, Is.EqualTo(FighterClass.Wizard));
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<UnityEngine.UI.Button>();
            Assert.That(button, Is.Not.Null, $"Missing button {name}");
            button.onClick.Invoke();
        }

        private static IEnumerator WaitForScene(string name)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            yield return null;
        }

        [UnityTest]
        public IEnumerator BothFinalBossCaveRoutesOpenAfterTheDungeonIsCleared()
        {
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var mage = Object.FindFirstObjectByType<BossMagePhysicsAnimator>();
            Assert.That(mage, Is.Not.Null);
            Assert.That(mage.transform.position.x, Is.EqualTo(39f));
            Transform spine = System.Array.Find(mage.GetComponentsInChildren<Transform>(), bone => bone.name == "lower spine");
            Assert.That(spine, Is.Not.Null);
            Quaternion pose = spine.localRotation;
            yield return new WaitForSeconds(0.15f);
            Assert.That(Quaternion.Angle(pose, spine.localRotation), Is.GreaterThan(0.01f));

            var cleared = arena.World.Copy();
            DefeatDungeonGuards(cleared);
            var upper = CrossGap(cleared.Copy(), -40f, -36f);
            Assert.That(upper.Player.Y, Is.GreaterThan(-1f));
            upper = CrossGap(upper, -29f, -26f);
            upper = CrossGap(upper, -3f, 0f);
            upper = WalkTo(upper, 8f);
            Assert.That(upper.Player.Y, Is.GreaterThan(0.1f), "The upper route should lead to the shared landing.");
            upper = WalkTo(upper, 16f);
            Assert.That(upper.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.None));
            Assert.That(WalkTo(upper, 24f).Fighters.Find(f => f.IsBossMage).Move, Is.Not.EqualTo(CombatMove.None));

            var lower = WalkTo(cleared.Copy(), -32f);
            Assert.That(lower.Player.Y, Is.LessThan(-5f), "The fork should lead into the lower cave.");
            var walking = lower.Copy();
            for (int step = 0; step < 12 && !walking.Lost; step++) walking = Resolve(walking, CombatMove.Move);
            Assert.That(walking.Lost, Is.True, "Walking into a spike pit should trigger the hazard.");

            lower = CrossGap(lower, -28f, -25f);
            lower = CrossGap(lower, -14f, -10f, 0.43f);
            lower = CrossGap(lower, 0f, 3f);
            lower = WalkTo(lower, 12f);
            var junction = lower.Copy();
            var remainingGuard = junction.Fighters.Find(f => f.IsTurret);
            remainingGuard.Health = remainingGuard.MaxHealth;
            junction.Player.X = 12.5f;
            junction.Player.Y = 0.002f;
            junction.Player.VelocityX = junction.Player.VelocityY = 0;
            junction = Resolve(junction, CombatMove.Jump, -0.36f, 1f, 0.6f);
            Assert.That(junction.Player.X, Is.LessThan(9f), "The lower route must reconnect to the upper ledge before the locked gate.");
            Assert.That(junction.Player.Y, Is.GreaterThan(5f));

            lower.Player.Health = 1;
            lower = WalkTo(lower, 16f);
            Assert.That(lower.Player.Y, Is.EqualTo(0f).Within(0.03f));
            lower = WalkTo(lower, 24f);
            Assert.That(lower.Fighters.Find(f => f.IsBossMage).Move, Is.Not.EqualTo(CombatMove.None));
            Assert.That(lower.Player.Health, Is.EqualTo(Mathf.Ceil(lower.Player.MaxHealth * 0.75f)));

            var terrain = arena.World.Terrain;
            Assert.That(terrain.Fits(-30f, 8.01f), Is.True, "The upper offshoot should be open.");
            Assert.That(terrain.Fits(-34f, 8.01f), Is.False, "The upper offshoot should end in rock.");
            Assert.That(terrain.Fits(-6f, -14.99f), Is.True, "The lower offshoot should be open.");
            Assert.That(terrain.Fits(-2f, -14.99f), Is.False, "The lower offshoot should end in rock.");
        }

        private static void DefeatDungeonGuards(RectangleCombat world)
        {
            foreach (var f in world.Fighters)
                if (f.IsTurret || f.Goblin != GoblinRole.None) f.Health = 0;
        }

        [UnityTest]
        public IEnumerator FinalBossGateRepelsBothLanesAndBlinkUntilLastGuardFalls()
        {
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var live = Object.FindFirstObjectByType<RectangleArena>().World;
            var backdrop = GameObject.Find("Arena Backdrop").GetComponent<UnityEngine.Tilemaps.Tilemap>();
            var jamb = backdrop.GetTile(new Vector3Int(14, 2, 0));
            Assert.That(jamb, Is.Not.Null);
            Assert.That(backdrop.GetTile(new Vector3Int(13, 2, 0)), Is.SameAs(jamb));
            Assert.That(backdrop.GetTile(new Vector3Int(12, 2, 0)), Is.Not.SameAs(jamb));
            foreach (var guard in live.Fighters.FindAll(f => f.IsTurret || f.Goblin != GoblinRole.None))
                Assert.That(guard.X + guard.HalfWidth, Is.LessThan(14), guard.Name);
            foreach (float y in new[] { 0.002f, 7.002f })
            {
                var world = live.Copy();
                DefeatDungeonGuards(world);
                var last = world.Fighters.Find(f => f.IsTurret);
                last.Health = 1;
                world.Player.X = 13;
                world.Player.Y = y;
                world = Resolve(world, CombatMove.Move);
                Assert.That(world.Player.X + world.Player.HalfWidth, Is.LessThan(14));
                Assert.That(world.Player.VelocityX, Is.LessThan(0));
                Assert.That(world.LastEvent, Is.EqualTo("This area currently cannot be accessed"));
                world.Player.Class = FighterClass.Wizard;
                world = Resolve(world, CombatMove.Backstep, 1, 0);
                Assert.That(world.Player.X + world.Player.HalfWidth, Is.LessThan(14));
                Assert.That(world.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.None));
            }

            var knockback = live.Copy();
            var goblin = knockback.Fighters.Find(f => f.Goblin == GoblinRole.Shield);
            goblin.X = 13.2f;
            goblin.Y = 0.002f;
            goblin.VelocityX = 18;
            knockback.Step();
            Assert.That(goblin.X + goblin.HalfWidth, Is.LessThanOrEqualTo(14),
                "Knockback must leave the goblin on the cave side of the gate.");
        }

        [UnityTest]
        public IEnumerator FinalBossTurretsRequireSightAndVisorBlastWaitsForGroundContact()
        {
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var world = arena.World.Copy();
            var turret = world.Fighters.Find(f => f.IsTurret);
            var turrets = world.Fighters.FindAll(f => f.IsTurret);
            Assert.That(turrets, Has.Count.EqualTo(3));
            foreach (var enemy in turrets)
            {
                Assert.That(world.Terrain.Fits(enemy.X, enemy.Y, enemy), Is.True);
                Assert.That(enemy.Health, Is.EqualTo(7));
                Assert.That(enemy.MaxHealth, Is.EqualTo(7));
            }
            world.PlanEnemies();
            Assert.That(turret.Move, Is.EqualTo(CombatMove.None));
            world.Player.X = turret.X;
            world.Player.Y = 8.002f;
            world.PlanEnemies();
            Assert.That(turret.Move, Is.EqualTo(CombatMove.None), "Rock blocks sight.");
            world.Player.X = turret.X - 2;
            world.Player.Y = 0.002f;
            world.PlanEnemies();
            Assert.That(turret.Move, Is.EqualTo(CombatMove.Pulse));
            var blocked = world.Copy();
            blocked.Player.Y = 8.002f;
            for (int i = 0; i < 10; i++)
            {
                blocked.Step();
                Assert.AreEqual(CombatMove.None, blocked.Fighters[1].MoveCue);
            }
            Assert.That(blocked.Projectiles, Is.Empty, "Recheck sight at release.");
            var firing = world.Copy();
            for (int i = 0; i < 8; i++)
            {
                firing.Step();
                Assert.AreEqual(CombatMove.None, firing.Fighters[1].MoveCue);
            }
            firing.Step();
            Assert.AreEqual(CombatMove.Pulse, firing.Fighters[1].MoveCue);
            Assert.That(firing.Projectiles.Count, Is.EqualTo(1));
            Assert.That(firing.Fighters[1].Y, Is.LessThan(turret.Y));
            var bodyHit = world.Copy();
            bodyHit.Fighters[1].Y = 0.85f;
            var lethalBodyHit = bodyHit.Copy();
            var wreck = lethalBodyHit.Fighters[1];
            wreck.Health = 2;
            foreach (var other in lethalBodyHit.Fighters)
                if (other != wreck && !other.IsPlayer && !other.IsBossMage) other.Health = 0;
            var bodyTarget = bodyHit.Fighters[1];
            bodyHit.Player.Class = FighterClass.Rogue;
            var stab = RectangleCombat.Spec(bodyHit.Player, CombatMove.Punch);
            for (int hit = 1; hit <= 2; hit++)
            {
                bodyHit.Player.Move = CombatMove.None;
                bodyHit.Player.Cooldowns[(int)CombatMove.Punch] = 0;
                bodyHit.Player.X = turret.X - 2;
                bodyHit.Player.VelocityX = 0;
                Assert.That(bodyHit.Start(0, CombatMove.Punch, 1, 0), Is.True);
                for (int i = 0; i < stab.Startup; i++) bodyHit.Step();
                Assert.That(bodyTarget.Health, Is.EqualTo(bodyTarget.MaxHealth - hit * stab.Damage));
                Assert.That(bodyTarget.IsAlive, Is.True, "A body hit should spare the visor.");
            }

            var stage = arena.GetComponent<RectangleStage>();
            Assert.That(lethalBodyHit.Start(0, CombatMove.Punch, 1, 0), Is.True);
            lethalBodyHit.Step();
            Assert.That(wreck.IsAlive, Is.False);
            float wreckHeight = wreck.Y;
            for (int i = 0; i < 10; i++) lethalBodyHit.Step();
            Assert.That(wreck.Y, Is.LessThan(wreckHeight));
            Assert.That(wreck.IsGrounded, Is.True);
            Assert.That(lethalBodyHit.Player.Health, Is.EqualTo(lethalBodyHit.Player.MaxHealth));
            stage.Draw(lethalBodyHit);
            var wreckRig = System.Array.Find(stage.GetComponentsInChildren<GundamPhysicsAnimator>(), rig => rig.name == wreck.Name);
            Assert.That(wreckRig, Is.Not.Null, "A body kill should leave a visible wreck.");
            Assert.That(wreckRig.HeadBroken || wreckRig.CanFire, Is.False);

            turret.Y = 0.5f;
            world.Player.Y = 0.5f;
            world.Player.TerrainGrounded = false;
            Assert.That(turret.Health, Is.EqualTo(turret.MaxHealth));
            Assert.That(world.Start(0, CombatMove.Punch, 1, 0), Is.True);
            world.Step();
            Assert.That(turret.IsAlive, Is.False);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            stage.Draw(world);
            Assert.That(Object.FindFirstObjectByType<GundamPhysicsAnimator>().HeadBroken, Is.True);
            for (int i = 0; i < 10; i++) world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 4));
        }

        [UnityTest]
        public IEnumerator FinalBossUsesMeleeUpCloseAndSpellsAtRange()
        {
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var world = Object.FindFirstObjectByType<RectangleArena>().World.Copy();
            DefeatDungeonGuards(world);
            world.Player.X = 36.5f;
            world.Step();
            var mage = world.Fighters.Find(f => f.IsBossMage);
            var wizard = world.Copy();
            wizard.Player.Class = FighterClass.Wizard;
            int bossIndex = world.Fighters.IndexOf(mage);
            var target = new System.Collections.Generic.Dictionary<int, int> { [bossIndex] = 1 };
            Assert.That(wizard.CanTargetSpell(0, bossIndex, CombatMove.Charm), Is.False);
            Assert.That(wizard.Start(0, CombatMove.Charm, 1, 0, spellTargets: target), Is.False);
            Assert.That(wizard.Start(0, CombatMove.MagicHit, 1, 0, spellTargets: target), Is.True);
            var punch = world.Copy();
            punch.PlanEnemies();
            Assert.That(punch.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.Punch));
            mage.Cooldowns[(int)CombatMove.Punch] = 32;
            var grab = world.Copy();
            for (int i = 0; i < 8; i++) grab.Step();
            Assert.That(grab.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.Grab));
            Assert.That(grab.Player.Y, Is.GreaterThan(0.1f));
            for (int i = 0; i < 6; i++) grab.Step();
            Assert.That(grab.Player.VelocityX, Is.LessThan(-10));
            mage.Cooldowns[(int)CombatMove.Grab] = 32;
            var stomp = world.Copy();
            for (int i = 0; i < 14; i++) stomp.Step();
            Assert.That(stomp.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.Stomp));
            Assert.That(stomp.Player.Health, Is.LessThan(stomp.Player.MaxHealth));
            world.Player.X = 24;
            world.PlanEnemies();
            Assert.That(mage.Move, Is.EqualTo(CombatMove.Special));
            for (int i = 0; i < RectangleCombat.Spec(mage, CombatMove.Special).Startup; i++) world.Step();
            Assert.That(world.Projectiles[0].Spec.Damage, Is.GreaterThan(6));
            world.Player.X = 30;
            for (int i = 0; i < 22; i++) world.Step();
            Assert.That(mage.Move, Is.EqualTo(CombatMove.MagicHit));
            Assert.That(world.Projectiles.FindAll(p => p.Spec.Name == "Magic Missiles").Count, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FinalBossSummonCanBeInterruptedAndRequiresBothGolemsForVictory()
        {
            yield return SceneManager.LoadSceneAsync(FinalBossScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var world = arena.World.Copy();
            DefeatDungeonGuards(world);
            world.Player.X = 26;
            world.Player.Health = 200;
            for (int i = 0; i < 120 && world.Fighters.Find(f => f.IsBossMage).Move != CombatMove.Summon; i++)
                world.Step();
            var mage = world.Fighters.Find(f => f.IsBossMage);
            Assert.That(mage.Move, Is.EqualTo(CombatMove.Summon), $"Player at {world.Player.X}, {world.Player.Y}. {world.LastEvent}");
            var counter = world.Copy();
            counter.Player.X = mage.X - 2.4f;
            counter.Player.Y = mage.Y;
            counter.Player.Stun = 0;
            counter.Player.VelocityX = counter.Player.VelocityY = 0;
            Assert.That(counter.Start(0, CombatMove.Punch, 1, 0), Is.True);
            counter.Step();
            Assert.That(counter.Fighters.Find(f => f.IsBossMage).Move, Is.EqualTo(CombatMove.None));
            for (int i = 0; i < 48; i++) counter.Step();
            Assert.That(counter.Fighters.Exists(f => f.IsGolem), Is.False);
            for (int i = 0; i < 48 && mage.Elapsed < 47 && mage.Move == CombatMove.Summon; i++) world.Step();
            Assert.That(mage.Elapsed, Is.EqualTo(47));
            Assert.That(world.Fighters.Exists(f => f.IsGolem), Is.False);
            var stage = arena.GetComponent<RectangleStage>();
            stage.Draw(world);
            var forecast = RectanglePlan.Create(world, CombatMove.Wait, 1);
            stage.PreparePreview(forecast);
            stage.DrawPreview(forecast, 0.7f);
            stage.HidePreview();
            world.Step();
            stage.Draw(world);
            var golems = world.Fighters.FindAll(f => f.IsGolem);
            Assert.That(golems.Count, Is.EqualTo(2));
            foreach (var f in golems)
            {
                Assert.That(f.X, Is.GreaterThan(14));
                Assert.That(world.Terrain.Fits(f.X, f.Y, f), Is.True);
            }
            mage.Health = 0;
            Assert.That(world.Won, Is.False);
            golems[0].Health = golems[1].Health = 0;
            Assert.That(world.Won, Is.True);
        }

        private static RectangleCombat CrossGap(RectangleCombat world, float left, float right, float power = 0.55f)
        {
            if (world.Player.X > right) return world;
            world = WalkTo(world, left - 3.2f);
            Assert.That(world.Player.IsGrounded, Is.True, $"Takeoff at {left}.");
            Assert.That(world.Player.X, Is.InRange(left - 3.2f, left + 0.35f));
            world = Resolve(world, CombatMove.Jump, 0.8f, 0.6f, power);
            for (int wait = 0; wait < 20 && !world.Player.IsGrounded && !world.Lost; wait++)
                world = Resolve(world, CombatMove.Wait);
            Assert.That(world.Lost, Is.False, $"Jump into the gap at {left}.");
            Assert.That(world.Player.IsGrounded, Is.True);
            Assert.That(world.Player.X, Is.GreaterThan(right));
            return world;
        }

        private static RectangleCombat WalkTo(RectangleCombat world, float x)
        {
            for (int step = 0; step < 36 && world.Player.X < x && !world.Lost; step++)
            {
                world = Resolve(world, CombatMove.Move);
            }
            Assert.That(world.Lost, Is.False, $"Lost before reaching {x}.");
            Assert.That(world.Player.X, Is.GreaterThanOrEqualTo(x));
            return world;
        }

        private static RectangleCombat Resolve(RectangleCombat world, CombatMove move, float x = 1, float y = 0, float power = 1)
        {
            var plan = RectanglePlan.Create(world, move, x, y, power);
            Assert.That(plan, Is.Not.Null, $"Could not plan {move} at {world.Player.X:F2}.");
            return plan.Frames[plan.Frames.Count - 1];
        }

        [UnityTearDown]
        public IEnumerator UnloadArena()
        {
            Scene scene = SceneManager.GetSceneByPath(MainScene);
            if (!scene.isLoaded) scene = SceneManager.GetSceneByPath(FinalBossScene);
            if (!scene.isLoaded) yield break;

            SceneManager.SetActiveScene(SceneManager.CreateScene("ArenaFlowTestCleanup"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
