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
        [UnityTest]
        public IEnumerator LorePagesShowOneAnimatedPortraitAndCloseCleanly()
        {
            yield return SceneManager.LoadSceneAsync("LevelSelect");
            yield return null;
            void Press(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();
            Press("Game menus/Lore");
            Assert.IsNotNull(GameObject.Find("Passage"));
            foreach (var name in new[] { "Enemies", "Golems", "Traps", "The Bad Wizard",
                "Playable Characters", "The Wizard", "The Rogue" })
            {
                Press(name);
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
                Volume(music).value = 43;
                Volume(effects).value = 62;
                Press(effects + "Mute");
                Press(card + "Back");
                yield return SceneManager.LoadSceneAsync("Main");
                yield return null;
                Press("Pause  [Esc]");
                Press(card + "Audio");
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
