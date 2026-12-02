using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Draws the πPhone's screen (the game's PhoneHud, line for line where it can be): the status bar round the pill,
    /// the home screen on the wallpaper or the app open, the keys along the bottom, a faint sheen. Laid out in the
    /// phone's own pixels (the screen is SX0,SY0 to SX1,SY1), drawn into a texture the 3D phone shows on its display.
    /// The apps that need the server or Minecraft's world work on their own here (Contacts, PhoneCamera, PhoneMaps,
    /// PhoneDiscord, PhoneYap, PhoneMedia), and the Field Guide (PhoneGuide) takes the place of the game's Pokédex.
    /// </summary>
    public static class PhoneHud
    {
        public const int SX0 = 5, SX1 = 95, SY0 = 5, SY1 = 195;
        public const int W = 100, H = SY1 + 5;
        public const int TOP = SY0 + 14, CONTENT = TOP + 12, SOFT = SY1 - 13;
        const float CORNER = 13.03f;
        static readonly uint[][] WALLPAPER = { new uint[] { 0xFF4B1F8A, 0xFF0E5E6F }, new uint[] { 0xFF7A1420, 0xFF0F4A2A },
            new uint[] { 0xFF0B1840, 0xFF02040A }, new uint[] { 0xFF6F98C4, 0xFFC9DDF0 } };

        static Texture titanium, glare;
        public static Texture frame;
        static readonly Dictionary<App, Texture> icons = new Dictionary<App, Texture>();
        public static PhoneFont font;

        public static void Init(PhoneFont f)
        {
            font = f;
            titanium = Resources.Load<Texture2D>("PiPhone/wallpaper_titanium");
            glare = Resources.Load<Texture2D>("PiPhone/glare");
            frame = Resources.Load<Texture2D>("PiPhone/frame");
        }

        static long Now => (long)(Time.realtimeSinceStartupAsDouble * 1000);

        // ---- the screen ----

        public static void Screen(Gui g, float partial)
        {
            Wallpaper(g);
            if (PhoneCall.Showing)                                  // a call, over everything (locked or not)
            {
                PhoneCall.Render(g, font, SX0, TOP, SX1 - SX0, SOFT - TOP);
            }
            else if (PhoneLock.Showing)
            {
                float slide = PhoneLock.Slide(partial);
                if (slide > PhoneLock.GONE)
                {
                    float into = (slide - PhoneLock.GONE) / (1 - PhoneLock.GONE);
                    float ease = into * into * (3 - 2 * into);
                    Zoom(g, 1.08f - 0.08f * ease, () => Content(g, partial));
                    Cover(g, 1 - ease);
                }
                PhoneLock.Render(g, font, partial);
            }
            else
            {
                Content(g, partial);
            }
            Status(g);
            SoftKeys(g, Phone.open);
            ToastNow(g);
            PhoneTyping.Render(g, font);
            g.Blit(glare, SX0, SY0, SX1 - SX0, SY1 - SY0, 0, 0, 180, 380, 180, 380);
        }

        static void Wallpaper(Gui g)
        {
            int wp = Phone.wallpaper;
            Texture photo = wp == Phone.WALLPAPERS.Length ? PhoneWallpaper.Get(Phone.wallpaperPhoto) : null;
            if (photo != null)
            {
                PhoneUi.Cover(g, photo, SX0, SY0, SX1 - SX0, SY1 - SY0, 0);
            }
            else if (wp <= 0 || wp >= Phone.WALLPAPERS.Length || wp > WALLPAPER.Length)
            {
                g.Blit(titanium, SX0, SY0, SX1 - SX0, SY1 - SY0, 0, 0, 360, 760, 360, 760);
            }
            else
            {
                uint[] c = WALLPAPER[wp - 1];
                g.FillGradient(SX0, SY0, SX1, SY1, c[0], c[1]);
                Snow(g, 14);
            }
            g.FillGradient(SX0, SY0, SX1, TOP + 8, 0x58000000, 0x00000000);
        }

        static void Cover(Gui g, float a)
        {
            if (a <= 0.01f) return;
            g.SetColor(1, 1, 1, Mathf.Min(1, a));
            Wallpaper(g);
            g.SetColor(1, 1, 1, 1);
        }

        static void Zoom(Gui g, float z, System.Action what)
        {
            g.Push();
            g.Translate(W / 2f, (SY0 + SY1) / 2f);
            g.Scale(z, z);
            g.Translate(-W / 2f, -(SY0 + SY1) / 2f);
            what();
            g.Pop();
        }

        static App? shown, from;
        static long changedAt;
        const float OPEN_MS = 220;

        static void Content(Gui g, float partial)
        {
            App? app = Phone.open;
            long now = Now;
            if (app != shown)
            {
                from = shown;
                shown = app;
                changedAt = now;
            }
            float t = Mathf.Clamp01((now - changedAt) / OPEN_MS), e = 1 - (1 - t) * (1 - t) * (1 - t);
            if (app == null)
            {
                bool back = from != null && t < 1;
                Zoom(g, back ? 0.94f + 0.06f * e : 1, () => HomeGrid(g));
                if (back) Cover(g, 1 - Mathf.Min(1, t / 0.7f));
                return;
            }
            if (from != null || t >= 1)
            {
                AppScreen(g, app.Value, partial);
                return;
            }
            HomeGrid(g);
            g.Fill(SX0, SY0, SX1, SY1, (uint)Draw.R(Mathf.Min(1, t * 5) * 0xD8) << 24);
            float[] icon = Cell((int)app.Value);
            float k = Mathf.Lerp(0.22f, 1, e), cx = Mathf.Lerp(icon[0] + ICON / 2f, W / 2f, e), cy = Mathf.Lerp(icon[1] + ICON / 2f, (SY0 + SY1) / 2f, e);
            g.Push();
            g.Translate(cx, cy);
            g.Scale(k, k);
            g.Translate(-W / 2f, -(SY0 + SY1) / 2f);
            Wallpaper(g);
            AppScreen(g, app.Value, partial);
            Cover(g, 1 - Mathf.Clamp01((t - 0.2f) / 0.5f));
            g.Pop();
        }

        struct Look
        {
            public uint top, bottom, accent;
            public int header;
            public Look(uint top, uint bottom, uint accent, int header) { this.top = top; this.bottom = bottom; this.accent = accent; this.header = header; }
        }

        const int BARE = 0, LARGE = 1, NAMED = 2;

        static Look LookOf(App app)
        {
            switch (app)
            {
                case App.TEXTS: return new Look(0xFF000000, 0xFF000000, PhoneUi.BLUE, PhoneTexts.open == null ? LARGE : NAMED);
                case App.PHONE: return new Look(0xFF000000, 0xFF000000, PhoneUi.GREEN, LARGE);
                case App.MAPS: return new Look(0xFF16181B, 0xFF16181B, PhoneUi.BLUE, BARE);
                case App.CLOCK: return new Look(0xFF000000, 0xFF0B0B0E, PhoneUi.ORANGE, BARE);
                case App.FLAPPY: return new Look(0xFF2A4C8C, 0xFF2A4C8C, 0xFFE0482E, NAMED);
                case App.DISCORD: return new Look(0xFF313338, 0xFF313338, 0xFF5865F2, NAMED);
                case App.PHOTOS: return new Look(0xFF000000, 0xFF000000, PhoneUi.BLUE, BARE);
                case App.CAMERA: return new Look(0xFF000000, 0xFF000000, PhoneUi.YELLOW, BARE);
                case App.YAP: return new Look(0xFF12342D, 0xFF0A1B18, 0xFF2FBF9F, LARGE);
                case App.WEATHER:
                    uint[] sky = Sky();
                    return new Look(sky[0], sky[1], 0xFFFFFFFF, BARE);
                case App.FLASHLIGHT: return new Look(0xFF000000, 0xFF000000, PhoneUi.YELLOW, BARE);
                case App.GUIDE: return new Look(0xFF1E4A2E, 0xFF0C1F14, 0xFF6FD58A, LARGE);
                case App.WORD: return new Look(0xFF121213, 0xFF121213, 0xFFC8303A, NAMED);
                case App.FIND_MY: return new Look(0xFF000000, 0xFF000000, PhoneUi.GREEN, LARGE);
                case App.MEDIA: return new Look(PhoneMedia.BackTop, 0xFF07050C, 0xFFFFFFFF, BARE);
                default: return new Look(0xFF000000, 0xFF000000, PhoneUi.BLUE, LARGE);
            }
        }

        static void AppScreen(Gui g, App app, float partial)
        {
            Look look = LookOf(app);
            g.FillGradient(SX0, SY0, SX1, SY1, look.top, look.bottom);
            Contact talking = app == App.TEXTS ? PhoneTexts.open : null;
            string title = talking != null ? talking.name
                : app == App.FLAPPY && PhoneFlappy.started ? PhoneFlappy.score.ToString()
                : app == App.DISCORD ? "#" + PhoneDiscord.CHANNEL
                : app == App.WORD ? PhoneJollyWord.Title()
                : app == App.FIND_MY ? PhoneFindMy.Title() : Phone.Title(app);
            int y0 = look.header == BARE ? TOP : look.header == LARGE ? TOP + 16 : CONTENT, h = SOFT - y0, w = SX1 - SX0;
            if (look.header == LARGE)
            {
                PhoneUi.Text(g, font, title, SX0 + 6, TOP + 2, PhoneUi.TITLE, PhoneUi.INK, w - 12);
            }
            else if (look.header == NAMED && app == App.DISCORD)  // Discord's own darker bar, the channel on the left
            {
                g.Fill(SX0, SY0, SX1, CONTENT, 0xFF2B2D31);
                PhoneUi.Text(g, font, "#", SX0 + 6, TOP + 2.5f, PhoneUi.HEAD, 0xFF80848E);
                PhoneUi.Text(g, font, PhoneDiscord.CHANNEL, SX0 + 13, TOP + 2.5f, PhoneUi.HEAD, PhoneUi.INK, w - 20);
                Draw.Rect(g, SX0, CONTENT - 0.25f, SX1, CONTENT, 0xFF1E1F22);
            }
            else if (look.header == NAMED)
            {
                string name = PhoneUi.Fit(font, title, w - (talking != null ? 30 : 12), PhoneUi.HEAD);
                float nw = PhoneUi.Width(font, name, PhoneUi.HEAD), nx = W / 2f - nw / 2 + (talking != null ? 5.5f : 0);
                if (talking != null) PhoneUi.Face(g, font, talking, nx - 11, TOP + 1.5f, 9, null, 0);
                PhoneUi.Text(g, font, name, nx, TOP + 2.5f, PhoneUi.HEAD, PhoneUi.INK);
                Draw.Rect(g, SX0, CONTENT - 0.25f, SX1, CONTENT, 0x26FFFFFF);
            }
            switch (app)
            {
                case App.PHONE:                                     // who you can ring: those on now
                    var callable = PhoneCall.Callable();
                    if (callable.Count == 0) PhoneUi.Wrap(g, font, "Nobody else is on to call right now", SX0 + w / 2f, y0 + h / 2f - 10, PhoneUi.BODY, PhoneUi.INK2, w - 16);
                    else PhoneTexts.People(g, font, callable, SX0, y0, w, h, true);
                    break;
                case App.TEXTS:
                    if (PhoneTexts.composing)                       // New Message: who to
                    {
                        PhoneUi.Text(g, font, "New Message to:", SX0 + 6, y0, PhoneUi.SMALL, PhoneUi.INK2, w - 12);
                        PhoneTexts.People(g, font, PhoneTexts.List(true), SX0, y0 + 9, w, h - 9, true);
                    }
                    else if (PhoneTexts.open == null) PhoneTexts.People(g, font, PhoneTexts.List(false), SX0, y0, w, h, false);
                    else PhoneTexts.Conversation(g, font, SX0, y0, w, h);
                    break;
                case App.CAMERA: PhoneCamera.Render(g, font); break;
                case App.MAPS: PhoneMap.Render(g, font); break;
                case App.DISCORD: PhoneDiscord.Render(g, font, SX0, y0, w, h); break;
                case App.YAP: PhoneYap.Render(g, font, SX0, y0, w, h); break;
                case App.MEDIA: PhoneMedia.Render(g, font, SX0, y0, w, h); break;
                case App.FIND_MY: PhoneFindMy.Render(g, font, SX0, y0, w, h); break;
                case App.PHOTOS: PhonePhotos.Render(g, font, SX0, y0, w, h); break;
                case App.CLOCK: Clock(g); break;
                case App.FLAPPY: Flappy(g, partial); break;
                case App.WEATHER: Weather(g); break;
                case App.FLASHLIGHT: Flashlight(g); break;
                case App.GUIDE: PhoneGuide.Render(g, font, SX0, y0, w, h); break;
                case App.WORD: PhoneJollyWord.Render(g, font, SX0, y0, w, h); break;
                case App.SETTINGS: Settings(g, y0); break;
                default: Soon(g, app); break;
            }
        }

        static readonly float[][] FALLING = MakeFalling();

        static float[][] MakeFalling()
        {
            var r = new JavaRandom(2026);
            var f = new float[48][];
            for (int i = 0; i < f.Length; i++) f[i] = new[] { r.NextFloat(), r.NextFloat(), r.NextFloat() };
            return f;
        }

        static void Snow(Gui g, int flakes)
        {
            float t = Now % 1000000 / 50f, tall = SY1 - SY0 - 1;
            for (int i = 0; i < Mathf.Min(flakes, FALLING.Length); i++)
            {
                float[] f = FALLING[i];
                float fx = SX0 + 2 + f[0] * (SX1 - SX0 - 5) + Mathf.Sin(t * 0.05f + i) * 1.5f;
                float fy = SY0 + (t * (0.25f + f[2] * 0.3f) + f[1] * tall) % tall;
                Draw.Rect(g, fx, fy, fx + 1, fy + 1, 0x90FFFFFF);
            }
        }

        /// <summary>Round the pill at the top: the time on its left; signal and battery on its right.</summary>
        static void Status(Gui g)
        {
            Draw.RoundRect(g, W / 2f - 13, SY0 + 3.5f, 26, 7, 3.5f, 0xFF000000);
            Draw.RoundRect(g, W / 2f + 7.25f, SY0 + 5.75f, 2.5f, 2.5f, 1.25f, 0xFF0E1220);
            string time = ClockTime(World.dayTime);
            if (PhoneCall.InBackground)                             // on a call with the call behind: the clock on green
            {
                Draw.RoundRect(g, SX0 + 6.5f, SY0 + 2.75f, font.Width(time) * 0.75f + 5, 7, 3.5f, PhoneUi.GREEN);
            }
            g.Push();
            g.Translate(SX0 + 9, SY0 + 3.75f);
            g.Scale(0.75f, 0.75f);
            g.DrawString(font, time, 0, 0, 0xFFFFFFFF, false);
            g.Pop();
            int bars = 4;
            for (int i = 0; i < 4; i++)
            {
                float x = SX1 - 30 + i * 2, top = SY0 + 8.5f - (i + 1) * 1.25f;
                Draw.RoundRect(g, x, top, 1.25f, SY0 + 9.25f - top, 0.4f, i < bars ? 0xFFFFFFFF : 0x60FFFFFF);
            }
            float bx = SX1 - 19.5f, by = SY0 + 4.25f;
            Draw.RoundRect(g, bx, by, 10.5f, 5.25f, 1.5f, 0x70FFFFFF);
            Draw.RoundRect(g, bx + 0.75f, by + 0.75f, 9, 3.75f, 0.9f, 0xFFFFFFFF);
            Draw.RoundRect(g, bx + 11, by + 1.5f, 0.75f, 2.25f, 0.35f, 0x70FFFFFF);
        }

        public static string ClockTime(long dayTime)
        {
            string time = GameTime(dayTime);
            return time.EndsWith("M") ? time.Substring(0, time.Length - 3) : time;
        }

        public static string GameTime(long dayTime)
        {
            int t = (int)Phone.Mod(dayTime, 24000L);
            int h = (t / 1000 + 6) % 24, m = t % 1000 * 60 / 1000;
            if (Phone.clock24) return $"{h:00}:{m:00}";
            return $"{(h % 12 == 0 ? 12 : h % 12)}:{m:00} {(h < 12 ? "AM" : "PM")}";
        }

        const int ICON = 24;
        static float ringX = -1, ringY;
        static long ringAt;
        static int gridPage = -1;
        static long turnedAt;

        static float[] Cell(int i)
        {
            int local = i % HomePages.PER_PAGE, cols = HomePages.COLUMNS;
            float cellW = (SX1 - SX0) / (float)cols, cellH = Mathf.Min(40, (SOFT - TOP - 14) / (float)HomePages.ROWS);
            return new float[] { Draw.R(SX0 + (local % cols) * cellW + (cellW - ICON) / 2), Draw.R(TOP + 4 + (local / cols) * cellH) };
        }

        static void HomeGrid(Gui g)
        {
            int n = Phone.AppCount, page = HomePages.Page(Phone.home), pages = HomePages.Pages(n);
            float cellW = (SX1 - SX0) / (float)HomePages.COLUMNS;
            long now = Now;
            if (page != gridPage)
            {
                turnedAt = gridPage >= 0 && now - ringAt < 500 ? now : 0;
                gridPage = page;
                ringX = -1;
            }
            float t = Mathf.Clamp01((now - turnedAt) / OPEN_MS), e = 1 - (1 - t) * (1 - t) * (1 - t);
            g.Push();
            g.Translate((1 - e) * 14 * Phone.turned, 0);
            float[] to = Cell(Phone.home);
            float k = 1 - Mathf.Exp(-Mathf.Min(100, now - ringAt) / 1000f * 24);
            if (ringX < 0 || now - ringAt > 500) k = 1;
            ringAt = now;
            ringX += (to[0] - ringX) * k;
            ringY += (to[1] - ringY) * k;
            Draw.RoundRect(g, ringX - 1.5f, ringY - 1.5f, ICON + 3, ICON + 3, 7, 0xFFFFFFFF);
            for (int i = page * HomePages.PER_PAGE; i < page * HomePages.PER_PAGE + HomePages.OnPage(page, n); i++)
            {
                App app = (App)i;
                float[] at = Cell(i);
                int x = (int)at[0], y = (int)at[1];
                Texture ic = Icon(app);                                 // drawn at 96: 1:1 on the screen
                if (ic != null) g.Blit(ic, x, y, ICON, ICON, 0, 0, ic.width, ic.height, ic.width, ic.height);
                if (app == App.TEXTS && PhoneTexts.Unread() > 0) Draw.RoundRect(g, x + ICON - 5, y - 2, 7, 7, 3.5f, 0xFFE0392F);   // unread texts
                string title = Phone.Title(app);
                float size = Mathf.Min(0.62f, (cellW - 1) / font.Width(title));
                g.Push();
                g.Translate(x + ICON / 2f, y + ICON + 3);
                g.Scale(size, size);
                g.DrawCenteredString(font, title, 0, 0, i == Phone.home ? 0xFFFFFFFF : 0xFFD8DCE4);
                g.Pop();
            }
            g.Pop();
            if (t < 1) Cover(g, 1 - Mathf.Min(1, t / 0.7f));
            if (pages > 1)
            {
                float d = 3.5f, gap = 7, x0 = W / 2f - (pages - 1) * gap / 2f - d / 2;
                for (int p = 0; p < pages; p++) Draw.RoundRect(g, x0 + p * gap, SOFT - 9, d, d, d / 2, p == page ? 0xFFFFFFFF : 0x66FFFFFF);
            }
        }

        static Texture Icon(App app)
        {
            if (icons.TryGetValue(app, out Texture t)) return t;
            string name = app switch
            {
                App.TEXTS => "texts", App.PHONE => "phone", App.CAMERA => "camera", App.PHOTOS => "photos", App.MAPS => "maps",
                App.CLOCK => "clock", App.FLAPPY => "flappy", App.WEATHER => "weather", App.DISCORD => "discord", App.YAP => "dig",
                App.FLASHLIGHT => "flashlight", App.GUIDE => "guide", App.WORD => "jollyword", App.FIND_MY => "findmy",
                App.MEDIA => "media", _ => "settings",
            };
            return icons[app] = Resources.Load<Texture2D>("PiPhone/icons/" + name);
        }

        /// <summary>The keys along the bottom: Backspace's on the left, Enter's in the middle as a button, another on the right.</summary>
        static void SoftKeys(Gui g, App? app)
        {
            string left = app == null ? (PhoneCall.InBackground ? "⌫ Call" : "") : "⌫ Back", mid = app == null ? "⏎ Open" : "", right = "";
            uint accent = 0xFFFFFFFF;
            bool bar = app != null;
            if (PhoneTyping.active) return;                         // the box covers them
            if (PhoneCall.Showing)
            {
                bool ringing = PhoneCall.state == PhoneCall.RINGING, on = PhoneCall.state == PhoneCall.ACTIVE;
                left = PhoneCall.adding ? "⌫ Back" : ringing ? "⌫ Decline" : "⌫ End";
                mid = PhoneCall.adding ? "⏎ Add" : ringing ? "⏎ Answer" : on ? "↑ Speaker" : "";
                right = PhoneCall.adding || ringing ? "" : "→ Add";
                accent = PhoneUi.GREEN;
                bar = true;
            }
            else if (PhoneLock.locked)
            {
                left = right = "";
                mid = "";
                bar = false;
            }
            else if (app != null)
            {
                accent = LookOf(app.Value).accent;
                switch (app)
                {
                    case App.FLAPPY: mid = PhoneFlappy.running ? "" : "↑ Flap"; break;
                    case App.SETTINGS: right = "↔ Change"; break;
                    case App.TEXTS:
                        mid = PhoneTexts.composing || PhoneTexts.open != null ? "⏎ Write" : "⏎ Open";
                        right = PhoneTexts.open == null && !PhoneTexts.composing ? "→ New" : "";
                        break;
                    case App.PHONE: mid = "⏎ Call"; break;
                    case App.CAMERA:
                        left = PhoneCamera.justTaken != null ? "⌫ Keep" : "⌫ Back";
                        mid = PhoneCamera.justTaken != null ? "⏎ Send" : "⏎ Shoot";
                        right = PhoneCamera.justTaken != null ? "" : "↕ Flip";
                        break;
                    case App.MAPS: right = "↔ Zoom"; break;
                    case App.MEDIA:
                        mid = PhoneMedia.Mid();
                        right = PhoneMedia.Right();
                        break;
                    case App.DISCORD:
                        mid = "⏎ Write";
                        right = PhoneDiscord.bottomLink.Length > 0 ? "→ Open link" : "← Photo";
                        break;
                    case App.YAP:
                        bool inThread = PhoneYap.open != null;
                        mid = inThread ? "⏎ Reply" : "⏎ Open";
                        right = inThread ? (PhoneYap.open.mine ? "→ Delete" : "← Photo") : "→ Post";
                        break;
                    case App.FIND_MY: mid = PhoneFindMy.Mid(); break;
                    case App.PHOTOS:
                        mid = PhonePhotos.confirm ? "⏎ Send it" : "⏎ Send";
                        right = "↑ Wallpaper";
                        break;
                    case App.GUIDE:
                        mid = PhoneGuide.ShowingSpotted ? "⏎ Unmark" : "⏎ Spotted it";
                        right = "↔ Next";
                        break;
                    case App.FLASHLIGHT:
                        mid = PhoneFlashlight.on ? "⏎ Off" : "⏎ On";
                        right = "↔ Strobe";
                        break;
                    case App.WORD:
                        mid = PhoneJollyWord.view != 0 ? "↕ Boards" : PhoneJollyWord.Over() ? "↓ Scores" : "⏎ Type";
                        right = PhoneJollyWord.view != 0 ? "" : "→ NYT";
                        break;
                }
            }
            if (bar)
            {
                g.Fill(SX0, SOFT, SX1, SY1, 0xB4000000);
                Draw.Rect(g, SX0, SOFT - 0.25f, SX1, SOFT, 0x1CFFFFFF);
            }
            float size = PhoneUi.SMALL, pad = mid.Length == 0 ? 0 : 7, room = SX1 - SX0 - 8;
            float need = PhoneUi.Width(font, left, size) + PhoneUi.Width(font, mid, size) + pad + PhoneUi.Width(font, right, size)
                + (left.Length == 0 ? 0 : 3) + (right.Length == 0 ? 0 : 3);
            if (need > room) size *= room / need;
            float lw = PhoneUi.Width(font, left, size), mw = PhoneUi.Width(font, mid, size) + pad, rw = PhoneUi.Width(font, right, size);
            float ty = SOFT + 1.75f + (PhoneUi.SMALL - size) * 4;
            PhoneUi.Text(g, font, left, SX0 + 4, ty, size, PhoneUi.INK2);
            PhoneUi.Right(g, font, right, SX1 - 4, ty, size, PhoneUi.INK2);
            if (mid.Length > 0 && !bar)
            {
                PhoneUi.Center(g, font, mid, W / 2f, ty, 0.75f, PhoneUi.INK);
            }
            else if (mid.Length > 0)
            {
                float lo = SX0 + 4 + lw + (left.Length == 0 ? 0 : 3), hi = SX1 - 4 - rw - (right.Length == 0 ? 0 : 3);
                float mx = Mathf.Max(lo, Mathf.Min(hi - mw, W / 2f - mw / 2));
                bool light = (accent >> 16 & 0xFF) * 3 + (accent >> 8 & 0xFF) * 6 + (accent & 0xFF) > 1500;
                Draw.RoundRect(g, mx, SOFT + 0.75f, mw, 7.5f, 3.75f, accent);
                PhoneUi.Text(g, font, mid, mx + pad / 2, ty, size, light ? 0xFF101012 : 0xFFFFFFFF);
            }
            Draw.RoundRect(g, W / 2f - 15, SY1 - 3.5f, 30, 1.25f, 0.6f, 0xD8FFFFFF);
        }

        // ---- a note for a moment, over the bottom of the screen (the game puts these over Minecraft's hotbar) ----

        static string toast;
        static float toastAt;

        public static void Toast(string s)
        {
            toast = s;
            toastAt = Time.realtimeSinceStartup;
        }

        static void ToastNow(Gui g)
        {
            float age = Time.realtimeSinceStartup - toastAt;
            if (string.IsNullOrEmpty(toast) || age > 2.6f) return;
            float a = Mathf.Clamp01((2.6f - age) / 0.4f) * Mathf.Clamp01(age / 0.12f);
            float w = SX1 - SX0 - 12, size = PhoneUi.SMALL;
            var lines = font.Split(toast, (int)((w - 8) / size));
            float h = lines.Count * (9 * size + 1) + 5, y = SOFT - 6 - h;
            Draw.RoundRect(g, SX0 + 6, y, w, h, 4, PhoneUi.Alpha(0xFF2C2C30, Draw.R(240 * a)));
            PhoneUi.Wrap(g, font, toast, W / 2f, y + 3, size, PhoneUi.Alpha(0xFFFFFFFF, Draw.R(255 * a)), w - 8);
        }

        // ---- apps ----

        static readonly string[] MOONS = { "Full moon", "Waning gibbous", "Last quarter", "Waning crescent", "New moon", "Waxing crescent",
            "First quarter", "Waxing gibbous" };

        static void Clock(Gui g)
        {
            long dayTime = World.dayTime;
            int t = (int)Phone.Mod(dayTime, 24000L);
            float hours = (t / 1000f + 6) % 24, minutes = t % 1000 * 60 / 1000f;
            float cx = W / 2f, cy = TOP + 34, r = 29;
            PhoneUi.Circle(g, cx, cy, r, PhoneUi.CARD);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30 * Mathf.Deg2Rad;
                float c = Mathf.Cos(a), s = Mathf.Sin(a), inner = i % 3 == 0 ? r - 6.5f : r - 4.5f;
                Draw.Line(g, cx + c * inner, cy + s * inner, cx + c * (r - 2.5f), cy + s * (r - 2.5f), i % 3 == 0 ? 1 : 0.6f, i % 3 == 0 ? PhoneUi.INK : PhoneUi.INK3);
            }
            float ha = (hours % 12 / 12 * 360 - 90) * Mathf.Deg2Rad, ma = (minutes / 60 * 360 - 90) * Mathf.Deg2Rad;
            Draw.Line(g, cx, cy, cx + Mathf.Cos(ha) * 14, cy + Mathf.Sin(ha) * 14, 2, PhoneUi.INK);
            Draw.Line(g, cx, cy, cx + Mathf.Cos(ma) * 22, cy + Mathf.Sin(ma) * 22, 1.25f, PhoneUi.INK);
            PhoneUi.Circle(g, cx, cy, 2, PhoneUi.ORANGE);
            PhoneUi.Circle(g, cx, cy, 0.75f, 0xFF000000);
            PhoneUi.Center(g, font, GameTime(dayTime), cx, cy + r + 5, 1.5f, PhoneUi.INK);
            PhoneUi.Center(g, font, "Day " + (dayTime / 24000 + 1), cx, cy + r + 20, PhoneUi.BODY, PhoneUi.INK2);
            float x = SX0 + 6, w = SX1 - SX0 - 12, y = cy + r + 30;
            PhoneUi.Card(g, x, y, w, 19);
            int phase = World.MoonPhase;
            PhoneUi.Text(g, font, "Moon", x + 5, y + 3, PhoneUi.TINY, PhoneUi.INK3);
            PhoneUi.Text(g, font, MOONS[phase], x + 5, y + 9, PhoneUi.BODY, PhoneUi.INK, w - 26);
            float mx = x + w - 11, my = y + 9.5f, mr = 5.5f;
            if (phase == 4)
            {
                PhoneUi.Ring(g, mx, my, mr - 0.4f, 0.6f, 0xFF5A5A5E);
            }
            else
            {
                PhoneUi.Circle(g, mx, my, mr, 0xFFDDE3EC);
                if (phase != 0)
                {
                    float off = phase < 4 ? (1 - phase / 4f) * 2 * mr : -(phase - 4) / 4f * 2 * mr;
                    PhoneUi.Circle(g, mx + off, my, mr + 0.3f, PhoneUi.CARD);
                }
            }
            y += 22;
            PhoneUi.Card(g, x, y, w, 19);
            System.DateTime now = System.DateTime.Now;
            PhoneUi.Text(g, font, "Your time", x + 5, y + 3, PhoneUi.TINY, PhoneUi.INK3);
            PhoneUi.Text(g, font, now.ToString(Phone.clock24 ? "HH:mm" : "h:mm tt", System.Globalization.CultureInfo.InvariantCulture), x + 5, y + 9, PhoneUi.BODY, PhoneUi.INK);
            PhoneUi.Right(g, font, now.ToString("ddd d MMM", System.Globalization.CultureInfo.InvariantCulture), x + w - 5, y + 9.5f, PhoneUi.SMALL, PhoneUi.INK2);
            System.DateTime today = now.Date, xmas = new System.DateTime(today.Year, 12, 25);
            if (today > xmas) xmas = xmas.AddYears(1);
            int days = (int)(xmas - today).TotalDays;
            y += 23;
            Draw.RoundRect(g, x, y, w, 11, 5.5f, 0xFFB3202E);
            PhoneUi.Center(g, font, days == 0 ? "Merry Christmas!" : days + (days == 1 ? " day" : " days") + " to Christmas", cx, y + 3, PhoneUi.SMALL, PhoneUi.INK);
        }

        static void Flappy(Gui g, float partial)
        {
            int x = SX0, y = CONTENT;
            PhoneFlappy.Render(g, x, y, partial);
            if (!PhoneFlappy.running)
            {
                float mid = y + PhoneFlappy.H / 2f - 14;
                string head = PhoneFlappy.dead ? "Game over" : PhoneFlappy.started ? "Paused" : "Best " + Phone.flappyBest;
                string under = PhoneFlappy.dead ? "Best " + Phone.flappyBest : "";
                Draw.RoundRect(g, W / 2f - 30, mid - 12, 60, under.Length == 0 ? 18 : 26, 6, 0xD8101418);
                PhoneUi.Center(g, font, head, W / 2f, mid - 7, PhoneUi.HEAD, PhoneUi.INK);
                PhoneUi.Center(g, font, under, W / 2f, mid + 3.5f, PhoneUi.SMALL, PhoneUi.INK2);
            }
        }

        static uint[] Sky()
        {
            int t = (int)Phone.Mod(World.dayTime, 24000L), fall = World.Falling;
            bool night = t >= 13000 && t < 23000, low = t >= 11800 && t < 13000 || t >= 23000;
            return fall >= 3 ? new uint[] { 0xFF1B1930, 0xFF484462 }
                : fall == 2 ? (night ? new uint[] { 0xFF1E2A3E, 0xFF55667E } : new uint[] { 0xFF5A6E88, 0xFFA7BACE })
                : fall == 1 ? (night ? new uint[] { 0xFF161D28, 0xFF3A4656 } : new uint[] { 0xFF3A4A5C, 0xFF6C7C8E })
                : night ? new uint[] { 0xFF070B1E, 0xFF232C55 }
                : low ? new uint[] { 0xFF2C3F7C, 0xFFE0875E }
                : new uint[] { 0xFF2472D0, 0xFF7DB6EE };
        }

        static void Weather(Gui g)
        {
            int fall = World.Falling, t = (int)Phone.Mod(World.dayTime, 24000L);
            bool night = t >= 13000 && t < 23000;
            float ticks = Phone.ticks;
            if (night && fall == 0)
            {
                var stars = new JavaRandom(11);
                for (int i = 0; i < 30; i++)
                {
                    float sx = SX0 + 3 + stars.NextInt(SX1 - SX0 - 6), sy = SY0 + 2 + stars.NextInt(110), size = stars.NextInt(3) == 0 ? 1 : 0.6f;
                    Draw.Rect(g, sx, sy, sx + size, sy + size, PhoneUi.Alpha(0xFFFFFF, 70 + stars.NextInt(150)));
                }
            }
            float left = SX0 + 12, span = SX1 - SX0 - 24, baseY = TOP + 88, rise = 24;
            for (int i = 0; i <= 24; i++)
            {
                float f = i / 24f, px = left + span * f, py = baseY - Mathf.Sin(Mathf.PI * f) * rise;
                Draw.Rect(g, px - 0.25f, py - 0.25f, px + 0.5f, py + 0.5f, 0x50FFFFFF);
            }
            Draw.Rect(g, SX0 + 6, baseY + 0.5f, SX1 - 6, baseY + 0.75f, 0x60FFFFFF);
            if (fall == 0)
            {
                bool sun = !night;
                float f = sun ? Phone.Mod(t + 1000, 24000) / 14000f : (t - 13000) / 10000f;
                float px = left + span * f, py = baseY - Mathf.Sin(Mathf.PI * f) * rise;
                if (sun)
                {
                    Draw.Rect(g, px - 5.5f, py - 5.5f, px + 5.5f, py + 5.5f, 0x40FFE27A);
                    Draw.Rect(g, px - 3.5f, py - 3.5f, px + 3.5f, py + 3.5f, 0xFFFFDC55);
                }
                else
                {
                    Draw.Rect(g, px - 3, py - 3, px + 3, py + 3, 0xFFE4EAF2);
                    Draw.Rect(g, px - 2, py - 1.5f, px - 0.5f, py, 0xFFBCC5D2);
                    Draw.Rect(g, px + 0.5f, py + 0.5f, px + 2, py + 2, 0xFFBCC5D2);
                }
            }
            else
            {
                uint cloud = fall >= 3 ? 0xFF6A6884 : night ? 0xFF8C99AC : 0xFFE9EEF4;
                for (int i = 0; i < 2; i++)
                {
                    float px = SX0 + 8 + Phone.Mod((long)(ticks * (0.02f + i * 0.012f)) + i * 47, 60L), py = baseY - 20 + i * 9;
                    Draw.RoundRect(g, px, py + 3, 22, 6, 3, cloud);
                    PhoneUi.Circle(g, px + 7, py + 3, 4, cloud);
                    PhoneUi.Circle(g, px + 13.5f, py + 1.5f, 5, cloud);
                }
            }
            if (fall == 2 || fall == 4) Snow(g, fall == 4 ? 46 : 30);
            string nowText = fall == 0 ? (night ? "Clear night" : "Clear") : fall == 2 ? "Snowing" : fall == 4 ? "Blizzard" : fall == 3 ? "Thunderstorm" : "Raining";
            float temp = World.TEMPERATURE;
            PhoneUi.Center(g, font, World.biome, W / 2f, TOP + 4, PhoneUi.HEAD, PhoneUi.INK, SX1 - SX0 - 10);
            string degrees = Draw.R(temp * 20).ToString();
            float dw = PhoneUi.Width(font, degrees, 3);
            PhoneUi.Text(g, font, degrees, W / 2f - dw / 2, TOP + 14, 3, PhoneUi.INK);
            PhoneUi.Text(g, font, "°", W / 2f + dw / 2, TOP + 14, 3, PhoneUi.INK);
            PhoneUi.Center(g, font, nowText, W / 2f, TOP + 43, PhoneUi.HEAD, 0xE8FFFFFF);
            string feel = temp < 0.15f ? "Freezing" : temp < 0.5f ? "Cold" : temp < 0.95f ? "Mild" : temp < 1.5f ? "Warm" : "Hot";
            var rows = new List<string[]> { new[] { "Feels", feel } };
            bool light = t < 12542 || t >= 23460;
            int until = light ? (int)Phone.Mod(12542 - t, 24000) : 23460 - t, seconds = until / 20;
            rows.Add(new[] { light ? "Dark" : "Light", "in " + (seconds >= 60 ? (seconds + 59) / 60 + " min" : seconds + " s") });
            rows.Add(new[] { "Falls here", "Snow" });
            float x = SX0 + 6, w = SX1 - SX0 - 12, y = baseY + 7, rowH = 13;
            Draw.RoundRect(g, x, y, w, rows.Count * rowH, 5, 0x38000000);
            for (int i = 0; i < rows.Count; i++)
            {
                float ry = y + i * rowH;
                if (i > 0) Draw.Rect(g, x + 5, ry, x + w - 5, ry + 0.25f, 0x30FFFFFF);
                PhoneUi.Text(g, font, rows[i][0], x + 5, ry + 4, PhoneUi.SMALL, 0xD0FFFFFF);
                PhoneUi.Right(g, font, rows[i][1], x + w - 5, ry + 4, PhoneUi.SMALL, PhoneUi.INK);
            }
        }

        static void Settings(Gui g, int y0)
        {
            string[][] rows = { new[] { "Wallpaper", Phone.wallpaper < Phone.WALLPAPERS.Length ? Phone.WALLPAPERS[Phone.wallpaper] : "Your photo" }, new[] { "Clock", Phone.clock24 ? "24 hour" : "12 hour" },
                new[] { "View", Phone.view == View.HAND ? "In hand" : "Flat" } };
            uint[] tints = { PhoneUi.BLUE, PhoneUi.ORANGE, PhoneUi.GREEN };
            float x = SX0 + 5, w = SX1 - SX0 - 10, top = y0 + 3, rowH = 16;
            PhoneUi.Card(g, x, top, w, rows.Length * rowH);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = top + i * rowH;
                bool picked = i == Phone.row;
                if (picked) PhoneUi.Picked(g, x + 1, y + 1, w - 2, rowH - 2);
                else if (i > 0 && i - 1 != Phone.row) PhoneUi.Hairline(g, x + 17, x + w, y);
                float ix = x + 4, iy = y + 3.5f;
                Draw.RoundRect(g, ix, iy, 9, 9, 2.5f, tints[i]);
                if (i == 0)
                {
                    PhoneUi.Circle(g, ix + 6.25f, iy + 2.75f, 1.25f, 0xFFFFFFFF);
                    Draw.RoundRect(g, ix + 1.5f, iy + 5, 6, 2.5f, 1, 0xFFFFFFFF);
                }
                else if (i == 1)
                {
                    PhoneUi.Ring(g, ix + 4.5f, iy + 4.5f, 2.9f, 0.6f, 0xFFFFFFFF);
                    Draw.Line(g, ix + 4.5f, iy + 4.5f, ix + 4.5f, iy + 2.75f, 0.6f, 0xFFFFFFFF);
                    Draw.Line(g, ix + 4.5f, iy + 4.5f, ix + 6, iy + 4.5f, 0.6f, 0xFFFFFFFF);
                }
                else
                {
                    Draw.RoundRect(g, ix + 2.5f, iy + 1.25f, 4, 6.5f, 1, 0xFFFFFFFF);
                    Draw.Rect(g, ix + 3.25f, iy + 2.25f, ix + 5.75f, iy + 6.25f, tints[i]);
                }
                PhoneUi.Text(g, font, rows[i][0], x + 17, y + 5, PhoneUi.BODY, PhoneUi.INK);
                PhoneUi.Right(g, font, rows[i][1], x + w - 5, y + 5.5f, PhoneUi.SMALL, picked ? PhoneUi.INK : PhoneUi.INK2);
            }
            float ny = top + rows.Length * rowH + 5;
            ny = PhoneUi.WrapLeft(g, font, "Dye the phone to change its color.", x + 4, ny, PhoneUi.TINY + 0.05f, PhoneUi.INK3, w - 8) + 2;
            PhoneUi.WrapLeft(g, font, "In Photos, ↑ makes a photo the wallpaper.", x + 4, ny, PhoneUi.TINY + 0.05f, PhoneUi.INK3, w - 8);
        }

        static void Flashlight(Gui g)
        {
            bool lit = PhoneFlashlight.on;
            float cx = W / 2f, cy = TOP + 62, r = 25;
            if (lit)
            {
                for (int i = 14; i >= 1; i--) PhoneUi.Circle(g, cx, cy, r + i * 3.2f, 0x09FFE9A8);
            }
            PhoneUi.Circle(g, cx, cy, r, lit ? 0xFFFFF6DC : PhoneUi.CARD);
            if (!lit) PhoneUi.Ring(g, cx, cy, r - 0.4f, 0.6f, 0xFF3A3A3E);
            uint ink = lit ? 0xFF1A1C20 : 0xFFE8E8EC, hole = lit ? 0xFFFFF6DC : PhoneUi.CARD;
            Draw.RoundRect(g, cx - 6, cy - 12, 12, 5, 1.2f, ink);
            Draw.Rect(g, cx - 4, cy - 7, cx + 4, cy - 4, ink);
            Draw.RoundRect(g, cx - 3.5f, cy - 4, 7, 16, 1.5f, ink);
            Draw.RoundRect(g, cx - 1.25f, cy, 2.5f, 3.5f, 1.25f, hole);
            float x = SX0 + 6, w = SX1 - SX0 - 12, y = SOFT - 30;
            PhoneUi.Card(g, x, y, w, 16);
            PhoneUi.Text(g, font, "Strobe", x + 6, y + 5, PhoneUi.BODY, PhoneUi.INK);
            PhoneUi.Toggle(g, x + w - 22, y + 3, PhoneFlashlight.strobe, PhoneUi.GREEN);
        }

        static void Soon(Gui g, App app)
        {
            PhoneUi.Center(g, font, Phone.Title(app), W / 2f, CONTENT + 34, PhoneUi.HEAD, PhoneUi.INK);
            PhoneUi.Center(g, font, "Coming soon", W / 2f, CONTENT + 46, PhoneUi.SMALL, PhoneUi.INK2);
        }

        // ---- the flat phone ----

        /// <summary>
        /// The flat phone (Settings, View: Flat): the screen's picture cut to the display's round corners, a row at a time,
        /// and the case over it (frame.png, dyed), drawn W by H.
        /// </summary>
        public static void Flat(Gui g, Texture screen, uint body)
        {
            int h = SY1 - SY0, r = Mathf.CeilToInt(CORNER);
            for (int j = 0; j < r; j++)
            {
                float dy = CORNER - j - 0.5f;
                int inset = Mathf.FloorToInt(CORNER - Mathf.Sqrt(Mathf.Max(0, CORNER * CORNER - dy * dy)));
                Strip(g, screen, inset, j, 1);
                Strip(g, screen, inset, h - 1 - j, 1);
            }
            Strip(g, screen, 0, r, h - 2 * r);
            g.SetColor((body >> 16 & 0xFF) / 255f, (body >> 8 & 0xFF) / 255f, (body & 0xFF) / 255f, 1);
            g.Blit(frame, 0, 0, W, H, 0, 0, 400, 800, 400, 800);
            g.SetColor(1, 1, 1, 1);
        }

        static void Strip(Gui g, Texture screen, int inset, int row, int rows)
        {
            int px = 4, w = SX1 - SX0 - 2 * inset, tw = (SX1 - SX0) * px, th = (SY1 - SY0) * px;
            g.Blit(screen, SX0 + inset, SY0 + row, w, rows, inset * px, row * px, w * px, rows * px, tw, th);
        }
    }
}
