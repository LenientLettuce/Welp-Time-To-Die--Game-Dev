using System.Collections;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.Tests
{
    public sealed class PresentationTests
    {
        static void CheckMenuText()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var text in GameObject.Find("Game menus").GetComponentsInChildren<TMPro.TMP_Text>())
                ArenaFlowTests.AssertTextFits(text);
        }

        [UnityTest]
        public IEnumerator LorePagesShowOneAnimatedPortraitAndCloseCleanly()
        {
            yield return SceneManager.LoadSceneAsync("LevelSelect");
            yield return null;
            void Press(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();
            Press("Game menus/Lore");
            CheckMenuText();
            Assert.IsNotNull(GameObject.Find("Passage"));
            foreach (var name in new[] { "Enemies", "Golems", "Gundam", "The Bad Wizard",
                "Playable Characters", "The Wizard", "The Rogue" })
            {
                Press(name);
                CheckMenuText();
                var story = GameObject.Find("The Story").GetComponent<Button>();
                Assert.AreEqual(story.colors.normalColor, story.targetGraphic.canvasRenderer.GetColor(),
                    "Inactive tabs must already have their final tint on the frame they appear.");
                yield return null;
                Assert.AreEqual(1, Object.FindObjectsByType<LorePortrait>(FindObjectsSortMode.None).Length, name);
                var camera = GameObject.Find("Lore portrait camera").GetComponent<Camera>();
                Assert.IsNotNull(camera.targetTexture);
                Assert.Greater(camera.transform.position.x, 900, name);
                Assert.Greater(camera.orthographicSize, .01f, name);
                Assert.AreEqual(0, Time.timeScale);
            }
            Press("The Story");
            yield return null;
            Assert.IsNull(GameObject.Find("Lore portrait camera"));
            Press("Close book");
            Assert.AreEqual(1, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator AudioControlsCarryOverFromTitleToPause()
        {
            const string card = "Game menus/Menu overlay/Menu card/";
            const string music = card + "Background music/";
            const string effects = card + "Sound effects/";
            void Press(string path) => GameObject.Find(path).GetComponent<Button>().onClick.Invoke();
            Slider Volume(string path) => GameObject.Find(path + "Volume").GetComponent<Slider>();
            var m = GameSound.Channel.Music;
            var e = GameSound.Channel.Effects;
            float oldMusic = GameSound.Volume(m), oldEffects = GameSound.Volume(e);
            bool muteMusic = GameSound.Muted(m), muteEffects = GameSound.Muted(e);
            try
            {
                GameSound.SetVolume(m, 1, false);
                GameSound.SetVolume(e, 1, false);
                yield return SceneManager.LoadSceneAsync("LevelSelect");
                yield return null;
                Press("Game menus/Audio");
                CheckMenuText();
                Volume(music).value = 43;
                Volume(effects).value = 62;
                Press(effects + "Mute");
                Press(card + "Back");
                yield return SceneManager.LoadSceneAsync("Main");
                yield return null;
                Press("Pause  [Esc]");
                Press(card + "Audio");
                CheckMenuText();
                Assert.AreEqual(43, Volume(music).value);
                Assert.AreEqual(62, Volume(effects).value);
                var sources = Object.FindFirstObjectByType<GameSound>().GetComponents<AudioSource>();
                var loop = System.Array.Find(sources, s => s.loop);
                var clicks = System.Array.Find(sources, s => !s.loop);
                Assert.Greater(loop.volume, 0);
                Assert.AreEqual(0, clicks.volume);
                Press(effects + "Mute");
                Assert.Greater(clicks.volume, 0);
                Press(music + "Mute");
                Assert.AreEqual(0, loop.volume);
                Press(music + "Mute");
                Assert.AreEqual(43, Volume(music).value);
                Assert.Greater(loop.volume, 0);
                Press(card + "Back");
                Press(card + "Resume");
            }
            finally
            {
                GameSound.SetVolume(m, oldMusic, muteMusic);
                GameSound.SetVolume(e, oldEffects, muteEffects);
                PlayerPrefs.Save();
                Time.timeScale = 1;
            }
        }

        [UnityTest]
        public IEnumerator SceneChangesReplaceTheLoop()
        {
            foreach (string scene in new[] { "Tutorial", "Main", "FinalBoss", "LevelSelect" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;
                var hosts = Object.FindObjectsByType<GameSound>(FindObjectsSortMode.None);
                Assert.AreEqual(1, hosts.Length, scene);
                var loops = System.Array.FindAll(hosts[0].GetComponents<AudioSource>(), source => source.loop);
                Assert.AreEqual(1, loops.Length, scene);
                Assert.AreSame(Resources.Load<SoundBank>("SoundBank").Music(scene), loops[0].clip);
            }
        }

        [Test]
        public void SceneMusicAndButtonsUseSuppliedClips()
        {
            var bank = Resources.Load<SoundBank>("SoundBank");
            Assert.AreEqual("opening", bank.Music("LevelSelect").name);
            Assert.AreEqual("tutorial", bank.Music("Tutorial").name);
            Assert.AreEqual("level1", bank.Music("Main").name);
            Assert.AreEqual("boss", bank.Music("FinalBoss").name);
            Assert.AreEqual("click", bank.click.name);
        }

        [UnityTest]
        public IEnumerator FirePlaysDuringCommittedWizardAndRogueMoves()
        {
            var previous = RectangleArena.FirstClass;
            bool duo = RectangleArena.TwoPlayers;
            try
            {
                RectangleArena.TwoPlayers = false;
                foreach (var hero in new[] { FighterClass.Wizard, FighterClass.Rogue })
                {
                    RectangleArena.FirstClass = hero;
                    yield return SceneManager.LoadSceneAsync("Main");
                    yield return null;
                    var arena = Object.FindFirstObjectByType<RectangleArena>();
                    var sources = Object.FindFirstObjectByType<GameSound>().GetComponents<AudioSource>();
                    var fire = System.Array.Find(sources, s => s.clip == Resources.Load<SoundBank>("SoundBank").fire);
                    Assert.AreEqual(hero, arena.World.Player.Class);
                    arena.Select(CombatMove.Special);
                    Assert.IsFalse(fire.isPlaying);
                    int release = RectangleCombat.Spec(arena.World.Player, CombatMove.Special).Startup;
                    for (int i = 0; i < release; i++) arena.StepFrame();
                    Assert.AreEqual(CombatMove.Special, arena.World.Player.MoveCue);
                    Assert.IsTrue(fire.isPlaying, hero.ToString());
                }
            }
            finally
            {
                RectangleArena.FirstClass = previous;
                RectangleArena.TwoPlayers = duo;
            }
        }

        [TestCase(FighterClass.Wizard)]
        [TestCase(FighterClass.Rogue)]
        public void FireSoundStartsOnRelease(FighterClass hero)
        {
            var world = RectangleCombat.CreateBasic(hero, true);
            Assert.IsTrue(world.Start(0, CombatMove.Special, 1, 0));
            var bank = Resources.Load<SoundBank>("SoundBank");
            int release = RectangleCombat.Spec(world.Player, CombatMove.Special).Startup;
            for (int tick = 1; tick <= release + 1; tick++)
            {
                world.Step();
                var cue = bank.Action(world.Player, world.Player.MoveCue);
                Assert.AreSame(tick == release ? bank.fire : null, cue);
            }
            Assert.That(bank.fire.length, Is.InRange(0.9f, 1.2f));
        }

        [UnityTest]
        public IEnumerator SimultaneousGolemStepsShareOneFootfall()
        {
            yield return SceneManager.LoadSceneAsync("LevelSelect");
            yield return null;
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian);
            // The factory already planned an opening move for each enemy.
            world.Fighters[1].Move = world.Fighters[2].Move = CombatMove.None;
            Assert.IsTrue(world.Start(1, CombatMove.Move, -1, 0));
            Assert.IsTrue(world.Start(2, CombatMove.Move, -1, 0));
            world.Step();
            Assert.AreEqual(CombatMove.Move, world.Fighters[1].MoveCue);
            Assert.AreEqual(CombatMove.Move, world.Fighters[2].MoveCue);
            GameSound.Resolve(world);
            var sources = Object.FindFirstObjectByType<GameSound>().GetComponents<AudioSource>();
            var steps = System.Array.FindAll(sources, s => s.clip != null && s.clip.name == "golemwalk");
            Assert.AreEqual(1, steps.Length);
            world.Step();
            Assert.AreEqual(CombatMove.None, world.Fighters[1].MoveCue);
            Assert.AreEqual(CombatMove.None, world.Fighters[2].MoveCue);
        }

        [Test]
        public void GolemAttackSoundsOnceAtTheFirstActiveFrame()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, true);
            var enemy = world.Fighters[1];
            enemy.Move = CombatMove.None;
            enemy.Cooldowns[(int)CombatMove.Punch] = 0;
            Assert.IsTrue(world.Start(1, CombatMove.Punch, -1, 0));
            int release = RectangleCombat.Spec(enemy, CombatMove.Punch).Startup;
            for (int tick = 1; tick <= release + 1; tick++)
            {
                world.Step();
                Assert.AreEqual(tick == release ? CombatMove.Punch : CombatMove.None, enemy.MoveCue);
            }
        }

        [Test]
        public void SharedMoveIdsUseTheActingFightersSound()
        {
            var bank = Resources.Load<SoundBank>("SoundBank");
            var actor = new RectangleFighter { IsPlayer = true, Class = FighterClass.Wizard };
            void Check(CombatMove move, string expected) => Assert.AreEqual(expected, bank.Action(actor, move).name);
            Check(CombatMove.FlyUp, "wizardfly");
            Check(CombatMove.Block, "magic");
            Check(CombatMove.Special, "fire");
            actor.Class = FighterClass.Rogue;
            Check(CombatMove.Special, "fire");
            Check(CombatMove.Punch, "stab");
            Check(CombatMove.MiniShield, "shield");
            Check(CombatMove.Dodge, "slidemoves");
            actor.Class = FighterClass.Barbarian;
            Check(CombatMove.Punch, "barbarian");
            Check(CombatMove.Block, "shield");
            actor = new RectangleFighter { IsGolem = true };
            Check(CombatMove.Move, "golemwalk");
            Check(CombatMove.Punch, "golem");
            actor = new RectangleFighter { IsTurret = true };
            Check(CombatMove.Pulse, "gundam");
            actor = new RectangleFighter { Goblin = GoblinRole.Axe };
            Check(CombatMove.AxeSwing, "goblin");
            actor = new RectangleFighter { IsBossMage = true };
            Check(CombatMove.Special, "bossrage");
            Assert.IsNull(bank.Action(actor, CombatMove.None));
        }

        [Test]
        public void DungeonPaletteBrightensEveryClass()
        {
            foreach (FighterClass hero in System.Enum.GetValues(typeof(FighterClass)))
            {
                var light = PlayerPhysicsAnimator.ClassTint(hero, true);
                var dark = PlayerPhysicsAnimator.ClassTint(hero, false);
                Assert.Greater(light.grayscale, dark.grayscale + 0.3f);
            }
        }
    }
}
