using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed class GameSound : MonoBehaviour
    {
        private static GameSound current;
        private SoundBank bank;
        private AudioSource buttons, music, footstep, fire;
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
            current.fire.volume = gain;
            if (current.footstep != null) current.footstep.volume = ActorGain * gain;
            foreach (var source in current.actors) source.volume = current.EffectVolume(source.clip, gain);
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
            current.fire = current.Source(Gain(Channel.Effects));
            current.fire.clip = current.bank.fire;
            current.fire.priority = 64;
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

        // The golem impact peaks much louder than the other effects.
        private float EffectVolume(AudioClip clip, float gain) =>
            gain * (clip == bank.golem ? 0.26f : clip == bank.gundam ? 1f : ActorGain);

        // Only committed frames reach here. Each fighter can interrupt its own sound.
        internal static void Resolve(RectangleCombat frame)
        {
            if (current == null) return;
            bool firePlayed = false;
            for (int i = 0; i < frame.Fighters.Count; i++)
            {
                var fighter = frame.Fighters[i];
                var clip = current.bank.Action(fighter, fighter.MoveCue);
                if (clip == null) continue;
                // Let the full burst ring out across follow-up moves. Two simultaneous
                // casts share one burst to avoid doubling the same waveform.
                if (clip == current.bank.fire)
                {
                    if (!firePlayed) current.fire.PlayOneShot(clip);
                    firePlayed = true;
                    continue;
                }
                float gain = Gain(Channel.Effects);
                if (clip == current.bank.golemwalk)
                {
                    // Share the final isolated footfall. Adjacent moves and simultaneous
                    // steps must not restart or double up the four-second recording.
                    if (current.footstep == null) current.footstep = current.Source(ActorGain * gain);
                    var step = current.footstep;
                    if (step.isPlaying) continue;
                    step.clip = clip;
                    step.time = 3.53f;
                    step.Play();
                    continue;
                }
                while (current.actors.Count <= i) current.actors.Add(current.Source(0));
                var source = current.actors[i];
                source.Stop();
                source.clip = clip;
                source.volume = current.EffectVolume(clip, gain);
                // Skip the quiet lead-ins so short turns still have an audible cue.
                source.time = clip == current.bank.golem ? 0.27f : clip == current.bank.magic ? 1.02f : 0f;
                source.Play();
            }
        }
    }
}
