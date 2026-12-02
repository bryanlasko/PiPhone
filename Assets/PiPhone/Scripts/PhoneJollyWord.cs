using System;
using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Jolly Word, the phone's daily word game (the game's JollyWord and PhoneJollyWord): the day's five-letter word in
    /// six tries, green, yellow and grey. The same word as in Minecraft on the same day: the same list (jolly_words.txt),
    /// shuffled with Java's own Random and seed, one a day from 2026-11-23, New York's date. Typing: opening the app or
    /// Enter starts it; letters type, Backspace takes one back (with nothing typed it leaves the app), Enter guesses, Esc
    /// stops typing. The leaderboards need the server, so here they say so, as the game does offline.
    /// </summary>
    public static class PhoneJollyWord
    {
        public const int LETTERS = 5, TRIES = 6;
        static readonly DateTime FIRST = new DateTime(2026, 11, 23);
        const long SEED = 1225;
        const string NYT = "https://www.nytimes.com/games/wordle/index.html";
        const uint GREEN = 0xFF5E9E58, YELLOW = 0xFFC2A53E, GREY = 0xFF3C3F45;
        static readonly string[] KEYS = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        const long FLIP_MS = 140;

        enum Mark { GREEN, YELLOW, GREY }

        static List<string> answers;
        static DateTime? day;
        static readonly List<string> guesses = new List<string>();
        public static string typing = "";
        static int played, won, streak, best;
        static DateTime? lastWon;
        static string note = "";
        static long noteUntil, guessedAt;
        static bool loaded;
        public static int view;                                     // 0 the game, 1 today's board, 2 all time
        public static bool typingNow;                               // PhoneWordScreen is open
        static bool erasing;

        // ---- the day's word ----

        static DateTime Today()
        {
            TimeZoneInfo ny = null;
            foreach (string id in new[] { "America/New_York", "Eastern Standard Time" })
            {
                try { ny = TimeZoneInfo.FindSystemTimeZoneById(id); break; } catch (Exception) { }
            }
            DateTime now = ny != null ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ny) : DateTime.Now;
            return now.Date;
        }

        static long Number(DateTime d) => (long)(d - FIRST).TotalDays + 1;

        static string Word(DateTime d)
        {
            var a = Answers();
            return a[(int)Phone.Mod((long)(d - FIRST).TotalDays, a.Count)];
        }

        static List<string> Answers()
        {
            if (answers != null) return answers;
            var list = new List<string>();
            var text = Resources.Load<TextAsset>("PiPhone/jolly_words");
            foreach (string raw in text.text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0 && !line.StartsWith("#")) list.Add(line);
            }
            var r = new JavaRandom(SEED);                           // Collections.shuffle(list, new Random(SEED))
            for (int i = list.Count; i > 1; i--)
            {
                int j = r.NextInt(i);
                (list[i - 1], list[j]) = (list[j], list[i - 1]);
            }
            return answers = list;
        }

        static bool Valid(string guess)
        {
            if (guess == null || guess.Length != LETTERS) return false;
            foreach (char c in guess) if ((c < 'a' || c > 'z') && (c < 'A' || c > 'Z')) return false;
            return true;
        }

        static Mark[] Score(string guess, string answer)
        {
            string g = guess.ToLowerInvariant(), a = answer.ToLowerInvariant();
            var marks = new Mark?[LETTERS];
            var left = new int[26];
            for (int i = 0; i < LETTERS; i++)
            {
                if (g[i] == a[i]) marks[i] = Mark.GREEN;
                else left[a[i] - 'a']++;
            }
            var result = new Mark[LETTERS];
            for (int i = 0; i < LETTERS; i++)
            {
                if (marks[i] != null) { result[i] = Mark.GREEN; continue; }
                int c = g[i] - 'a';
                if (left[c] > 0) { left[c]--; result[i] = Mark.YELLOW; }
                else result[i] = Mark.GREY;
            }
            return result;
        }

        // ---- the app ----

        static long Now => (long)(Time.realtimeSinceStartupAsDouble * 1000);

        public static void Opened()
        {
            Load();
            Refresh();
            view = 0;
            if (!Over()) typingNow = true;
        }

        public static void Enter()
        {
            Refresh();
            if (view != 0)
            {
                view = 0;
                Phone.Click();
            }
            else if (Over())
            {
                Say(Won() ? "Come back tomorrow!" : "New word tomorrow", 1500);
            }
            else
            {
                typingNow = true;
            }
        }

        public static void Move(int dx, int dy)
        {
            if (dx > 0)
            {
                Application.OpenURL(NYT);                           // the NYT's own Wordle, in the browser
            }
            else if (dy != 0)
            {
                view = Phone.Mod(view + (dy > 0 ? 1 : -1), 3);
                Phone.Click();
            }
        }

        public static bool Back()
        {
            if (view == 0) return false;
            view = 0;
            return true;
        }

        static void Refresh()
        {
            Load();
            DateTime today = Today();
            if (day != today)
            {
                day = today;
                guesses.Clear();
                typing = "";
                Save();
            }
        }

        static string Answer() => Word(day ?? Today());
        static bool Won() => guesses.Count > 0 && guesses[guesses.Count - 1] == Answer();
        public static bool Over() => Won() || guesses.Count >= TRIES;

        public static string Title()
        {
            if (view != 0) return view == 1 ? "Today's best" : "All time";
            return "Jolly Word #" + Number(day ?? Today());
        }

        // ---- typing (the game's PhoneWordScreen) ----

        /// <summary>Keys while typing: true if the typing took them.</summary>
        public static void TypeKeys(string chars, bool backspace, bool backspaceHeld, bool enter, bool escape)
        {
            if (!typingNow) return;
            if (Phone.open != App.WORD || Over() || Phone.away)
            {
                typingNow = false;
                return;
            }
            foreach (char c in chars)
            {
                if (c == '\b' || c == '\n' || c == '\r') continue;
                Letter(c);
            }
            if (backspace)
            {
                if (typing.Length > 0)
                {
                    typing = typing.Substring(0, typing.Length - 1);
                    Phone.Click();
                    erasing = true;
                }
                else if (!erasing)
                {
                    typingNow = false;                              // nothing typed: the phone's back, out of the app
                    Phone.open = null;
                    Phone.Click();
                }
            }
            if (!backspaceHeld) erasing = false;
            if (enter && Guess()) typingNow = false;
            if (escape) typingNow = false;
        }

        static void Letter(char c)
        {
            if (Over() || typing.Length >= LETTERS || !char.IsLetter(c) || c > 'z') return;
            typing += char.ToLowerInvariant(c);
            Phone.Click();
        }

        static bool Guess()
        {
            Refresh();
            if (Over()) return true;
            if (!Valid(typing))
            {
                Say("Not enough letters", 1200);
                return false;
            }
            guesses.Add(typing);
            typing = "";
            guessedAt = Now;
            if (Won())
            {
                played++;
                won++;
                streak = lastWon == day.Value.AddDays(-1) ? streak + 1 : 1;
                best = Math.Max(best, streak);
                lastWon = day;
                string[] cheers = { "Christmas miracle!", "Magnificent!", "Splendid!", "Jolly good!", "Phew!", "Just in time!" };
                Say(cheers[guesses.Count - 1], 4000);
                Sfx.Play(Sfx.LevelUp, 1.4f, 0.5f);
            }
            else if (Over())
            {
                played++;
                streak = 0;
                Say("It was " + Answer().ToUpperInvariant(), 6000);
                Sfx.Play(Sfx.Bass, 0.6f, 0.6f);
            }
            Save();
            return Over();
        }

        static void Say(string text, long ms)
        {
            note = text;
            noteUntil = Now + ms + FLIP_MS * LETTERS;
        }

        // ---- drawing ----

        public static void Render(Gui g, PhoneFont font, int x, int y, int w, int h)
        {
            Refresh();
            if (view != 0)
            {
                Small(g, font, "Needs a server with the games mod", x + w / 2f, y + 30, 0xFFAAAAAA);
                return;
            }
            string answer = Answer();
            long now = Now;
            float tile = 14, gap = 2, x0 = x + (w - (LETTERS * tile + (LETTERS - 1) * gap)) / 2f, y0 = y + 3;
            for (int r = 0; r < TRIES; r++)
            {
                string word = r < guesses.Count ? guesses[r] : r == guesses.Count ? typing : "";
                Mark[] marks = r < guesses.Count ? Score(word, answer) : null;
                bool last = r == guesses.Count - 1;
                for (int i = 0; i < LETTERS; i++)
                {
                    float tx = x0 + i * (tile + gap), ty = y0 + r * (tile + gap);
                    char c = i < word.Length ? word[i] : '\0';
                    bool shown = marks != null && (!last || now - guessedAt >= i * FLIP_MS);
                    if (shown)
                    {
                        Draw.RoundRect(g, tx, ty, tile, tile, 1.5f, Color(marks[i]));
                    }
                    else
                    {
                        Draw.RoundRect(g, tx, ty, tile, tile, 1.5f, c != '\0' ? 0xFF8E9096 : 0xFF3A3A3C);
                        Draw.RoundRect(g, tx + 0.75f, ty + 0.75f, tile - 1.5f, tile - 1.5f, 1, 0xFF121213);
                    }
                    if (c != '\0')
                    {
                        g.DrawCenteredString(font, char.ToUpperInvariant(c).ToString(), Mathf.RoundToInt(tx + tile / 2), Mathf.RoundToInt(ty + 3), 0xFFFFFFFF);
                    }
                }
            }
            float line = y0 + TRIES * (tile + gap) + 2;
            string text = now < noteUntil ? note
                : Won() ? "Solved in " + guesses.Count + "!  ↓ Scores"
                : Over() ? "It was " + answer.ToUpperInvariant() + "  ↓ Scores"
                : typingNow ? "Type a word, Enter to guess"
                : "Enter to play, ↓ scores";
            Small(g, font, text, x + w / 2f, line, Won() ? 0xFF9BE08F : 0xFFDDDDDD);
            var seen = new Mark?[26];
            foreach (string gs in guesses)
            {
                Mark[] m = Score(gs, answer);
                for (int i = 0; i < LETTERS; i++)
                {
                    int c = gs[i] - 'a';
                    if (seen[c] == null || (int)m[i] < (int)seen[c]) seen[c] = m[i];
                }
            }
            if (guesses.Count > 0 && now - guessedAt < FLIP_MS * LETTERS)
            {
                string lastGuess = guesses[guesses.Count - 1];
                var before = new Mark?[26];
                for (int k = 0; k < guesses.Count - 1; k++)
                {
                    Mark[] m = Score(guesses[k], answer);
                    for (int i = 0; i < LETTERS; i++)
                    {
                        int c = guesses[k][i] - 'a';
                        if (before[c] == null || (int)m[i] < (int)before[c]) before[c] = m[i];
                    }
                }
                foreach (char c in lastGuess) seen[c - 'a'] = before[c - 'a'];
            }
            float key = 7.9f, kgap = 1, kh = 9, ky = line + 8;
            for (int r = 0; r < KEYS.Length; r++)
            {
                string row = KEYS[r];
                float rw = row.Length * key + (row.Length - 1) * kgap, kx = x + (w - rw) / 2f;
                for (int i = 0; i < row.Length; i++)
                {
                    char c = row[i];
                    Mark? m = seen[c - 'a'];
                    float px = kx + i * (key + kgap), py = ky + r * (kh + kgap);
                    Draw.RoundRect(g, px, py, key, kh, 1.5f, m == null ? 0xFF6E7076 : m == Mark.GREY ? 0xFF2A2A2C : Color(m.Value));
                    Small(g, font, char.ToUpperInvariant(c).ToString(), px + key / 2, py + 2.2f, m == Mark.GREY ? 0xFF8A8E96 : 0xFFFFFFFF, 0.6f);
                }
            }
        }

        static uint Color(Mark m) => m == Mark.GREEN ? GREEN : m == Mark.YELLOW ? YELLOW : GREY;

        static void Small(Gui g, PhoneFont font, string text, float cx, float y, uint color)
        {
            float room = (PhoneHud.SX1 - PhoneHud.SX0 - 4) / (float)Math.Max(1, font.Width(text));
            Small(g, font, text, cx, y, color, Math.Min(0.75f, room));
        }

        static void Small(Gui g, PhoneFont font, string text, float cx, float y, uint color, float size)
        {
            g.Push();
            g.Translate(cx, y);
            g.Scale(size, size);
            g.DrawCenteredString(font, text, 0, 0, color);
            g.Pop();
        }

        // ---- saving ----

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            string d = PlayerPrefs.GetString("jw.day", "");
            if (DateTime.TryParse(d, out DateTime parsed)) day = parsed.Date;
            foreach (string gs in PlayerPrefs.GetString("jw.guesses", "").Split(','))
            {
                if (Valid(gs) && guesses.Count < TRIES) guesses.Add(gs.ToLowerInvariant());
            }
            played = PlayerPrefs.GetInt("jw.played", 0);
            won = PlayerPrefs.GetInt("jw.won", 0);
            streak = PlayerPrefs.GetInt("jw.streak", 0);
            best = PlayerPrefs.GetInt("jw.best", 0);
            if (DateTime.TryParse(PlayerPrefs.GetString("jw.lastWon", ""), out DateTime lw)) lastWon = lw.Date;
        }

        static void Save()
        {
            PlayerPrefs.SetString("jw.day", day?.ToString("yyyy-MM-dd") ?? "");
            PlayerPrefs.SetString("jw.guesses", string.Join(",", guesses));
            PlayerPrefs.SetInt("jw.played", played);
            PlayerPrefs.SetInt("jw.won", won);
            PlayerPrefs.SetInt("jw.streak", streak);
            PlayerPrefs.SetInt("jw.best", best);
            PlayerPrefs.SetString("jw.lastWon", lastWon?.ToString("yyyy-MM-dd") ?? "");
            PlayerPrefs.Save();
        }
    }

    /// <summary>java.util.Random, so a list shuffled with the game's seed comes out in the game's order.</summary>
    public sealed class JavaRandom
    {
        const long MULTIPLIER = 0x5DEECE66DL, ADDEND = 0xBL, MASK = (1L << 48) - 1;
        long seed;

        public JavaRandom(long seed) => this.seed = (seed ^ MULTIPLIER) & MASK;

        int Next(int bits)
        {
            seed = (seed * MULTIPLIER + ADDEND) & MASK;
            return (int)((ulong)seed >> (48 - bits));
        }

        public int NextInt(int bound)
        {
            if ((bound & -bound) == bound) return (int)((bound * (long)Next(31)) >> 31);
            int bits, val;
            do
            {
                bits = Next(31);
                val = bits % bound;
            } while (bits - val + (bound - 1) < 0);
            return val;
        }

        public float NextFloat() => Next(24) / (float)(1 << 24);
    }
}
