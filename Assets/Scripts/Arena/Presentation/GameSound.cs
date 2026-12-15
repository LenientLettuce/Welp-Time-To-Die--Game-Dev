using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class GameSound : MonoBehaviour
    {
        private static GameSound current;
        private SoundBank bank;
        private AudioSource buttons;
        private readonly List<AudioSource> actors = new();

        public static void Enter(GameObject host)
        {
            var scene = host.scene;
            if (!scene.isLoaded) return;
            if (current != null && current.gameObject.scene == scene) return;
            current = host.AddComponent<GameSound>();
            current.bank = Resources.Load<SoundBank>("SoundBank");
            current.buttons = current.Source(0.65f);
            var music = current.Source(0.32f);
            music.clip = current.bank.Music(scene.name);
            music.loop = true;
            if (music.clip != null) music.Play();
        }

        private AudioSource Source(float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = volume;
            return source;
        }

        public static void Click()
        {
            if (current != null) current.buttons.PlayOneShot(current.bank.click);
        }

        // Only committed frames reach here. Each fighter can interrupt its own sound.
        internal static void Resolve(RectangleCombat frame)
        {
            if (current == null) return;
            for (int i = 0; i < frame.Fighters.Count; i++)
            {
                var fighter = frame.Fighters[i];
                var clip = current.bank.Action(fighter, fighter.StartedThisFrame);
                if (clip == null) continue;
                while (current.actors.Count <= i) current.actors.Add(current.Source(0.8f));
                var source = current.actors[i];
                source.clip = clip;
                source.Play();
            }
        }
    }
}
