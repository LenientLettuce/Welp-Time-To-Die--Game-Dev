using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WelpTimeToDie.RectanglePrototype
{
    // One persistent mixer. Only committed frames emit combat sounds.
    public sealed class GameSound : MonoBehaviour
    {
        public enum Cue { Click, Confirm, Step, Jump, Swing, Spell, Hit, Guard, Blast, Win, Lose }
        const int Rate = 22050;
        static GameSound instance;
        AudioSource music, effects;
        readonly AudioClip[] clips = new AudioClip[11];
        public static bool MusicOn => PlayerPrefs.GetInt("MusicOn", 1) == 1;
        public static bool EffectsOn => PlayerPrefs.GetInt("EffectsOn", 1) == 1;

        public static void StartMusic()
        {
            if (instance != null) return;
            instance = new GameObject("Game audio").AddComponent<GameSound>();
            DontDestroyOnLoad(instance.gameObject);
            instance.Setup();
        }

        static void DisableCameraListeners(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true))
                    listener.enabled = false;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= DisableCameraListeners;
            if (music != null && music.clip != null) Destroy(music.clip);
            foreach (var clip in clips) if (clip != null) Destroy(clip);
            if (instance == this) instance = null;
        }

        void Setup()
        {
            // Keep one 2D listener across scene transitions, including frames with no camera.
            DisableCameraListeners(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            gameObject.AddComponent<AudioListener>();
            SceneManager.sceneLoaded += DisableCameraListeners;
            music = gameObject.AddComponent<AudioSource>();
            effects = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.volume = .32f;
            music.mute = !MusicOn;
            music.clip = Compose();
            music.Play();
            Tone(Cue.Click, 720, 960, .055f);
            Tone(Cue.Confirm, 330, 660, .18f);
            Tone(Cue.Step, 135, 52, .12f, .4f);
            Tone(Cue.Jump, 210, 680, .28f);
            Tone(Cue.Swing, 380, 70, .16f, .65f);
            Tone(Cue.Spell, 980, 245, .38f);
            Tone(Cue.Hit, 175, 38, .22f, .36f);
            Tone(Cue.Guard, 1250, 760, .2f, .15f);
            Tone(Cue.Blast, 100, 26, .56f, .7f);
            Tone(Cue.Win, 392, 1175, .85f);
            Tone(Cue.Lose, 293, 65, .95f);
        }

        public static void ToggleMusic()
        {
            PlayerPrefs.SetInt("MusicOn", MusicOn ? 0 : 1);
            instance.music.mute = !MusicOn;
        }

        public static void ToggleEffects()
        {
            PlayerPrefs.SetInt("EffectsOn", EffectsOn ? 0 : 1);
            Play(Cue.Click);
        }

        float nextTick;
        internal static void Adjust()
        {
            if (instance == null || Time.unscaledTime < instance.nextTick) return;
            instance.nextTick = Time.unscaledTime + .12f;
            Play(Cue.Click);
        }

        public static void Play(Cue cue)
        {
            if (instance != null && EffectsOn)
                instance.effects.PlayOneShot(instance.clips[(int)cue], cue == Cue.Click ? .23f : .48f);
        }

        internal static void Resolve(RectangleCombat before, RectangleCombat after)
        {
            if (after.Finished && !before.Finished) Play(after.Lost ? Cue.Lose : Cue.Win);
            foreach (var burst in after.SpellBursts)
                if (burst.Frame == after.Frame) Play(burst.IsFireball ? Cue.Blast : Cue.Spell);
            foreach (var hit in after.CombatCues)
            {
                if (hit.Frame != after.Frame) continue;
                Play(hit.Kind switch {
                    RectangleCombat.CueKind.Block => Cue.Guard,
                    RectangleCombat.CueKind.Hit => Cue.Hit,
                    RectangleCombat.CueKind.LaunchDust => Cue.Jump,
                    RectangleCombat.CueKind.Dust => Cue.Step,
                    _ => Cue.Swing
                });
                break;
            }
            foreach (var f in after.Fighters)
            {
                if (f.Elapsed != 1 || f.Move == CombatMove.None || f.Move == CombatMove.Wait || !f.IsAlive || f.Stun > 0) continue;
                Play(f.Move switch {
                    CombatMove.Move => Cue.Step,
                    CombatMove.Jump or CombatMove.FlyUp => Cue.Jump,
                    CombatMove.MiniShield or CombatMove.Block => Cue.Guard,
                    CombatMove.Special or CombatMove.MagicHit or CombatMove.Charm or CombatMove.CoreLaser
                        or CombatMove.Summon or CombatMove.Pulse or CombatMove.Hide => Cue.Spell,
                    _ => Cue.Swing
                });
            }
        }

        static AudioClip Clip(string title, float[] samples)
        {
            var clip = AudioClip.Create(title, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void Tone(Cue cue, float start, float end, float duration, float noise = 0)
        {
            var samples = new float[(int)(Rate * duration)];
            var random = new System.Random(17);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, u = t / duration;
                float wave = Mathf.Sin(2 * Mathf.PI * t * Mathf.Lerp(start, end, u * .5f));
                samples[i] = Mathf.Lerp(wave, (float)random.NextDouble() * 2 - 1, noise)
                    * Mathf.Min(1, t * 250) * (1 - u) * (1 - u);
            }
            clips[(int)cue] = Clip(cue.ToString(), samples);
        }

        // Original 16-bar loop in D minor, 120 bpm. Each step is one eighth note.
        static AudioClip Compose()
        {
            int[] bass = { 38, 34, 41, 36, 38, 34, 36, 33 };
            int[] melody = { 74, 0, 69, 72, 77, 0, 76, 72, 70, 0, 65, 69, 74, 0, 72, 69,
                69, 72, 77, 0, 81, 79, 77, 0, 76, 0, 72, 67, 69, 72, 76, 0 };
            var samples = new float[Rate * 32];
            var rng = new System.Random(31);
            for (int step = 0; step < 128; step++)
            {
                int root = bass[step / 8 % 8];
                int note = melody[step % 32];
                if (step % 32 == 30) note = step % 64 == 62 ? 73 : 76;
                int offset = step * Rate / 4;
                if (step % 2 == 0) Pluck(offset, root, .30f, .46f);
                if (note != 0) Pluck(offset, note, .17f, .43f);
                if (step >= 64 && step % 2 == 1) Pluck(offset, root + 19, .09f, .22f);
                for (int i = 0; i < Rate / 8; i++)
                {
                    float t = i / (float)Rate;
                    float drum = step % 4 == 0 ? .32f * Mathf.Sin(410 * t + 5 * (1 - Mathf.Exp(-35 * t))) : 0;
                    float hat = (float)(rng.NextDouble() - .5) * (step % 4 == 2 ? .27f : .08f);
                    samples[offset + i] += (drum + hat) * Mathf.Exp(-40 * t);
                }
            }
            return Clip("One More Turn", samples);

            void Pluck(int offset, int midi, float gain, float length)
            {
                float hz = 440 * Mathf.Pow(2, (midi - 69) / 12f);
                for (int i = 0; i < Rate * length; i++)
                {
                    float t = i / (float)Rate, phase = t * hz * 2 * Mathf.PI;
                    float envelope = Mathf.Min(1, t * 120) * Mathf.Pow(1 - t / length, 2);
                    samples[(offset + i) % samples.Length] += gain * envelope *
                        (.76f * Mathf.Sin(phase) + .24f * Mathf.Sin(3 * phase));
                }
            }
        }
    }
}
