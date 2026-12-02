using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The lock screen (the game's PhoneLock): wallpaper, a padlock, the day and the big time. Up starts Face ID: the
    /// face pulses while it looks, turns to a green tick with a chime, the padlock opens, then the lock screen slides up
    /// and fades as the home screen zooms in under it. Putting the phone away locks it.
    /// </summary>
    public static class PhoneLock
    {
        public const int RAISE = 5, SCAN = 15, FACE = 25, UNLOCK = 9;
        public const float GONE = 0.45f;
        public static bool locked = true;
        public static int face, unlocking;

        public static void Tick(bool away)
        {
            if (away)
            {
                locked = true;
                face = unlocking = 0;
                return;
            }
            if (face > 0)
            {
                face++;
                if (face == SCAN) Sfx.Play(Sfx.Chime, 1.6f, 0.5f);
                if (face > FACE)
                {
                    face = 0;
                    locked = false;
                    PhoneDiscord.Seen();                    // unlocking: what came in is seen
                    unlocking = 1;
                }
            }
            else if (unlocking > 0 && ++unlocking > UNLOCK)
            {
                unlocking = 0;
            }
        }

        /// <summary>Up, locked: Face ID (it's always your phone here).</summary>
        public static void FaceId()
        {
            if (locked && face == 0)
            {
                face = 1;
                Phone.Click();
            }
        }

        /// <summary>How far the phone is brought up to your face for Face ID (0 resting, 1 in front of your face).</summary>
        public static float Raise(float partial)
        {
            if (face == 0) return 0;
            float f = face - 1 + partial, t = f < RAISE ? f / RAISE : f > FACE - RAISE ? (FACE - f) / RAISE : 1;
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        public static bool Showing => locked || unlocking > 0;

        public static float Slide(float partial) => unlocking == 0 ? (locked ? 0 : 1) : Mathf.Clamp01((unlocking - 1 + partial) / UNLOCK);

        static uint Alpha(uint color, float a) => (uint)Mathf.RoundToInt((color >> 24) * a) << 24 | color & 0xFFFFFF;

        public static void Render(Gui g, PhoneFont font, float partial)
        {
            float gone = Mathf.Min(1, Slide(partial) / GONE), ease = gone * gone;
            float a = 1 - gone;
            if (a <= 0.02f) return;
            int dy = -Mathf.RoundToInt(ease * 60);
            int top = PhoneHud.TOP, mid = PhoneHud.W / 2;
            g.Fill(PhoneHud.SX0, PhoneHud.SY0, PhoneHud.SX1, PhoneHud.SY1, Alpha(0x30000000, a));
            float f = face == 0 ? 0 : face - 1 + partial;
            int y = top + 4 + dy;
            bool open = f >= SCAN || !locked;
            if (face > 0 && f < SCAN) FaceGlyph(g, mid, y + 5, f, a);
            else if (face > 0) TickGlyph(g, mid, y + 5, a);
            else Padlock(g, mid, y + 2, open, a);
            long day = World.dayTime;
            string date = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" }[(int)Phone.Mod(day / 24000, 7L)]
                + ", Day " + (day / 24000 + 1);
            if (y + 16 > top) Text(g, font, date, mid, y + 16, 0.8f, Alpha(0xFFF2F4F8, a));
            if (y + 29 > top) Clock(g, font, PhoneHud.ClockTime(day), mid, y + 29, Alpha(0xFFFFFFFF, a));
            string[] text = PhoneTexts.NewestUnread(), note = text ?? PhoneDiscord.Newest();   // texts first
            if (note != null && y + 70 > top)                       // a notification: an unread text, or a Discord message
            {
                int nx0 = PhoneHud.SX0 + 5, nx1 = PhoneHud.SX1 - 5, ny = y + 70;
                Draw.RoundRect(g, nx0, ny, nx1 - nx0, 23, 5, Alpha(0xC0282A32, a));
                Draw.RoundRect(g, nx0 + 3, ny + 3, 5, 5, 1.5f, Alpha(text != null ? 0xFF2FA84F : 0xFF5B63E8, a));
                string from = text != null ? "MESSAGES" : "DISCORD · #general";
                Small(g, font, from + (note[2] == "1" ? "" : " · " + note[2] + " new"), nx0 + 10, ny + 4, Alpha(0xFFAAAAAA, a), 0.6f, nx1 - nx0 - 12);
                Small(g, font, note[0], nx0 + 3, ny + 10, Alpha(0xFFFFFFFF, a), 0.7f, nx1 - nx0 - 6);
                Small(g, font, note[1], nx0 + 3, ny + 16, Alpha(0xFFDDDDDD, a), 0.7f, nx1 - nx0 - 6);
            }
        }

        static void Small(Gui g, PhoneFont font, string s, float x, float y, uint color, float size, float width)
        {
            if ((color >> 24) < 6) return;
            g.Push();
            g.Translate(x, y);
            g.Scale(size, size);
            g.DrawString(font, font.SubstrByWidth(s, (int)(width / size)), 0, 0, color, false);
            g.Pop();
        }

        static void FaceGlyph(Gui g, int cx, int cy, float f, float a)
        {
            float pulse = 1 + 0.12f * Mathf.Sin(f * 1.1f);
            uint c = Alpha(0xFFFFFFFF, a);
            g.Push();
            g.Translate(cx, cy);
            g.Scale(pulse, pulse);
            int r = 7, l = 3;
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sy in new[] { -1, 1 })
                {
                    int x = sx < 0 ? -r : r - 1, y = sy < 0 ? -r : r - 1;
                    g.Fill(x, y, x + (sx < 0 ? l : -l + 1), y + 1, c);
                    g.Fill(x, y, x + 1, y + (sy < 0 ? l : -l + 1), c);
                }
            }
            g.Fill(-3, -3, -2, -1, c);
            g.Fill(2, -3, 3, -1, c);
            g.Fill(0, -2, 1, 1, c);
            g.Fill(-1, 0, 0, 1, c);
            g.Fill(-3, 3, 3, 4, c);
            g.Fill(-4, 2, -3, 3, c);
            g.Fill(3, 2, 4, 3, c);
            int scan = Mathf.RoundToInt(-r + (f % 6) / 6f * (2 * r));
            g.Fill(-r + 1, scan, r - 1, scan + 1, Alpha(0x8040E0FF, a));
            g.Pop();
        }

        static void TickGlyph(Gui g, int cx, int cy, float a)
        {
            uint c = Alpha(0xFF34C759, a);
            Draw.Arc(g, cx + 0.5f, cy + 0.5f, 7, 1, 0, 360, c);
            Draw.Line(g, cx - 3, cy + 0.5f, cx - 0.5f, cy + 3, 1.25f, c);
            Draw.Line(g, cx - 0.5f, cy + 3, cx + 4, cy - 2.5f, 1.25f, c);
        }

        static void Padlock(Gui g, int cx, int y, bool open, float a)
        {
            uint c = Alpha(0xFFFFFFFF, a);
            float sy = open ? y + 0.5f : y + 2.5f, r = 2.6f;
            Draw.Arc(g, cx, sy, r, 1.1f, 180, 360, c);
            Draw.Line(g, cx - r, sy, cx - r, y + 5, 1.1f, c);
            Draw.Line(g, cx + r, sy, cx + r, open ? sy + 1.5f : y + 5, 1.1f, c);
            Draw.RoundRect(g, cx - 4.25f, y + 4.5f, 8.5f, 6.5f, 1.6f, c);
            Draw.RoundRect(g, cx - 0.9f, y + 6.75f, 1.8f, 1.8f, 0.9f, Alpha(0xFF303030, a));
        }

        /// <summary>The big time: one size for every time, every digit in a cell as wide as the widest (the game's ClockLayout).</summary>
        static void Clock(Gui g, PhoneFont font, string time, float x, float y, uint color)
        {
            if ((color >> 24) < 6) return;
            int digit = 0;
            for (char c = '0'; c <= '9'; c++) digit = Mathf.Max(digit, font.Width(c.ToString()));
            int Cell(char c) => c >= '0' && c <= '9' ? digit : font.Width(c.ToString());
            int Width(string s)
            {
                int w = 0;
                foreach (char c in s) w += Cell(c);
                return w;
            }
            float size = Mathf.Min(3.4f, (PhoneHud.SX1 - PhoneHud.SX0 - 16) / (float)Width("88:88"));
            g.Push();
            g.Translate(x, y);
            g.Scale(size, size);
            int left = -Width(time) / 2;
            for (int i = 0; i < time.Length; i++)
            {
                string c = time.Substring(i, 1);
                int cell = Cell(time[i]);
                g.DrawString(font, c, left + (cell - font.Width(c)) / 2, 0, color, true);
                left += cell;
            }
            g.Pop();
        }

        static void Text(Gui g, PhoneFont font, string s, float x, float y, float size, uint color)
        {
            if ((color >> 24) < 6) return;
            g.Push();
            g.Translate(x, y);
            g.Scale(size, size);
            g.DrawCenteredString(font, s, 0, 0, color);
            g.Pop();
        }
    }
}
