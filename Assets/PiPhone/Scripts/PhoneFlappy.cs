using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>Flappy Robin (the game's PhoneFlappy): up or Enter flaps; fly through the gaps between the snowy pines.</summary>
    public static class PhoneFlappy
    {
        public const int W = 90;
        public static int H => PhoneHud.SOFT - PhoneHud.CONTENT;
        const float GRAVITY = 0.36f, FLAP = -3.3f, FALL = 4.5f, SPEED = 1.5f;
        const int BIRD_X = 24, GAP = 38, PINE = 13, SPACING = 54;
        static int GROUND => H - 8;
        static readonly System.Random RANDOM = new System.Random();

        sealed class Pine
        {
            public float x, xBefore;
            public readonly int gapY;
            public bool passed;

            public Pine(float x, int gapY)
            {
                this.x = xBefore = x;
                this.gapY = gapY;
            }
        }

        static readonly List<Pine> pines = new List<Pine>();
        static float y = 56, yBefore = 56, vy;
        public static int score;
        public static bool running, dead, started;
        static int deadTicks, bob;

        public static void Flap()
        {
            if (dead)
            {
                if (deadTicks < 10) return;
                Reset();
            }
            if (!started)
            {
                Reset();
                started = true;
            }
            running = true;
            vy = FLAP;
            Phone.Click();
        }

        static void Reset()
        {
            pines.Clear();
            y = yBefore = H / 2f;
            vy = 0;
            score = 0;
            dead = false;
            deadTicks = 0;
            for (int i = 0; i < 3; i++) pines.Add(new Pine(W + 20 + i * SPACING, Gap()));
        }

        static int Gap() => GAP / 2 + 6 + RANDOM.Next(GROUND - GAP - 12);

        public static void Pause() => running = false;

        public static void Tick()
        {
            yBefore = y;
            bob++;
            foreach (Pine p in pines) p.xBefore = p.x;
            if (dead)
            {
                deadTicks++;
                if (y < GROUND - 3)
                {
                    vy = Mathf.Min(FALL, vy + GRAVITY);
                    y = Mathf.Min(GROUND - 3, y + vy);
                }
                return;
            }
            if (!running) return;
            vy = Mathf.Min(FALL, vy + GRAVITY);
            y += vy;
            foreach (Pine p in pines) p.x -= SPEED;
            if (pines[0].x < -PINE)
            {
                pines.RemoveAt(0);
                pines.Add(new Pine(pines[pines.Count - 1].x + SPACING, Gap()));
            }
            foreach (Pine p in pines)
            {
                if (!p.passed && p.x + PINE < BIRD_X - 3)
                {
                    p.passed = true;
                    score++;
                    Phone.Click();
                }
                bool across = BIRD_X + 3 > p.x && BIRD_X - 3 < p.x + PINE;
                if (across && (y - 2 < p.gapY - GAP / 2f || y + 2 > p.gapY + GAP / 2f)) Die();
            }
            if (y + 2 > GROUND || y < 0) Die();
        }

        static void Die()
        {
            dead = true;
            running = false;
            deadTicks = 0;
            if (score > Phone.flappyBest)
            {
                Phone.flappyBest = score;
                Phone.Save();
            }
        }

        public static void Render(Gui g, int x0, int y0, float partial)
        {
            g.FillGradient(x0, y0, x0 + W, y0 + GROUND, 0xFF2A4C8C, 0xFF8FB6DE);
            foreach (Pine p in pines)
            {
                int px = Mathf.RoundToInt(Mathf.Lerp(p.xBefore, p.x, partial));
                int top = p.gapY - GAP / 2, bottom = p.gapY + GAP / 2;
                int l = Mathf.Max(0, px), r = Mathf.Min(W, px + PINE);
                if (r <= l) continue;
                g.Fill(x0 + l, y0, x0 + r, y0 + top, 0xFF1F6B3A);
                g.Fill(x0 + l, y0 + bottom, x0 + r, y0 + GROUND, 0xFF1F6B3A);
                int sl = Mathf.Max(0, px - 2), sr = Mathf.Min(W, px + PINE + 2);
                if (sr > sl)
                {
                    g.Fill(x0 + sl, y0 + top - 3, x0 + sr, y0 + top, 0xFFEAF3FA);
                    g.Fill(x0 + sl, y0 + bottom, x0 + sr, y0 + bottom + 3, 0xFFEAF3FA);
                }
                g.Fill(x0 + l, y0 + top - 3, x0 + Mathf.Min(r, l + 2), y0 + top, 0xFFCFE0EE);
            }
            g.Fill(x0, y0 + GROUND, x0 + W, y0 + H, 0xFFEAF3FA);
            g.Fill(x0, y0 + GROUND, x0 + W, y0 + GROUND + 1, 0xFFB9CCDD);
            float by = started ? Mathf.Lerp(yBefore, y, partial) : H / 2f + Mathf.Sin((bob + partial) * 0.2f) * 2;
            int bx = x0 + BIRD_X, iy = y0 + Mathf.RoundToInt(by);
            g.Fill(bx - 4, iy - 2, bx + 3, iy + 3, 0xFF7A4A2A);
            g.Fill(bx - 2, iy, bx + 3, iy + 3, 0xFFE0482E);
            g.Fill(bx + 3, iy - 1, bx + 5, iy + 1, 0xFFF2B33A);
            g.Fill(bx + 1, iy - 2, bx + 2, iy - 1, 0xFF101010);
            bool wingUp = running && vy < 0;
            g.Fill(bx - 4, wingUp ? iy - 4 : iy + 1, bx - 1, wingUp ? iy - 2 : iy + 3, 0xFF5E3820);
            g.Fill(bx - 6, iy - 1, bx - 4, iy + 1, 0xFF5E3820);
        }
    }
}
