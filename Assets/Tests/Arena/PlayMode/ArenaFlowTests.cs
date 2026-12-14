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

        [UnityTearDown]
        public IEnumerator UnloadArena()
        {
            Scene scene = SceneManager.GetSceneByPath(MainScene);
            if (!scene.isLoaded) yield break;

            SceneManager.SetActiveScene(SceneManager.CreateScene("ArenaFlowTestCleanup"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
