using System.Collections;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.Tests
{
    public sealed class PresentationTests
    {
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
