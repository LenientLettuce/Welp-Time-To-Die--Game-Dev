using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class GameSound : MonoBehaviour
    {
        private static GameSound current;
        private SoundBank bank;
        private AudioSource buttons, music;
        private const float ClickGain = 0.65f, ActorGain = 0.8f, MusicGain = 0.32f;
        public enum Channel { Music, Effects }

        public static float Volume(Channel channel) =>
            Mathf.Clamp01(PlayerPrefs.GetFloat("Audio.Volume." + channel, 1f));

        public static bool Muted(Channel channel) =>
            PlayerPrefs.GetInt("Audio.Muted." + channel, 0) != 0;

        private static float Gain(Channel channel) => Muted(channel) ? 0f : Volume(channel);

        public static void SetVolume(Channel channel, float volume, bool muted)
        {
            PlayerPrefs.SetFloat("Audio.Volume." + channel, Mathf.Clamp01(volume));
            PlayerPrefs.SetInt("Audio.Muted." + channel, muted ? 1 : 0);
            if (current == null) return;
            float gain = Gain(channel);
            if (channel == Channel.Music)
            {
                current.music.volume = MusicGain * gain;
                return;
            }
            current.buttons.volume = ClickGain * gain;
            foreach (var source in current.actors) source.volume = ActorGain * gain;
        }

        private readonly List<AudioSource> actors = new();

        public static void Enter(GameObject host)
        {
            var scene = host.scene;
            if (!scene.isLoaded) return;
            if (current != null && current.gameObject.scene == scene) return;
            current = host.AddComponent<GameSound>();
            current.bank = Resources.Load<SoundBank>("SoundBank");
            current.buttons = current.Source(ClickGain * Gain(Channel.Effects));
            var music = current.music = current.Source(MusicGain * Gain(Channel.Music));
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
                while (current.actors.Count <= i) current.actors.Add(current.Source(ActorGain * Gain(Channel.Effects)));
                var source = current.actors[i];
                source.clip = clip;
                source.Play();
            }
        }
    }
}
