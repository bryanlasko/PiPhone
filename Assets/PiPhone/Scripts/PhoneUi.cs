using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The shapes the phone draws with (the game's PhoneHud.rect, roundRect, line and arc): everything to a quarter of a
    /// phone pixel, in rows of rectangles, exactly as the game builds them.
    /// </summary>
    public static class Draw
    {
        public static void Rect(Gui g, float x0, float y0, float x1, float y1, uint color)
        {
            g.Push();
            g.Scale(0.25f, 0.25f);
            g.Fill(Mathf.Round(x0 * 4), Mathf.Round(y0 * 4), Mathf.Round(x1 * 4), Mathf.Round(y1 * 4), color);
            g.Pop();
        }

        public static void RoundRect(Gui g, float x, float y, float w, float h, float r, uint color)
        {
            g.Push();
            g.Scale(0.25f, 0.25f);
            int x0 = R(x * 4), y0 = R(y * 4), x1 = R((x + w) * 4), y1 = R((y + h) * 4);
            int rr = Mathf.Max(0, Mathf.Min(R(r * 4), Mathf.Min((x1 - x0) / 2, (y1 - y0) / 2)));
            for (int i = 0; i < rr; i++)
            {
                float dy = rr - i - 0.5f;
                int inset = rr - (int)System.Math.Round(Mathf.Sqrt(rr * rr - dy * dy), System.MidpointRounding.AwayFromZero);
                g.Fill(x0 + inset, y0 + i, x1 - inset, y0 + i + 1, color);
                g.Fill(x0 + inset, y1 - i - 1, x1 - inset, y1 - i, color);
            }
            g.Fill(x0, y0 + rr, x1, y1 - rr, color);
            g.Pop();
        }

        public static void Line(Gui g, float x0, float y0, float x1, float y1, float thick, uint color)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) * 4));
            g.Push();
            g.Scale(0.25f, 0.25f);
            int t = Mathf.Max(1, R(thick * 4));
            int lastX = int.MinValue, lastY = 0;
            for (int i = 0; i <= n; i++)
            {
                int x = R((x0 + (x1 - x0) * i / n) * 4 - t / 2f), y = R((y0 + (y1 - y0) * i / n) * 4 - t / 2f);
                if (x != lastX || y != lastY)
                {
                    g.Fill(x, y, x + t, y + t, color);
                    lastX = x;
                    lastY = y;
                }
            }
            g.Pop();
        }

        public static void Arc(Gui g, float cx, float cy, float r, float thick, float from, float to, uint color)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs((to - from) * Mathf.Deg2Rad) * r * 4));
            g.Push();
            g.Scale(0.25f, 0.25f);
            int t = Mathf.Max(1, R(thick * 4));
            int lastX = int.MinValue, lastY = 0;
            for (int i = 0; i <= n; i++)
            {
                float a = (from + (to - from) * i / n) * Mathf.Deg2Rad;
                int x = R((cx + Mathf.Cos(a) * r) * 4 - t / 2f), y = R((cy + Mathf.Sin(a) * r) * 4 - t / 2f);
                if (x != lastX || y != lastY)
                {
                    g.Fill(x, y, x + t, y + t, color);
                    lastX = x;
                    lastY = y;
                }
            }
            g.Pop();
        }

        /// <summary>Java's Math.round: halves round up.</summary>
        public static int R(float v) => Mathf.FloorToInt(v + 0.5f);
    }

    /// <summary>The parts the phone's apps are built from (the game's PhoneUi): text sizes, colors, cards, switches.</summary>
    public static class PhoneUi
    {
        public const float TINY = 0.5f, SMALL = 0.6f, BODY = 0.7f, HEAD = 0.9f, TITLE = 1.25f;
        public const uint INK = 0xFFFFFFFF, INK2 = 0xFFAEAEB2, INK3 = 0xFF77777D, CARD = 0xFF1C1C1E, PICKED = 0xFF2E2E32, HAIR = 0xFF2C2C2E;
        public const uint BLUE = 0xFF0A84FF, GREEN = 0xFF30D158, RED = 0xFFFF453A, ORANGE = 0xFFFF9F0A, YELLOW = 0xFFFFD60A;

        public static float Width(PhoneFont font, string s, float size) => font.Width(s) * size;

        public static string Fit(PhoneFont font, string s, float width, float size)
        {
            int room = (int)(width / size);
            if (font.Width(s) <= room) return s;
            return font.SubstrByWidth(s, Mathf.Max(0, room - font.Width("…"))).TrimEnd() + "…";
        }

        public static void Text(Gui g, PhoneFont font, string s, float x, float y, float size, uint color)
        {
            if (string.IsNullOrEmpty(s)) return;
            g.Push();
            g.Translate(x, y);
            g.Scale(size, size);
            g.DrawString(font, s, 0, 0, color, false);
            g.Pop();
        }

        public static void Text(Gui g, PhoneFont font, string s, float x, float y, float size, uint color, float width) =>
            Text(g, font, Fit(font, s, width, size), x, y, size, color);

        public static void Right(Gui g, PhoneFont font, string s, float x, float y, float size, uint color) =>
            Text(g, font, s, x - Width(font, s, size), y, size, color);

        public static void Center(Gui g, PhoneFont font, string s, float x, float y, float size, uint color) =>
            Text(g, font, s, x - Width(font, s, size) / 2, y, size, color);

        public static void Center(Gui g, PhoneFont font, string s, float x, float y, float size, uint color, float width) =>
            Center(g, font, Fit(font, s, width, size), x, y, size, color);

        public static float Wrap(Gui g, PhoneFont font, string s, float cx, float y, float size, uint color, float width)
        {
            foreach (string line in font.Split(s, (int)(width / size)))
            {
                g.Push();
                g.Translate(cx - font.Width(line) * size / 2, y);
                g.Scale(size, size);
                g.DrawString(font, line, 0, 0, color, false);
                g.Pop();
                y += 9 * size + 1;
            }
            return y;
        }

        public static float WrapLeft(Gui g, PhoneFont font, string s, float x, float y, float size, uint color, float width)
        {
            foreach (string line in font.Split(s, (int)(width / size)))
            {
                g.Push();
                g.Translate(x, y);
                g.Scale(size, size);
                g.DrawString(font, line, 0, 0, color, false);
                g.Pop();
                y += 9 * size + 1;
            }
            return y;
        }

        public static void Circle(Gui g, float cx, float cy, float r, uint color) => Draw.RoundRect(g, cx - r, cy - r, 2 * r, 2 * r, r, color);
        public static void Ring(Gui g, float cx, float cy, float r, float thick, uint color) => Draw.Arc(g, cx, cy, r, thick, 0, 360, color);
        public static void Card(Gui g, float x, float y, float w, float h) => Draw.RoundRect(g, x, y, w, h, 5, CARD);
        public static void Hairline(Gui g, float x0, float x1, float y) => Draw.Rect(g, x0, y, x1, y + 0.25f, HAIR);
        public static void Picked(Gui g, float x, float y, float w, float h) => Draw.RoundRect(g, x, y, w, h, 4, PICKED);

        public static void Toggle(Gui g, float x, float y, bool on, uint accent)
        {
            Draw.RoundRect(g, x, y, 17, 10, 5, on ? accent : 0xFF48484C);
            Circle(g, on ? x + 12 : x + 5, y + 5, 4, 0xFFFFFFFF);
        }

        public static uint Alpha(uint color, int a) => color & 0xFFFFFF | (uint)Mathf.Clamp(a, 0, 255) << 24;

        public static uint Mix(uint a, uint b, float t)
        {
            t = Mathf.Clamp01(t);
            uint Ch(int s) => (uint)Draw.R((a >> s & 0xFF) + ((b >> s & 0xFF) - (float)(a >> s & 0xFF)) * t) << s;
            return Ch(24) | Ch(16) | Ch(8) | Ch(0);
        }

        /// <summary>
        /// Someone's face, size across: in the game their skin's face in a circle; here a circle in their color with their
        /// initial. A dot at its lower right says whether they're on (online not null); back is what's behind the dot.
        /// </summary>
        public static void Face(Gui g, PhoneFont font, Contact c, float x, float y, float size, bool? online, uint back)
        {
            Circle(g, x + size / 2, y + size / 2, size / 2, c.color);
            float k = size / 12f;
            Center(g, font, c.name.Substring(0, 1), x + size / 2, y + size / 2 - 3.6f * k, k * 0.95f, 0xFFFFFFFF);
            if (online != null)
            {
                float d = Mathf.Max(3, size * 0.3f), dx = x + size - d + 0.5f, dy = y + size - d + 0.5f;
                Circle(g, dx + d / 2, dy + d / 2, d / 2 + 0.75f, back);
                Circle(g, dx + d / 2, dy + d / 2, d / 2, online.Value ? GREEN : 0xFF636366);
            }
        }

        /// <summary>You, as a face: a white circle with a person in it.</summary>
        public static void MyFace(Gui g, float x, float y, float size)
        {
            Circle(g, x + size / 2, y + size / 2, size / 2, 0xFF8E8E93);
            Circle(g, x + size / 2, y + size * 0.38f, size * 0.18f, 0xFFFFFFFF);
            Draw.RoundRect(g, x + size * 0.24f, y + size * 0.62f, size * 0.52f, size * 0.26f, size * 0.13f, 0xFFFFFFFF);
        }

        public static void Slider(Gui g, float x, float y, float w, float part, uint fill, bool knob)
        {
            part = Mathf.Clamp01(part);
            Draw.RoundRect(g, x, y, w, 2, 1, 0x48FFFFFF);
            if (part > 0) Draw.RoundRect(g, x, y, Mathf.Max(2, w * part), 2, 1, fill);
            if (knob) Circle(g, x + w * part, y + 1, 2.25f, 0xFFFFFFFF);
        }

        public static void Play(Gui g, float x, float y, float w, float h, uint color)
        {
            g.Push();
            g.Scale(0.25f, 0.25f);
            int rows = Draw.R(h * 4), x4 = Draw.R(x * 4), y4 = Draw.R(y * 4);
            for (int i = 0; i < rows; i++)
            {
                float k = 1 - Mathf.Abs((i + 0.5f) / rows * 2 - 1);
                g.Fill(x4, y4 + i, x4 + Mathf.Max(1, Draw.R(w * 4 * k)), y4 + i + 1, color);
            }
            g.Pop();
        }

        public static void Pause(Gui g, float x, float y, float w, float h, uint color)
        {
            Draw.RoundRect(g, x, y, w * 0.34f, h, 0.6f, color);
            Draw.RoundRect(g, x + w * 0.66f, y, w * 0.34f, h, 0.6f, color);
        }

        public static void Speaker(Gui g, float cx, float cy, bool loud, uint color)
        {
            Draw.Rect(g, cx - 3, cy - 1, cx - 1.5f, cy + 1, color);
            g.Push();
            g.Scale(0.25f, 0.25f);
            int x4 = Draw.R((cx - 1.5f) * 4), y4 = Draw.R(cy * 4);
            for (int i = 0; i < 8; i++)
            {
                int half = 4 + i;
                g.Fill(x4 + i, y4 - half, x4 + i + 1, y4 + half, color);
            }
            g.Pop();
            if (loud)
            {
                Draw.Arc(g, cx + 0.5f, cy, 2.2f, 0.5f, -50, 50, color);
                Draw.Arc(g, cx + 0.5f, cy, 3.8f, 0.5f, -50, 50, color);
            }
        }

        /// <summary>A picture w by h at x, y with round corners of radius r (a quarter-pixel row at a time at the corners).</summary>
        public static void Picture(Gui g, Texture tex, float x, float y, float w, float h, float r)
        {
            if (tex == null) return;
            float tw = tex.width, th = tex.height;
            g.Push();
            g.Scale(0.25f, 0.25f);
            int x4 = Draw.R(x * 4), y4 = Draw.R(y * 4), w4 = Draw.R(w * 4), h4 = Draw.R(h * 4);
            int rr = Mathf.Max(0, Mathf.Min(Draw.R(r * 4), Mathf.Min(w4, h4) / 2));
            float ku = tw / w4, kv = th / h4;
            for (int i = 0; i < rr; i++)
            {
                float dy = rr - i - 0.5f;
                int inset = rr - Draw.R(Mathf.Sqrt(rr * rr - dy * dy));
                int rowW = w4 - 2 * inset;
                if (rowW <= 0) continue;
                g.Blit(tex, x4 + inset, y4 + i, rowW, 1, inset * ku, i * kv, rowW * ku, kv, tw, th);
                g.Blit(tex, x4 + inset, y4 + h4 - 1 - i, rowW, 1, inset * ku, (h4 - 1 - i) * kv, rowW * ku, kv, tw, th);
            }
            if (h4 - 2 * rr > 0) g.Blit(tex, x4, y4 + rr, w4, h4 - 2 * rr, 0, rr * kv, tw, (h4 - 2 * rr) * kv, tw, th);
            g.Pop();
        }

        /// <summary>A picture cut to fill w by h (its middle kept), with round corners.</summary>
        public static void Cover(Gui g, Texture tex, float x, float y, float w, float h, float r)
        {
            if (tex == null) return;
            float want = w / h, has = tex.width / (float)tex.height;
            // draw it bigger than the box and let the box's own edges cut it: done by drawing a sub-rectangle of it
            float u0 = 0, v0 = 0, uw = tex.width, vh = tex.height;
            if (has > want) { uw = tex.height * want; u0 = (tex.width - uw) / 2; }
            else { vh = tex.width / want; v0 = (tex.height - vh) / 2; }
            g.Push();
            g.Scale(0.25f, 0.25f);
            int x4 = Draw.R(x * 4), y4 = Draw.R(y * 4), w4 = Draw.R(w * 4), h4 = Draw.R(h * 4);
            int rr = Mathf.Max(0, Mathf.Min(Draw.R(r * 4), Mathf.Min(w4, h4) / 2));
            float ku = uw / w4, kv = vh / h4;
            for (int i = 0; i < rr; i++)
            {
                float dy = rr - i - 0.5f;
                int inset = rr - Draw.R(Mathf.Sqrt(rr * rr - dy * dy));
                int rowW = w4 - 2 * inset;
                if (rowW <= 0) continue;
                g.Blit(tex, x4 + inset, y4 + i, rowW, 1, u0 + inset * ku, v0 + i * kv, rowW * ku, kv, tex.width, tex.height);
                g.Blit(tex, x4 + inset, y4 + h4 - 1 - i, rowW, 1, u0 + inset * ku, v0 + (h4 - 1 - i) * kv, rowW * ku, kv, tex.width, tex.height);
            }
            if (h4 - 2 * rr > 0) g.Blit(tex, x4, y4 + rr, w4, h4 - 2 * rr, u0, v0 + rr * kv, uw, (h4 - 2 * rr) * kv, tex.width, tex.height);
            g.Pop();
        }
    }
}
