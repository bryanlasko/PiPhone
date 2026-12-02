using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// A phone call (the game's PhoneCall). In the game the voice goes through Simple Voice Chat; here the friends talk
    /// in a babble of little notes, what they say written under their faces. While a call is on, the phone shows it
    /// over anything else, locked or not: who, "Calling...", "Incoming call" or how long it has gone on. Ringing:
    /// Enter answers, Backspace declines. On a call: up puts it on speaker, right adds someone (up and down pick,
    /// Enter rings them), down puts the call behind (the clock in the status bar on green; Backspace on the home
    /// screen, or the Phone app, brings it back), Backspace hangs up.
    /// </summary>
    public static class PhoneCall
    {
        public const int NONE = 0, CALLING = 1, RINGING = 2, ACTIVE = 3;

        public sealed class Person
        {
            public readonly Contact who;
            public bool joined;
            public Person(Contact who, bool joined) { this.who = who; this.joined = joined; }
        }

        public static int state = NONE;
        public static Contact from;
        public static readonly List<Person> people = new List<Person>();
        public static bool speaker, adding, behind;
        public static int addRow;
        static float since, ringStarted, nextLine;
        static string caption = "";
        static Contact captionBy;
        static float captionAt;
        static readonly List<float> syllables = new List<float>();     // when the next babble notes play
        static float pitch = 1;

        public static bool OnCall => state != NONE;
        public static bool Showing => state == RINGING || (OnCall && !behind);
        public static bool InBackground => OnCall && !Showing;

        // ---- what happens ----

        /// <summary>Someone rings you.</summary>
        public static void Incoming(Contact c)
        {
            state = RINGING;
            from = c;
            people.Clear();
            people.Add(new Person(c, true));
            ringStarted = Time.realtimeSinceStartup;
            behind = adding = speaker = false;
        }

        /// <summary>You ring someone: they pick up after a few rings.</summary>
        public static void Call(Contact c)
        {
            state = CALLING;
            from = c;
            people.Clear();
            people.Add(new Person(c, false));
            ringStarted = Time.realtimeSinceStartup;
            behind = adding = speaker = false;
            Phone.Click();
            Friends.After(Random.Range(3f, 6.5f), () => Join(c));
        }

        static void Join(Contact c)
        {
            Person p = people.Find(x => x.who == c);
            if (p == null || state == NONE || state == RINGING) return;
            p.joined = true;
            if (state == CALLING)
            {
                state = ACTIVE;
                since = Time.realtimeSinceStartup;
                nextLine = since + 0.8f;
            }
            Say(c, people.Count > 1 ? "hey everyone!" : c.name == "Nick" ? "sup" : "hello?");
        }

        static void Answer()
        {
            state = ACTIVE;
            since = Time.realtimeSinceStartup;
            nextLine = since + 0.6f;
            Phone.Click();
            Say(from, "hey!! it's " + from.name);
        }

        public static void HangUp()
        {
            if (state == RINGING)
            {
                Contact c = from;                                   // turned down, they text instead
                Friends.After(Random.Range(4f, 9f), () => PhoneTexts.Receive(c, "call me back when you can"));
            }
            state = NONE;
            people.Clear();
            adding = behind = false;
            syllables.Clear();
            caption = "";
            Phone.Click();
        }

        static void Add(Contact c)
        {
            people.Add(new Person(c, false));
            Phone.Click();
            Friends.After(Random.Range(3f, 6f), () => Join(c));
        }

        /// <summary>Who the Phone app can ring: everyone on now.</summary>
        public static List<Thread> Callable() => PhoneTexts.List(true).FindAll(t => t.who.online);

        /// <summary>Who can be added: those on now, not on this call already.</summary>
        public static List<Thread> Addable() => Callable().FindAll(t => people.TrueForAll(p => p.who != t.who));

        /// <summary>Someone on the call says something: written under them, and babbled.</summary>
        static void Say(Contact c, string s)
        {
            caption = s;
            captionBy = c;
            captionAt = Time.realtimeSinceStartup;
            pitch = 0.8f + (c.color >> 3 & 0xF) / 30f;
            syllables.Clear();
            float t = Time.realtimeSinceStartup + 0.05f;
            foreach (string word in s.Split(' '))
            {
                int n = Mathf.Clamp(word.Length / 3 + 1, 1, 3);
                for (int i = 0; i < n; i++)
                {
                    syllables.Add(t);
                    t += Random.Range(0.08f, 0.13f);
                }
                t += 0.07f;
            }
        }

        // ---- each tick ----

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            int ticks = Phone.ticks;
            if (state == RINGING)
            {
                if (ticks % 20 < 8 && ticks % 4 == 0) Sfx.Play(Sfx.Pling, ticks % 8 == 0 ? 1.4f : 1.2f, 0.7f);
                if (now - ringStarted > 25) HangUp();               // nobody answered
            }
            else if (state == CALLING && ticks % 40 == 0)
            {
                Sfx.Play(Sfx.Bell, 0.7f, 0.25f);
            }
            if (state == ACTIVE && now > nextLine && syllables.Count == 0)
            {
                var on = people.FindAll(p => p.joined);
                if (on.Count > 0)
                {
                    Contact c = on[Random.Range(0, on.Count)].who;
                    Say(c, c.Say());
                }
                nextLine = now + Random.Range(4f, 8f);
            }
            while (syllables.Count > 0 && now >= syllables[0])
            {
                syllables.RemoveAt(0);
                float volume = (speaker ? 0.55f : 0.22f) * (Phone.away ? 0.6f : 1);
                Sfx.Play(Sfx.Voice, pitch * Random.Range(0.85f, 1.2f), volume);
            }
        }

        /// <summary>The phone's keys on a call.</summary>
        public static void Key(int dx, int dy, bool enter, bool back)
        {
            if (adding)
            {
                var list = Addable();
                if (back) adding = false;
                else if (dy != 0 && list.Count > 0) addRow = Phone.Mod(addRow + dy, list.Count);
                else if (enter && list.Count > 0)
                {
                    Add(list[Mathf.Min(addRow, list.Count - 1)].who);
                    adding = false;
                }
                Phone.Click();
                return;
            }
            if (state == RINGING)
            {
                if (enter) Answer();
                else if (back) HangUp();
                return;
            }
            if (back) HangUp();
            else if (dy < 0 && state == ACTIVE)
            {
                speaker = !speaker;
                Phone.Click();
            }
            else if (dy > 0)
            {
                behind = true;
                Phone.Click();
            }
            else if (dx > 0)
            {
                adding = true;
                addRow = 0;
                Phone.Click();
            }
        }

        static string Duration()
        {
            long s = (long)Mathf.Max(0, Time.realtimeSinceStartup - since);
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        /// <summary>Who the call is with, for its title: one name, or "Holly and 2 others".</summary>
        public static string WithWhom()
        {
            var on = people.FindAll(p => p.joined);
            var shown = on.Count == 0 ? people : on;
            if (state == RINGING || shown.Count == 0) return from?.name ?? "";
            return shown[0].who.name + (shown.Count > 1 ? " and " + (shown.Count - 1) + (shown.Count == 2 ? " other" : " others") : "");
        }

        // ---- on the phone ----

        public static void Render(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            bool ringing = state == RINGING;
            g.FillGradient(x0, PhoneHud.SY0, x0 + w, PhoneHud.SY1, ringing ? 0xFF143A2A : 0xFF1B2C3E, 0xFF06090D);
            if (adding)
            {
                AddList(g, font, x0, y0, w, h);
                return;
            }
            int mid = x0 + w / 2;
            if (!ringing) Center(g, font, "↓ Use your phone", mid, y0 + 4, 0.55f, 0xFF9AA0A8);
            float pulse = state == ACTIVE ? 0 : 0.5f + 0.5f * Mathf.Sin(Phone.ticks * 0.3f);
            var faces = new List<Person>();
            if (ringing) faces.Add(new Person(from, true));
            else for (int i = 0; i < Mathf.Min(4, people.Count); i++) faces.Add(people[i]);
            int face = faces.Count <= 1 ? 34 : faces.Count == 2 ? 24 : 18, gap = 3;
            int rowW = faces.Count * face + (faces.Count - 1) * gap, fx = mid - rowW / 2, fy = y0 + 18;
            if (pulse > 0)
            {
                int r = Draw.R(3 + pulse * 3);
                Draw.RoundRect(g, fx - r, fy - r, rowW + 2 * r, face + 2 * r, face / 2f + r, (uint)Draw.R(0x70 * (1 - pulse)) << 24 | 0x34C759);
            }
            for (int i = 0; i < faces.Count; i++)
            {
                int x = fx + i * (face + gap);
                bool talking = state == ACTIVE && syllables.Count > 0 && faces[i].who == captionBy;
                if (talking) PhoneUi.Ring(g, x + face / 2f, fy + face / 2f, face / 2f + 1.5f, 1, 0xFF34C759);
                PhoneUi.Face(g, font, faces[i].who, x, fy, face, null, 0);
                if (!faces[i].joined) g.Fill(x, fy + face - 4, x + face, fy + face, 0xA0000000);
            }
            Center(g, font, WithWhom(), mid, fy + face + 7, 1.0f, 0xFFFFFFFF);
            string status = state == CALLING ? "Calling..." : ringing ? "Incoming call" : Duration() + (speaker ? "  ·  Speaker" : "");
            Center(g, font, status, mid, fy + face + 18, 0.7f, speaker && !ringing ? 0xFF7FE08A : 0xFFBBBBBB);
            int ringingOthers = people.FindAll(p => !p.joined).Count;
            if (state == ACTIVE && ringingOthers > 0) Center(g, font, "Ringing " + ringingOthers + " more…", mid, fy + face + 26, 0.6f, 0xFF999999);
            int by = y0 + h - 24;
            // what they say, written as it's said
            float age = Time.realtimeSinceStartup - captionAt;
            if (state == ACTIVE && caption.Length > 0 && age < 4.5f)
            {
                int a = Draw.R(255 * Mathf.Clamp01((4.5f - age) / 0.6f));
                float cy = fy + face + 36;
                string who = people.Count > 1 && captionBy != null ? captionBy.name + ": " : "";
                PhoneUi.Wrap(g, font, "“" + who + caption + "”", mid, cy, 0.6f, PhoneUi.Alpha(0xFFE8E8EC, a), w - 14);
            }
            if (ringing)
            {
                Button(g, font, mid - 22, by, 0xFFE0392F, "⌫");
                Button(g, font, mid + 22, by, 0xFF34C759, "⏎");
            }
            else
            {
                if (state == ACTIVE)
                {
                    Button(g, font, mid - 26, by, speaker ? 0xFFF2F2F2 : 0xFF4A4A55, "↑");
                    Center(g, font, "Speaker", mid - 26, by + 11, 0.5f, 0xFFAAAAAA);
                }
                Button(g, font, mid, by, 0xFFE0392F, "⌫");
                Button(g, font, mid + 26, by, 0xFF4A4A55, "→");
                Center(g, font, "Add", mid + 26, by + 11, 0.5f, 0xFFAAAAAA);
            }
        }

        static void AddList(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            Center(g, font, "Add to the call", x0 + w / 2f, y0 + 4, 0.9f, 0xFFFFFFFF);
            var list = Addable();
            if (list.Count == 0)
            {
                Center(g, font, "Nobody else is on", x0 + w / 2f, y0 + h / 2f, 0.7f, 0xFFAAAAAA);
                return;
            }
            int row = 12, top = y0 + 14, rows = (h - 16) / row, sel = Mathf.Min(addRow, list.Count - 1);
            int first = Mathf.Max(0, Mathf.Min(sel - rows / 2, list.Count - rows));
            for (int i = first; i < Mathf.Min(list.Count, first + rows); i++)
            {
                int y = top + (i - first) * row;
                if (i == sel) PhoneUi.Picked(g, x0 + 2, y - 1, w - 4, row);
                PhoneUi.Face(g, font, list[i].who, x0 + 4, y + 1, 8, null, 0);
                PhoneUi.Text(g, font, list[i].who.name, x0 + 15, y + 2, 0.6f, 0xFFFFFFFF, w - 18);
            }
        }

        static void Button(Gui g, PhoneFont font, int cx, int cy, uint color, string key)
        {
            PhoneUi.Circle(g, cx, cy, 9, color);
            Center(g, font, key, cx, cy - 3.5f, 0.85f, (color & 0xFFFFFF) == 0xF2F2F2 ? 0xFF202020 : 0xFFFFFFFF);
        }

        static void Center(Gui g, PhoneFont font, string s, float x, float y, float size, uint color)
        {
            g.Push();
            g.Translate(x, y);
            g.Scale(size, size);
            g.DrawCenteredString(font, font.SubstrByWidth(s, (int)(86 / size)), 0, 0, color);
            g.Pop();
        }

        /// <summary>With the phone away: a banner at the top of your view (the game draws it on Minecraft's screen).</summary>
        public static string BannerLine()
        {
            if (!OnCall) return null;
            string line = state == RINGING ? "Incoming call…" : state == CALLING ? "Calling…" : Duration() + (speaker ? " · Speaker" : "");
            return WithWhom() + "   " + line;
        }
    }
}
