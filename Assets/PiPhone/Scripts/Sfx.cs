using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The phone's sounds. The game uses Minecraft's own (note block hat, chime and bass, the level-up), which can't be
    /// copied, so these are made here to sound like them: a short tick, a bell, a low pluck, a rising chord.
    /// </summary>
    public static class Sfx
    {
        public static AudioClip Hat, Chime, Bass, LevelUp, Bell, Pling, Voice, Shutter;
        static AudioSource[] sources;                               // a few, so a sound's pitch never changes one still playing
        static int next;
        const int RATE = 44100;

        public static void Init(GameObject host)
        {
            sources = new AudioSource[8];
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = host.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
            }
            Hat = Make("hat", 0.05f, (t, i) => Noise(i) * Mathf.Exp(-t * 90));
            Chime = Make("chime", 1.2f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 740 * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 1480 * t)) * Mathf.Exp(-t * 4));
            Bass = Make("bass", 0.6f, (t, i) => Mathf.Sin(2 * Mathf.PI * 92.5f * t + 2 * Mathf.Sin(2 * Mathf.PI * 185 * t)) * Mathf.Exp(-t * 7));
            // the note block bell (a text comes in, the ring at the other end): bright, with a bell's out-of-tune overtones
            Bell = Make("bell", 1.6f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 1480 * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1480 * 2.76f * t) * Mathf.Exp(-t * 6)
                + 0.3f * Mathf.Sin(2 * Mathf.PI * 1480 * 5.4f * t) * Mathf.Exp(-t * 12)) * Mathf.Exp(-t * 3) * 0.7f);
            // the pling (the ringtone): an electric piano's soft tine
            Pling = Make("pling", 0.9f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 740 * t + 1.2f * Mathf.Exp(-t * 8) * Mathf.Sin(2 * Mathf.PI * 740 * t))
                + 0.25f * Mathf.Sin(2 * Mathf.PI * 2220 * t) * Mathf.Exp(-t * 10)) * Mathf.Exp(-t * 5));
            // a syllable of a friend's voice on a call: a short vowel, its pitch sliding down
            Voice = Make("voice", 0.09f, (t, i) =>
            {
                float f = 210 - t * 500, env = Mathf.Sin(Mathf.PI * t / 0.09f);
                float ph = 2 * Mathf.PI * f * t;
                return (Mathf.Sin(ph) + 0.5f * Mathf.Sin(2 * ph) + 0.35f * Mathf.Sin(3 * ph) + 0.2f * Mathf.Sin(5 * ph)) * env * 0.6f;
            });
            // the shutter: two clicks, the second softer
            Shutter = Make("shutter", 0.16f, (t, i) => Noise(i) * (Mathf.Exp(-t * 160) + (t > 0.07f ? 0.6f * Mathf.Exp(-(t - 0.07f) * 120) : 0)));
            LevelUp = Make("levelup", 0.9f, (t, i) =>
            {
                float f = t < 0.15f ? 523 : t < 0.3f ? 659 : 784;
                return Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.35f * Mathf.Exp(-(t % 0.15f) * 6) * (1 - t / 0.9f);
            });
        }

        static uint noise = 22222;

        static float Noise(int i)
        {
            noise = noise * 1664525 + 1013904223;
            return (noise >> 8) / (float)(1 << 24) * 2 - 1;
        }

        static AudioClip Make(string name, float seconds, System.Func<float, int, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * RATE);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)RATE, i) * 0.5f, -1, 1);
            var clip = AudioClip.Create(name, n, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A sound at a pitch (1 as made) and volume, as the game's forUI(sound, pitch, volume).</summary>
        public static void Play(AudioClip clip, float pitch, float volume)
        {
            if (sources == null || clip == null) return;
            AudioSource source = sources[next];
            next = (next + 1) % sources.Length;
            source.pitch = pitch;
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }
    }
}
