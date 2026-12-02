using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PiPhone
{
    /// <summary>
    /// The Media app (the game's PhoneMedia). In the game you paste a link and WATERmedia plays it from your phone; here
    /// the phone plays from its own little library: three old carols it plays itself (music-box notes), any song you
    /// put in its Music folder (MP3, OGG or WAV), and a link you paste straight to a song file. It comes out of the
    /// phone's speaker, from where the phone is, tinny as a phone is. Enter plays and pauses, ← stops (with nothing on:
    /// paste a link), → the next song, ↑ ↓ the volume. It keeps playing with the app closed.
    /// </summary>
    public static class PhoneMedia
    {
        public const int MAX_VOLUME = 100, START_VOLUME = 60;

        sealed class Song
        {
            public string title, from;
            public AudioClip clip;
            public string file, url;                                // where it is read from (null: made here)
            public string problem = "";
            public bool loading;
            public System.Func<AudioClip> make;
        }

        static readonly List<Song> songs = new List<Song>();
        static int index = -1;                                     // the song loaded, or -1: nothing
        public static bool playing;
        public static int volume = START_VOLUME;
        static AudioSource speaker;
        static MonoBehaviour host;
        static float grown;

        public static string Folder
        {
            get
            {
                string f = Path.Combine(Application.persistentDataPath, "Music");
                Directory.CreateDirectory(f);
                return f;
            }
        }

        /// <summary>The speaker: on the phone, heard from where it is, without the low and the very high a phone can't play.</summary>
        public static void Init(MonoBehaviour app, GameObject phone)
        {
            host = app;
            speaker = phone.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1;
            speaker.minDistance = 0.25f;
            speaker.maxDistance = 6;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.dopplerLevel = 0;
            phone.AddComponent<AudioHighPassFilter>().cutoffFrequency = 450;
            phone.AddComponent<AudioLowPassFilter>().cutoffFrequency = 7500;
            volume = PlayerPrefs.GetInt("volume", START_VOLUME);
            Library();
        }

        static void Library()
        {
            songs.Clear();
            songs.Add(new Song { title = "Jingle Bells", from = "Music box · πPhone", make = () => Carols.JingleBells() });
            songs.Add(new Song { title = "We Wish You a Merry Christmas", from = "Music box · πPhone", make = () => Carols.WeWish() });
            songs.Add(new Song { title = "Deck the Halls", from = "Music box · πPhone", make = () => Carols.DeckTheHalls() });
            foreach (string f in Directory.GetFiles(Folder))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".mp3" || ext == ".ogg" || ext == ".wav") songs.Add(new Song { title = Path.GetFileNameWithoutExtension(f), from = "Your Music folder", file = f });
            }
        }

        static Song Now => index < 0 || index >= songs.Count ? null : songs[index];

        // ---- the keys ----

        public static void Enter()
        {
            if (Now == null)
            {
                Load(0);
                return;
            }
            Phone.Click();
            if (playing) Pause();
            else Resume();
        }

        public static void Move(int dx, int dy)
        {
            if (dx > 0)
            {
                Load(Now == null ? 0 : (index + 1) % songs.Count);
            }
            else if (dx < 0 && Now != null)
            {
                Stop();
                Phone.Click();
            }
            else if (dx < 0)
            {
                PhoneTyping.Begin("Paste a link to a song file", Paste);
            }
            else if (dy != 0)
            {
                volume = Mathf.Clamp(volume - dy * 10, 0, MAX_VOLUME);
                PlayerPrefs.SetInt("volume", volume);
                Phone.Click();
            }
        }

        public static string Mid() => Now == null ? "⏎ Play" : playing ? "⏎ Pause" : "⏎ Play";

        public static string Right() => Now != null ? "↕ Volume" : "← Paste link";

        static void Paste(string url)
        {
            url = url.Trim();
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
            {
                PhoneHud.Toast("That isn't a link");
                return;
            }
            string host = url;
            try
            {
                host = new System.Uri(url).Host;
            }
            catch (System.UriFormatException)
            {
            }
            string name = Path.GetFileNameWithoutExtension(url.Split('?')[0]);
            songs.Add(new Song { title = name.Length > 0 ? UnityWebRequest.UnEscapeURL(name) : host, from = host.StartsWith("www.") ? host.Substring(4) : host, url = url });
            Load(songs.Count - 1);
        }

        static void Load(int i)
        {
            if (speaker == null || songs.Count == 0) return;
            Stop();
            index = i;
            Song s = songs[i];
            Phone.Click();
            if (s.clip != null)
            {
                Play(s);
            }
            else if (s.make != null)
            {
                s.clip = s.make();
                Play(s);
            }
            else if (!s.loading)
            {
                host.StartCoroutine(Fetch(s));
            }
        }

        /// <summary>A song file read (from the Music folder, or a link), then played if it is still the one wanted.</summary>
        static IEnumerator Fetch(Song s)
        {
            s.loading = true;
            s.problem = "";
            string where = s.file != null ? "file:///" + s.file.Replace('\\', '/') : s.url;
            string ext = Path.GetExtension((s.file ?? s.url).Split('?')[0]).ToLowerInvariant();
            AudioType type = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : AudioType.MPEG;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(where, type))
            {
                yield return req.SendWebRequest();
                s.loading = false;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    s.problem = "Can't play this: " + (req.responseCode > 0 ? "the site said " + req.responseCode : req.error);
                    yield break;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length <= 0)
                {
                    s.problem = "Can't play this: not a song file (MP3, OGG, WAV)";
                    yield break;
                }
                s.clip = clip;
            }
            if (Now == s) Play(s);
        }

        static void Play(Song s)
        {
            speaker.clip = s.clip;
            speaker.loop = false;
            speaker.time = 0;
            speaker.Play();
            playing = true;
        }

        static void Pause()
        {
            speaker.Pause();
            playing = false;
        }

        static void Resume()
        {
            if (Now?.clip == null) return;
            speaker.UnPause();
            if (!speaker.isPlaying) speaker.Play();
            playing = true;
        }

        static void Stop()
        {
            if (speaker != null) speaker.Stop();
            playing = false;
            index = -1;
        }

        /// <summary>Each tick: the loudness, and the next song when one ends.</summary>
        public static void Tick()
        {
            if (speaker == null) return;
            speaker.volume = volume / (float)MAX_VOLUME;
            Song s = Now;
            if (s?.clip != null && playing && Application.isPlaying && !speaker.isPlaying && speaker.time <= 0.01f) Load((index + 1) % songs.Count);
        }

        static string Clock(float seconds)
        {
            int s = (int)seconds;
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        // ---- drawing ----

        public static uint BackTop => playing ? 0xFF3B1E6A : 0xFF24133C;

        public static void Render(Gui g, PhoneFont font, int x, int y, int w, int h)
        {
            float cx = x + w / 2f;
            Song s = Now;
            bool on = s != null && playing;
            float to = on ? 1 : 0;
            grown += Mathf.Sign(to - grown) * Mathf.Min(Mathf.Abs(to - grown), Time.unscaledDeltaTime / 0.18f);
            if (!Application.isPlaying) grown = to;
            float ease = grown * grown * (3 - 2 * grown), side = 50 + 12 * ease, ax = cx - side / 2, ay = y + 9 + (62 - side) / 2;
            Draw.RoundRect(g, ax - 0.5f, ay + 1.5f, side + 1, side + 1, 7, 0x58000000);
            Record(g, ax, ay, side, on, s != null);
            float left = x + 8, wide = w - 16, ty = y + 78;
            if (s == null)
            {
                PhoneUi.Center(g, font, "Nothing playing", cx, ty + 2, PhoneUi.HEAD, PhoneUi.INK);
                PhoneUi.Center(g, font, songs.Count + " songs: ⏎ plays, → the next", cx, ty + 13, PhoneUi.SMALL, 0xB4FFFFFF, wide);
                PhoneUi.Wrap(g, font, "Put MP3s in the phone's Music folder to add yours", cx, ty + 24, PhoneUi.TINY + 0.05f, 0x80FFFFFF, wide);
                return;
            }
            string problem = s.loading ? "Loading…" : s.problem;
            PhoneUi.Text(g, font, s.title, left, ty, 0.8f, PhoneUi.INK, wide);
            PhoneUi.Text(g, font, problem.Length == 0 ? s.from : problem, left, ty + 9, PhoneUi.SMALL, problem.Length == 0 || s.loading ? 0xB4FFFFFF : 0xFFFFC46B, wide);
            float pos = s.clip != null ? speaker.time : 0, length = s.clip != null ? s.clip.length : 0;
            float by = ty + 21;
            PhoneUi.Slider(g, left, by, wide, length > 0 ? pos / length : 0, 0xFFFFFFFF, length > 0);
            PhoneUi.Text(g, font, Clock(Mathf.Min(pos, length > 0 ? length : pos)), left, by + 4.5f, PhoneUi.TINY, 0x98FFFFFF);
            PhoneUi.Right(g, font, length > 0 ? "-" + Clock(Mathf.Max(0, length - pos)) : "--:--", left + wide, by + 4.5f, PhoneUi.TINY, 0x98FFFFFF);
            // stop, play or pause, next, each over its key
            float py = by + 22;
            Draw.RoundRect(g, x + 22 - 3.5f, py - 3.5f, 7, 7, 1.2f, PhoneUi.INK);
            PhoneUi.Center(g, font, "←", x + 22, py + 8.5f, PhoneUi.TINY, 0x80FFFFFF);
            PhoneUi.Circle(g, cx, py, 10, PhoneUi.INK);
            if (on) PhoneUi.Pause(g, cx - 3.5f, py - 4.5f, 7, 9, 0xFF101014);
            else PhoneUi.Play(g, cx - 2.75f, py - 5, 8, 10, 0xFF101014);
            PhoneUi.Play(g, x + w - 26, py - 3, 4.5f, 6, PhoneUi.INK);    // next: two arrows and a bar
            PhoneUi.Play(g, x + w - 22, py - 3, 4.5f, 6, PhoneUi.INK);
            Draw.Rect(g, x + w - 17.5f, py - 3, x + w - 16.75f, py + 3, PhoneUi.INK);
            PhoneUi.Center(g, font, "→", x + w - 22, py + 8.5f, PhoneUi.TINY, 0x80FFFFFF);
            // the volume
            float vy = py + 22;
            PhoneUi.Speaker(g, left + 3, vy + 1, false, 0xB4FFFFFF);
            PhoneUi.Slider(g, left + 10, vy, wide - 22, volume / (float)MAX_VOLUME, 0xFFFFFFFF, true);
            PhoneUi.Speaker(g, left + wide - 5.5f, vy + 1, true, 0xB4FFFFFF);
            // where it comes out
            string who = "Speaker: from your phone";
            float ww = PhoneUi.Width(font, who, PhoneUi.TINY + 0.05f) + 13, oy = vy + 8.5f;
            Draw.RoundRect(g, cx - ww / 2, oy, ww, 8.5f, 4.25f, 0x30FFFFFF);
            PhoneUi.Circle(g, cx - ww / 2 + 5, oy + 4.25f, 1.75f, PhoneUi.ORANGE);
            PhoneUi.Text(g, font, who, cx - ww / 2 + 9, oy + 2.25f, PhoneUi.TINY + 0.05f, PhoneUi.INK);
        }

        /// <summary>A song's cover: a record on a purple sleeve, a glint going round it while it plays.</summary>
        static void Record(Gui g, float x, float y, float side, bool on, bool loaded)
        {
            Draw.RoundRect(g, x, y, side, side, 6, loaded ? 0xFF7A3FD0 : 0xFF3A2A58);
            Draw.RoundRect(g, x, y, side, side / 2, 6, 0x18FFFFFF);
            float cx = x + side / 2, cy = y + side / 2, r = side * 0.4f;
            PhoneUi.Circle(g, cx, cy, r, 0xFF0E0E12);
            for (float k = 0.5f; k < 0.95f; k += 0.15f) PhoneUi.Ring(g, cx, cy, r * k, 0.4f, 0x20FFFFFF);
            if (on)
            {
                float a = Phone.ticks * 6 % 360;
                Draw.Arc(g, cx, cy, r * 0.72f, r * 0.42f, a, a + 26, 0x24FFFFFF);
                Draw.Arc(g, cx, cy, r * 0.72f, r * 0.42f, a + 180, a + 206, 0x24FFFFFF);
            }
            PhoneUi.Circle(g, cx, cy, r * 0.34f, loaded ? 0xFFC9A6FF : 0xFF8A78A8);
            PhoneUi.Circle(g, cx, cy, 1.25f, 0xFF0E0E12);
        }
    }

    /// <summary>
    /// Three carols, old enough to be anyone's, played on a music box: each note a few bell-like partials dying away,
    /// the tune an octave down under it, softly. Notes as "name+octave:beats" (C4:1, F#4:0.5), R a rest.
    /// </summary>
    public static class Carols
    {
        const int RATE = 44100;

        public static AudioClip JingleBells() => Make("Jingle Bells", 132, 2,
            "E4:1 E4:1 E4:2 E4:1 E4:1 E4:2 E4:1 G4:1 C4:1.5 D4:0.5 E4:4 F4:1 F4:1 F4:1.5 F4:0.5 F4:1 E4:1 E4:1 E4:0.5 E4:0.5 " +
            "E4:1 D4:1 D4:1 E4:1 D4:2 G4:2 E4:1 E4:1 E4:2 E4:1 E4:1 E4:2 E4:1 G4:1 C4:1.5 D4:0.5 E4:4 " +
            "F4:1 F4:1 F4:1.5 F4:0.5 F4:1 E4:1 E4:1 E4:0.5 E4:0.5 G4:1 G4:1 F4:1 D4:1 C4:4", true);

        public static AudioClip WeWish() => Make("We Wish You a Merry Christmas", 150, 2,
            "D4:1 G4:1 G4:0.5 A4:0.5 G4:0.5 F#4:0.5 E4:1 E4:1 E4:1 A4:1 A4:0.5 B4:0.5 A4:0.5 G4:0.5 F#4:1 D4:1 D4:1 " +
            "B4:1 B4:0.5 C5:0.5 B4:0.5 A4:0.5 G4:1 E4:1 D4:0.5 D4:0.5 E4:1 A4:1 F#4:1 G4:2 R:1", false);

        public static AudioClip DeckTheHalls() => Make("Deck the Halls", 128, 2,
            "G4:1.5 F4:0.5 E4:1 D4:1 C4:1 D4:1 E4:1 C4:1 D4:0.5 E4:0.5 F4:0.5 D4:0.5 E4:1.5 D4:0.5 C4:1 B3:1 C4:2 " +
            "G4:1.5 F4:0.5 E4:1 D4:1 C4:1 D4:1 E4:1 C4:1 D4:0.5 E4:0.5 F4:0.5 D4:0.5 E4:1.5 D4:0.5 C4:1 B3:1 C4:2 " +
            "D4:1.5 E4:0.5 F4:1 D4:1 E4:1.5 F4:0.5 G4:1 D4:1 E4:0.5 F#4:0.5 G4:1 A4:0.5 B4:0.5 C5:1 B4:1 A4:1 G4:2 " +
            "G4:1.5 F4:0.5 E4:1 D4:1 C4:1 D4:1 E4:1 C4:1 A4:0.5 A4:0.5 A4:0.5 A4:0.5 G4:1.5 F4:0.5 E4:1 D4:1 C4:2", false);

        static readonly string[] NAMES = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        static float Freq(string note)
        {
            int octave = note[note.Length - 1] - '0';
            int n = System.Array.IndexOf(NAMES, note.Substring(0, note.Length - 1));
            return 440f * Mathf.Pow(2, (n - 9 + (octave - 4) * 12) / 12f);
        }

        static AudioClip Make(string name, float bpm, int times, string tune, bool bells)
        {
            var notes = new List<(float f, float beats)>();
            foreach (string part in tune.Split(' '))
            {
                if (part.Length == 0) continue;
                string[] nb = part.Split(':');
                notes.Add((nb[0] == "R" ? 0 : Freq(nb[0]), float.Parse(nb[1], System.Globalization.CultureInfo.InvariantCulture)));
            }
            float beat = 60 / bpm, total = 0;
            foreach (var n in notes) total += n.beats;
            int length = Mathf.CeilToInt((total * times * beat + 2.5f) * RATE);
            var data = new float[length];
            float at = 0.15f;
            for (int t = 0; t < times; t++)
            {
                foreach (var n in notes)
                {
                    if (n.f > 0)
                    {
                        Note(data, at, n.f, 2.2f, 0.32f);
                        Note(data, at, n.f / 2, 1.4f, 0.12f);
                    }
                    at += n.beats * beat;
                }
            }
            if (bells)                                              // sleigh bells on every beat
            {
                uint seed = 7;
                for (float b = 0.15f; b < at; b += beat)
                {
                    int i0 = (int)(b * RATE);
                    for (int i = 0; i < RATE / 8 && i0 + i < length; i++)
                    {
                        seed = seed * 1664525 + 1013904223;
                        float noise = (seed >> 8) / (float)(1 << 24) * 2 - 1;
                        float s = i / (float)RATE;
                        data[i0 + i] += noise * Mathf.Sin(2 * Mathf.PI * 6200 * s) * Mathf.Exp(-s * 30) * 0.08f;
                    }
                }
            }
            float peak = 0.001f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < length; i++) data[i] = data[i] / peak * 0.85f;
            var clip = AudioClip.Create(name, length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A music box's note: a tine's partials (out of tune, as a tine's are), quick to start, slow to die.</summary>
        static void Note(float[] data, float start, float f, float seconds, float loud)
        {
            int i0 = (int)(start * RATE), n = (int)(seconds * RATE);
            for (int i = 0; i < n && i0 + i < data.Length; i++)
            {
                float t = i / (float)RATE, attack = Mathf.Min(1, t * 400);
                float w = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 2.6f)
                    + 0.35f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * Mathf.Exp(-t * 5)
                    + 0.18f * Mathf.Sin(2 * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 12);
                data[i0 + i] += w * attack * loud;
            }
        }
    }
}
