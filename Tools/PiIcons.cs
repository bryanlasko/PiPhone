// The πPhone's 16 app icons, drawn sharp at 96 by 96: the size an icon is on the home screen (24 phone pixels, 4
// texture pixels each), so they show 1:1 with nothing stretched. The same drawings as the game's make_phone_icons.py,
// cleaned up: drawn 4 times bigger and averaged down, everything kept inside the rounded tile, a soft shadow under
// what sits on the tile, a softer shine. Run make_icons.ps1 (next to this file); Unity picks the PNGs up.
// C# 5 on purpose: PowerShell 5.1 compiles it with the .NET Framework's compiler.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class PiIcons
{
    public const int OUT = 96, SS = 4, B = OUT * SS;
    const float K = B / 40f;                                       // the drawings are in the game's 40 by 40 icon pixels

    public delegate void Paint(Graphics g);

    // ---- colours and shapes ------------------------------------------------------------------------------------

    static Color C(string h) { return C(h, 255); }
    static Color C(string h, int a)
    {
        int v = Convert.ToInt32(h, 16);
        return Color.FromArgb(a, (v >> 16) & 255, (v >> 8) & 255, v & 255);
    }
    static Color Wa(int a) { return Color.FromArgb(a, 255, 255, 255); }
    static readonly Color W = Color.White;

    static Graphics G(Bitmap b)
    {
        Graphics g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.ScaleTransform(K, K);
        return g;
    }

    static GraphicsPath RR(float x0, float y0, float x1, float y1, float r)
    {
        var p = new GraphicsPath();
        float d = Math.Min(2 * r, Math.Min(x1 - x0, y1 - y0));
        if (d <= 0.01f)
        {
            p.AddRectangle(new RectangleF(x0, y0, x1 - x0, y1 - y0));
            return p;
        }
        p.AddArc(x0, y0, d, d, 180, 90);
        p.AddArc(x1 - d, y0, d, d, 270, 90);
        p.AddArc(x1 - d, y1 - d, d, d, 0, 90);
        p.AddArc(x0, y1 - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void FillRR(Graphics g, Color c, float x0, float y0, float x1, float y1, float r)
    {
        using (var p = RR(x0, y0, x1, y1, r)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
    }

    static PointF[] Pts(float[] xy)
    {
        var pts = new PointF[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
        return pts;
    }

    static void Poly(Graphics g, Color c, params float[] xy)
    {
        using (var b = new SolidBrush(c)) g.FillPolygon(b, Pts(xy));
    }

    static void Ell(Graphics g, Color c, float x0, float y0, float x1, float y1)
    {
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x0, y0, x1 - x0, y1 - y0);
    }

    static void Rect(Graphics g, Color c, float x0, float y0, float x1, float y1)
    {
        using (var b = new SolidBrush(c)) g.FillRectangle(b, x0, y0, x1 - x0, y1 - y0);
    }

    static void Line(Graphics g, Color c, float w, float x0, float y0, float x1, float y1) { Line(g, c, w, x0, y0, x1, y1, true); }
    static void Line(Graphics g, Color c, float w, float x0, float y0, float x1, float y1, bool round)
    {
        using (var p = new Pen(c, w))
        {
            if (round) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; }
            g.DrawLine(p, x0, y0, x1, y1);
        }
    }

    static void Pie(Graphics g, Color c, float x0, float y0, float x1, float y1, float start, float sweep)
    {
        using (var b = new SolidBrush(c)) g.FillPie(b, x0, y0, x1 - x0, y1 - y0, start, sweep);
    }

    // ---- layers ------------------------------------------------------------------------------------------------

    static Bitmap Layer(Paint paint)
    {
        var b = new Bitmap(B, B, PixelFormat.Format32bppArgb);
        if (paint != null) using (Graphics g = G(b)) paint(g);
        return b;
    }

    static int[] Pixels(Bitmap b)
    {
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var a = new int[b.Width * b.Height];
        Marshal.Copy(d.Scan0, a, 0, a.Length);
        b.UnlockBits(d);
        return a;
    }

    static void SetPixels(Bitmap b, int[] a)
    {
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(a, 0, d.Scan0, a.Length);
        b.UnlockBits(d);
    }

    static float[] Alpha(int[] px)
    {
        var a = new float[px.Length];
        for (int i = 0; i < px.Length; i++) a[i] = ((px[i] >> 24) & 255) / 255f;
        return a;
    }

    static void Over(Bitmap dst, Bitmap src)
    {
        using (Graphics g = Graphics.FromImage(dst))
        {
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, B, B));
        }
    }

    /// <summary>Each pixel's alpha times the mask's (the tile's rounded square, or a shape).</summary>
    static void Mask(Bitmap b, float[] mask)
    {
        int[] px = Pixels(b);
        for (int i = 0; i < px.Length; i++)
        {
            int a = (int)Math.Round(((px[i] >> 24) & 255) * mask[i]);
            px[i] = (a << 24) | (px[i] & 0xFFFFFF);
        }
        SetPixels(b, px);
    }

    /// <summary>A box blur three times over (close to a Gaussian), zero past the edges.</summary>
    static float[] Blur(float[] src, int r)
    {
        float[] a = (float[])src.Clone(), t = new float[a.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            Box(a, t, r, 1, B);
            Box(t, a, r, B, 1);
        }
        return a;
    }

    static void Box(float[] src, float[] dst, int r, int step, int lineStep)
    {
        float n = 2 * r + 1;
        for (int line = 0; line < B; line++)
        {
            int o = line * lineStep;
            float sum = 0;
            for (int i = 0; i <= r && i < B; i++) sum += src[o + i * step];
            for (int i = 0; i < B; i++)
            {
                dst[o + i * step] = sum / n;
                if (i + r + 1 < B) sum += src[o + (i + r + 1) * step];
                if (i - r >= 0) sum -= src[o + (i - r) * step];
            }
        }
    }

    /// <summary>A soft shadow of what's drawn on a layer, a little below it.</summary>
    static Bitmap Shadow(Bitmap layer)
    {
        const float OPACITY = 0.30f;
        int dy = (int)Math.Round(0.8f * K), r = 9;
        float[] a = Blur(Alpha(Pixels(layer)), r);
        var px = new int[B * B];
        for (int y = dy; y < B; y++)
            for (int x = 0; x < B; x++)
                px[y * B + x] = (int)Math.Round(a[(y - dy) * B + x] * OPACITY * 255) << 24;
        var s = new Bitmap(B, B, PixelFormat.Format32bppArgb);
        SetPixels(s, px);
        return s;
    }

    // ---- the tile ----------------------------------------------------------------------------------------------

    const float RADIUS = 9;

    static Bitmap Tile(Color top, Color bottom)
    {
        return Layer(g =>
        {
            using (var p = RR(0, 0, 40, 40, RADIUS))
            using (var br = new LinearGradientBrush(new PointF(0, -0.5f), new PointF(0, 40.5f), top, bottom))
                g.FillPath(br, p);
            using (var p = RR(2, 1, 38, 18, 8))                    // the shine: soft at the top, gone by the middle
            using (var br = new LinearGradientBrush(new PointF(0, 0.5f), new PointF(0, 18.5f), Wa(54), Wa(0)))
                g.FillPath(br, p);
        });
    }

    /// <summary>An icon: the tile, what's flat on it (no shadow), then each thing on it with its own shadow.</summary>
    static Bitmap Make(Color top, Color bottom, Paint flat, params Paint[] raised)
    {
        var layers = new Bitmap[raised.Length];
        for (int i = 0; i < raised.Length; i++) layers[i] = Layer(raised[i]);
        return Make(top, bottom, flat, layers);
    }

    static Bitmap Make(Color top, Color bottom, Paint flat, Bitmap[] raised)
    {
        Bitmap im = Tile(top, bottom);
        float[] mask = Alpha(Pixels(im));
        if (flat != null) using (Bitmap f = Layer(flat)) Over(im, f);
        foreach (Bitmap l in raised)
        {
            using (Bitmap s = Shadow(l)) Over(im, s);
            Over(im, l);
            l.Dispose();
        }
        Mask(im, mask);                                            // nothing past the rounded corners
        return im;
    }

    /// <summary>4 by 4 pixels to one, averaged with their alpha.</summary>
    static Bitmap Down(Bitmap big)
    {
        int[] s = Pixels(big), o = new int[OUT * OUT];
        for (int oy = 0; oy < OUT; oy++)
            for (int ox = 0; ox < OUT; ox++)
            {
                double a = 0, r = 0, gr = 0, bl = 0;
                for (int dy = 0; dy < SS; dy++)
                    for (int dx = 0; dx < SS; dx++)
                    {
                        int p = s[(oy * SS + dy) * B + ox * SS + dx];
                        double al = ((p >> 24) & 255) / 255.0;
                        a += al;
                        r += al * ((p >> 16) & 255);
                        gr += al * ((p >> 8) & 255);
                        bl += al * (p & 255);
                    }
                if (a <= 0) continue;
                int A = (int)Math.Round(a / (SS * SS) * 255);
                o[oy * OUT + ox] = (A << 24) | ((int)Math.Round(r / a) << 16) | ((int)Math.Round(gr / a) << 8) | (int)Math.Round(bl / a);
            }
        var b = new Bitmap(OUT, OUT, PixelFormat.Format32bppArgb);
        SetPixels(b, o);
        return b;
    }

    // ---- the icons ---------------------------------------------------------------------------------------------

    public static void Run(string dest, string discordArt)
    {
        Directory.CreateDirectory(dest);
        Save(dest, "texts", Texts());
        Save(dest, "phone", Phone());
        Save(dest, "camera", Camera());
        Save(dest, "photos", Photos());
        Save(dest, "maps", Maps());
        Save(dest, "clock", Clock());
        Save(dest, "weather", Weather());
        Save(dest, "flashlight", Flashlight());
        Save(dest, "settings", Settings());
        Save(dest, "discord", Discord(discordArt));
        Save(dest, "dig", Dig());
        Save(dest, "guide", Guide());
        Save(dest, "flappy", Flappy());
        Save(dest, "jollyword", JollyWord());
        Save(dest, "findmy", FindMy());
        Save(dest, "media", Media());
    }

    static void Save(string dest, string name, Bitmap big)
    {
        using (big) using (Bitmap small = Down(big)) small.Save(Path.Combine(dest, name + ".png"), ImageFormat.Png);
    }

    /// <summary>A white shape whose joins are smoothed: drawn, blurred, cut sharp again.</summary>
    static Bitmap Smooth(Paint paint, int r)
    {
        Bitmap b = Layer(paint);
        float[] a = Blur(Alpha(Pixels(b)), r);
        var px = new int[B * B];
        for (int i = 0; i < px.Length; i++) px[i] = a[i] >= 0.5f ? -1 : 0;
        SetPixels(b, px);
        return b;
    }

    // Texts: a white speech bubble, its tail curling down to the left, three dots in it (someone's typing)
    static Bitmap Texts()
    {
        Bitmap bubble = Smooth(g =>
        {
            Ell(g, W, 5.5f, 8, 34.5f, 31);
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(W))
            {
                p.AddBezier(15.5f, 29.6f, 12, 32.6f, 8.8f, 34.1f, 5.2f, 34.6f);
                p.AddBezier(5.2f, 34.6f, 7.4f, 32.2f, 8.6f, 29.2f, 8.6f, 25);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }, 5);
        using (Bitmap dots = Layer(g =>
        {
            for (int i = -1; i <= 1; i++) Ell(g, C("27AE4F"), 20 + i * 6.4f - 2.2f, 19.5f - 2.2f, 20 + i * 6.4f + 2.2f, 19.5f + 2.2f);
        })) Over(bubble, dots);
        return Make(C("5EE07A"), C("1FA347"), null, new[] { bubble });
    }

    // Phone: a white handset, its grip an arc round the bottom left, the earpiece top left and the mouthpiece bottom
    // right flaring out and in towards your face
    static Bitmap Phone()
    {
        const float CX = 24, CY = 16, R = 14;
        Bitmap set = Smooth(g =>
        {
            using (var p = new Pen(W, 4.8f)) g.DrawArc(p, CX - R, CY - R, 2 * R, 2 * R, 74, 122);
            foreach (float t in new[] { 66f, 204f })
            {
                GraphicsState s = g.Save();
                double a = t * Math.PI / 180;
                g.TranslateTransform(CX + (float)Math.Cos(a) * (R - 1.6f), CY + (float)Math.Sin(a) * (R - 1.6f));
                g.RotateTransform(t + 90);
                FillRR(g, W, -5.6f, -4.3f, 5.6f, 4.3f, 3.6f);
                g.Restore(s);
            }
        }, 4);
        return Make(C("74F400"), C("14C80A"), null, new[] { set });
    }

    // Camera: a camera body, its lens, a flash
    static Bitmap Camera()
    {
        return Make(C("9AA3AE"), C("5C6570"), null, g =>
        {
            FillRR(g, C("23262B"), 14, 10, 22, 15, 1.2f);
            FillRR(g, C("23262B"), 6, 13, 34, 31, 3.2f);
            Rect(g, C("343840"), 9, 13.6f, 31, 14.4f);                             // a light edge along the top
            Ell(g, C("D8DDE3"), 14, 15, 26, 27);                                   // the lens: its ring, its glass
            Ell(g, C("1B2E4A"), 15.6f, 16.6f, 24.4f, 25.4f);
            Ell(g, C("2E5E9A"), 16.8f, 17.8f, 23.2f, 24.2f);
            Ell(g, Wa(235), 17.4f, 18.3f, 20.2f, 21.1f);
            Ell(g, C("F2C14E"), 29, 15, 32, 18);                                   // the flash
        });
    }

    // Photos: a little picture, mountains and a sun
    static Bitmap Photos()
    {
        return Make(C("FFD36E"), C("F09A2E"), null, g =>
        {
            FillRR(g, W, 7, 9, 33, 31, 2);
            using (var p = RR(9, 11, 31, 29, 0.8f))
            {
                using (var b = new SolidBrush(C("8FD0F5"))) g.FillPath(b, p);
                g.SetClip(p);
                Ell(g, C("FFE066"), 24, 13, 29, 18);
                Poly(g, C("3E9A5C"), 8, 29.5f, 17, 17, 25, 29.5f);
                Poly(g, C("2C7A46"), 17, 29.5f, 24, 21, 32, 29.5f);
                g.ResetClip();
            }
        });
    }

    // Maps: two roads, a lake in the corner, a red pin
    static Bitmap Maps()
    {
        return Make(C("7ED39A"), C("3E9A5C"), g =>
        {
            FillRR(g, C("5DA9E8"), 27, 27, 48, 48, 4);
            Poly(g, C("F2E9D0"), -1, 26.3f, 41, 13.7f, 41, 18.7f, -1, 31.3f);
            Poly(g, C("F2E9D0"), 14, -1, 19, -1, 26.2f, 41, 21.2f, 41);
        }, g =>
        {
            Ell(g, C("E0392F"), 12, 7, 24, 19);                                    // a teardrop: the circle and its tangents
            Poly(g, C("E0392F"), 12.58f, 15.57f, 23.42f, 15.57f, 18, 27);
            Ell(g, W, 15.4f, 10.4f, 20.6f, 15.6f);
        });
    }

    // Clock: a face with hands
    static Bitmap Clock()
    {
        return Make(C("3B4FB0"), C("1E2A6A"), null, g =>
        {
            Ell(g, W, 6, 6, 34, 34);
            for (int i = 0; i < 12; i++)
            {
                double a = i / 12.0 * 2 * Math.PI;
                float r0 = i % 3 != 0 ? 10.8f : 9.2f, r1 = 12.4f;
                Line(g, C("1E2A6A"), i % 3 != 0 ? 0.8f : 1.2f, 20 + (float)Math.Sin(a) * r0, 20 - (float)Math.Cos(a) * r0, 20 + (float)Math.Sin(a) * r1, 20 - (float)Math.Cos(a) * r1);
            }
            Line(g, C("1E2A6A"), 1.8f, 20, 20, 20, 11);
            Line(g, C("1E2A6A"), 1.8f, 20, 20, 25.6f, 23.8f);
            Ell(g, C("E0392F"), 18.6f, 18.6f, 21.4f, 21.4f);
        });
    }

    // Weather: a sun behind a cloud
    static Bitmap Weather()
    {
        return Make(C("6EC3F5"), C("2E86D0"), null, g =>
        {
            for (int i = 0; i < 8; i++)
            {
                double a = i / 8.0 * 2 * Math.PI;
                Line(g, C("FFD84D"), 1.8f, 15 + (float)Math.Cos(a) * 9.4f, 15 + (float)Math.Sin(a) * 9.4f, 15 + (float)Math.Cos(a) * 11.8f, 15 + (float)Math.Sin(a) * 11.8f);
            }
            Ell(g, C("FFD84D"), 8, 8, 22, 22);
        }, g =>
        {
            Ell(g, W, 10, 20, 24, 32);
            Ell(g, W, 17, 15, 31, 29);
            Ell(g, W, 24, 21, 35, 32);
            FillRR(g, W, 14, 25, 31, 32, 0.5f);
        });
    }

    // Flashlight: a torch, head up, its beam faint above it, on dark grey (the iPhone's control)
    static Bitmap Flashlight()
    {
        return Make(C("4A4E56"), C("24272C"), g =>
        {
            using (var br = new LinearGradientBrush(new PointF(0, 8.5f), new PointF(0, -1), Wa(70), Wa(0)))
                g.FillPolygon(br, Pts(new float[] { 12.5f, 8.5f, 27.5f, 8.5f, 34, -1, 6, -1 }));
        }, g =>
        {
            Poly(g, W, 12, 8, 28, 8, 25, 16, 15, 16);
            FillRR(g, W, 15, 15.5f, 25, 34, 2);
            Poly(g, C("FFE9A0"), 12, 8, 28, 8, 27.4f, 9.6f, 12.6f, 9.6f);         // the lens, lit
            Ell(g, C("24272C"), 18.5f, 20.5f, 21.5f, 23.5f);                       // the button
            for (int i = 0; i < 3; i++) Line(g, C("C9CED6"), 0.6f, 17, 27.5f + i * 2, 23, 27.5f + i * 2);   // the grip
        });
    }

    // Settings: a gear, a hole through it, its axle
    static Bitmap Settings()
    {
        return Make(C("A7ADB6"), C("6A7079"), null, g =>
        {
            var pts = new System.Collections.Generic.List<PointF>();
            for (int k = 0; k < 8; k++)
            {
                double a = k * 45;
                foreach (var pr in new[] { new[] { 10.3, -14.0 }, new[] { 13.3, -8.5 }, new[] { 13.3, 8.5 }, new[] { 10.3, 14.0 }, new[] { 10.3, 22.5 } })
                {
                    double t = (a + pr[1]) * Math.PI / 180;
                    pts.Add(new PointF(20 + (float)(Math.Cos(t) * pr[0]), 20 + (float)(Math.Sin(t) * pr[0])));
                }
            }
            using (var p = new GraphicsPath(FillMode.Alternate))
            using (var b = new SolidBrush(C("3A3F47")))
            {
                p.AddPolygon(pts.ToArray());
                p.AddEllipse(14.2f, 14.2f, 11.6f, 11.6f);
                g.FillPath(b, p);
            }
            Ell(g, C("3A3F47"), 17.2f, 17.2f, 22.8f, 22.8f);
        });
    }

    // Discord: its logo (Vecteezy, see the games README) on a tile cut like the others
    static Bitmap Discord(string art)
    {
        using (var src = new Bitmap(art))
        {
            Color c = src.GetPixel(src.Width / 2, src.Height / 20);
            Bitmap im = Tile(c, c);
            float[] mask = Alpha(Pixels(im));
            using (Bitmap logo = new Bitmap(B, B, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(logo))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    var ia = new ImageAttributes();
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(src, new Rectangle(0, 0, B, B), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                }
                // keep only the white of the logo: the tile underneath is ours (shine and corners like the rest)
                int[] px = Pixels(logo);
                for (int i = 0; i < px.Length; i++)
                {
                    int r = (px[i] >> 16) & 255, gr = (px[i] >> 8) & 255, bl = px[i] & 255, al = (px[i] >> 24) & 255;
                    int white = Math.Max(0, Math.Min(255, (int)Math.Round((Math.Min(r, Math.Min(gr, bl)) - c.R) * 255.0 / (255 - c.R))));
                    px[i] = (al * white / 255 << 24) | 0xFFFFFF;
                }
                SetPixels(logo, px);
                using (Bitmap s = Shadow(logo)) Over(im, s);
                Over(im, logo);
            }
            Mask(im, mask);
            return im;
        }
    }

    // The Dig: a shovel stuck in a heap of dirt
    static Bitmap Dig()
    {
        return Make(C("4FD6B8"), C("1F8F76"), null, g =>
        {
            Line(g, C("B98A55"), 2.6f, 24, 6.5f, 17.5f, 23);                       // the handle and its grip
            Line(g, C("B98A55"), 2.6f, 21, 6, 27.6f, 7);
            Poly(g, C("9AA3AE"), 15.6f, 21.4f, 19.6f, 22.9f, 19, 24.6f, 15, 23.1f); // the socket
            Poly(g, C("D8DDE3"), 13, 21.5f, 21, 24.5f, 18, 34, 11, 31);            // the blade
            Poly(g, C("B4BBC4"), 17.6f, 23.6f, 21, 24.5f, 18, 34, 16, 33.1f);
        }, g =>
        {
            Pie(g, C("6B4A2E"), 2, 30, 38, 48, 180, 180);                          // the heap, over the blade's end
            Rect(g, C("6B4A2E"), 2, 38.9f, 38, 41);
            Pie(g, C("7E5A38"), 7, 32.5f, 33, 45.5f, 180, 180);
            Rect(g, C("7E5A38"), 7, 38.9f, 33, 41);
        });
    }

    // Field Guide: binoculars, for spotting animals, on amber
    static Bitmap Guide()
    {
        Color body = C("2A2D33"), top = C("3C4048"), rim = C("17191D");
        return Make(C("F2B84B"), C("C47A1E"), null, g =>
        {
            FillRR(g, top, 9.5f, 8.5f, 16.5f, 16, 2);                              // the eyepieces
            FillRR(g, top, 23.5f, 8.5f, 30.5f, 16, 2);
            FillRR(g, body, 15, 16.5f, 25, 23.5f, 2.5f);                           // the bridge
            FillRR(g, body, 6.5f, 14.5f, 19, 33.5f, 5);                            // the barrels
            FillRR(g, body, 21, 14.5f, 33.5f, 33.5f, 5);
            Rect(g, C("343840"), 8.5f, 15.4f, 17, 16.2f);                          // light along their tops
            Rect(g, C("343840"), 23, 15.4f, 31.5f, 16.2f);
            Ell(g, C("4A4F58"), 17.6f, 17.6f, 22.4f, 22.4f);                       // the focus wheel
            foreach (float x in new[] { 12.75f, 27.25f })                          // the lenses, catching the light
            {
                Ell(g, rim, x - 5, 23.5f, x + 5, 33.5f);
                Ell(g, C("2F6FB8"), x - 3.8f, 24.7f, x + 3.8f, 32.3f);
                Ell(g, C("6FB4F0"), x - 2.4f, 26.1f, x + 2.4f, 30.9f);
                Ell(g, Wa(230), x - 2.6f, 25.6f, x - 0.4f, 27.8f);
            }
        });
    }

    // Flappy Robin: a robin by a snowy pine, snow on the ground
    static Bitmap Flappy()
    {
        return Make(C("8FC8F0"), C("3E7FC4"), g =>
        {
            Poly(g, C("1F6B3A"), 26, 6, 34, 34.5f, 18, 34.5f);
            Poly(g, C("EAF3FA"), 26, 6, 29.5f, 17, 27.7f, 16, 26, 17.4f, 24.3f, 16, 22.5f, 17);
            Rect(g, C("EAF3FA"), -1, 34, 41, 41);
        }, g =>
        {
            Poly(g, C("5E3820"), 8, 19, 2, 14, 6.5f, 23.5f);                       // the tail
            Ell(g, C("7A4A2A"), 6, 15, 22, 29);
            Ell(g, C("E0482E"), 10, 20, 21, 29);
            Poly(g, C("F2B33A"), 21, 19, 26, 21, 21, 23);
            Ell(g, C("101010"), 16, 17, 19, 20);
            Ell(g, Wa(220), 17.4f, 17.6f, 18.4f, 18.6f);
        });
    }

    // Jolly Word: two rows of five letter tiles on Christmas red, a first guess and the solve
    static Bitmap JollyWord()
    {
        Color green = C("5E9E58"), yellow = C("E2BF4A"), grey = C("5B6068");
        var rows = new[] { new[] { grey, yellow, grey, green, grey }, new[] { green, green, green, green, green } };
        return Make(C("D8434B"), C("9C1F2A"), null, g =>
        {
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 5; i++)
                {
                    float x = 4 + i * 6.55f, y = 8.5f + row * 12;
                    FillRR(g, Wa(200), x - 0.4f, y - 0.4f, x + 6.2f, y + 10.9f, 1.3f);
                    FillRR(g, rows[row][i], x, y, x + 5.8f, y + 10.5f, 1);
                }
        });
    }

    // Find My: a radar on teal, rings round you, a sweep, two friends found on it
    static Bitmap FindMy()
    {
        return Make(C("2BC2A4"), C("137A6A"), g =>
        {
            foreach (var ra in new[] { new[] { 15f, 70 }, new[] { 10.5f, 95 }, new[] { 6f, 130 } })
                using (var p = new Pen(Wa((int)ra[1]), 1.1f)) g.DrawEllipse(p, 20 - ra[0], 20 - ra[0], 2 * ra[0], 2 * ra[0]);
            Pie(g, Wa(60), 5, 5, 35, 35, -80, 60);
            double t = -20 * Math.PI / 180;
            Line(g, Wa(200), 1.2f, 20, 20, 20 + 15 * (float)Math.Cos(t), 20 + 15 * (float)Math.Sin(t));
        }, g =>
        {
            foreach (var d in new[] { new object[] { 27.5f, 12.5f, "FFD23F" }, new object[] { 11f, 27f, "FF7EB6" } })
            {
                float x = (float)d[0], y = (float)d[1];
                Ell(g, W, x - 2.6f, y - 2.6f, x + 2.6f, y + 2.6f);
                Ell(g, C((string)d[2]), x - 1.8f, y - 1.8f, x + 1.8f, y + 1.8f);
            }
            Ell(g, W, 17.6f, 17.6f, 22.4f, 22.4f);
        });
    }

    // Media: two beamed notes in white on violet, sound coming off them in two arcs
    static Bitmap Media()
    {
        return Make(C("9A5CF0"), C("4B1F9E"), null, g =>
        {
            Poly(g, W, 12.6f, 11, 25.4f, 7.5f, 25.4f, 11.5f, 12.6f, 15);           // the beam
            Rect(g, W, 12.6f, 12, 14.6f, 28);                                      // the stems
            Rect(g, W, 23.4f, 9, 25.4f, 25);
            foreach (var h in new[] { new[] { 10f, 28f }, new[] { 20.8f, 25f } })  // the heads, tilted
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(h[0], h[1]);
                g.RotateTransform(-20);
                Ell(g, W, -3.4f, -2.5f, 3.4f, 2.5f);
                g.Restore(s);
            }
            foreach (var ra in new[] { new[] { 5f, 210 }, new[] { 9f, 130 } })
                using (var p = new Pen(Wa((int)ra[1]), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, 29 - ra[0], 18 - ra[0], 2 * ra[0], 2 * ra[0], -50, 100);
        });
    }
}
