using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.Tests
{
    public sealed class ArenaFlowTests
    {
        private const string MainScene = "Assets/Scenes/Main.unity";
        private const string FinalBossScene = "Assets/Scenes/FinalBoss.unity";
        private const string LevelSelectScene = "Assets/Scenes/LevelSelect.unity";

        [SetUp]
        public void ResetChoices()
        {
            RectangleArena.FirstClass = FighterClass.Barbarian;
            RectangleArena.SecondClass = FighterClass.Wizard;
        }

        private static IEnumerator FinishGuide(int expected)
        {
            for (int i = 0; i < expected; i++)
            {
                var next = GameObject.Find("Controls guide/Tip/Next");
                Assert.That(next, Is.Not.Null, $"Missing tutorial step {i + 1}");
                next.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
            }
            Assert.That(GameObject.Find("Controls guide"), Is.Null);
        }

        [UnityTest]
        public IEnumerator WizardFirstOnlyShowsNewBarbarianTipsOnHandoff()
        {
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
        public IEnumerator WizardCooldownsBelongToTheCaster()
        {
            RectangleArena.FirstClass = RectangleArena.SecondClass = FighterClass.Wizard;
            yield return SceneManager.LoadSceneAsync(MainScene);
            var arena = Object.FindFirstObjectByType<RectangleArena>();
            var rigs = Object.FindObjectsByType<PlayerPhysicsAnimator>(FindObjectsSortMode.None);
            Assert.That(rigs.Length, Is.EqualTo(2));
            foreach (var rig in rigs)
                Assert.That(rig.GetComponentInChildren<SpriteRenderer>().forceRenderingOff, Is.False);

            arena.Select(CombatMove.FlyUp);
            arena.Commit();
            while (arena.IsPlaying) yield return null;
            var world = arena.World;
            Assert.That(world.ActiveIndex, Is.EqualTo(world.PartnerIndex));
            Assert.That(world.Fighters[0].Cooldowns[(int)CombatMove.FlyUp], Is.Positive);
            Assert.That(world.Player.Cooldowns[(int)CombatMove.FlyUp], Is.Zero);
            Assert.That(world.CanStart(world.ActiveIndex, CombatMove.FlyUp), Is.True);
        }

        [UnityTest]
        public IEnumerator MatchingClassesSkipSecondGuide()
        {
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
        public IEnumerator SwitchingDuringPreviewAndPlaybackClearsSceneReferences()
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
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TutorialAlternatesAndSkipsDeadPlayers()
        {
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
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(4));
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
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(2));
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
            Assert.That(arena.World.Player.Name, Is.EqualTo("P2"));
            Assert.That(rig.transform.position.x, Is.EqualTo(arena.World.Player.X).Within(0.05f));

            yield return SceneManager.LoadSceneAsync(LevelSelectScene);
            Assert.That(arena.gameObject.activeInHierarchy, Is.False);
            Assert.That(hud.activeInHierarchy, Is.False);
            yield return SceneManager.LoadSceneAsync(MainScene);
            Assert.That(Object.FindFirstObjectByType<RectangleArena>(), Is.SameAs(arena));
            Assert.That(GameObject.Find("Combat HUD"), Is.SameAs(hud));
            Assert.That(arena.World.Player.Class, Is.EqualTo(FighterClass.Wizard));
            Assert.That(arena.World.Fighters.Count, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator BothFinalBossCaveRoutesReachTheIdlingMage()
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

            var upper = CrossGap(arena.World.Copy(), -40f, -36f);
            Assert.That(upper.Player.Y, Is.GreaterThan(-1f));
            upper = CrossGap(upper, -29f, -26f);
            upper = CrossGap(upper, -3f, 0f);
            upper = WalkTo(upper, 16f);
            Assert.That(upper.Player.Y, Is.GreaterThan(0.1f), "The upper route should open above the arena.");
            Assert.That(WalkTo(upper, 38f).Finished, Is.False);

            var lower = WalkTo(arena.World.Copy(), -32f);
            Assert.That(lower.Player.Y, Is.LessThan(-5f), "The fork should lead into the lower cave.");
            var walking = lower.Copy();
            for (int step = 0; step < 12 && !walking.Lost; step++) walking = Resolve(walking, CombatMove.Move);
            Assert.That(walking.Lost, Is.True, "Walking into a spike pit should trigger the hazard.");

            lower = CrossGap(lower, -28f, -25f);
            lower = CrossGap(lower, -14f, -10f, 0.43f);
            lower = CrossGap(lower, 0f, 3f);
            lower = WalkTo(lower, 16f);
            Assert.That(lower.Player.Y, Is.EqualTo(0f).Within(0.03f));
            Assert.That(WalkTo(lower, 38f).Finished, Is.False);

            var terrain = arena.World.Terrain;
            Assert.That(terrain.Fits(-30f, 8.01f), Is.True, "The upper offshoot should be open.");
            Assert.That(terrain.Fits(-34f, 8.01f), Is.False, "The upper offshoot should end in rock.");
            Assert.That(terrain.Fits(-6f, -14.99f), Is.True, "The lower offshoot should be open.");
            Assert.That(terrain.Fits(-2f, -14.99f), Is.False, "The lower offshoot should end in rock.");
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
