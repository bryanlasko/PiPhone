using UnityEngine;

namespace PiPhone
{
    /// <summary>The phone's apps, in the home screen's order (page by page, row by row), as in the game (PhoneClient.App).</summary>
    public enum App { TEXTS, PHONE, CAMERA, PHOTOS, MAPS, CLOCK, WEATHER, FLASHLIGHT, SETTINGS, DISCORD, YAP, GUIDE, FLAPPY, WORD, FIND_MY, MEDIA }

    public enum View { HAND, FLAT }

    /// <summary>
    /// The phone's state and its keys (the game's PhoneClient): the app open, the one picked on the home screen, the
    /// settings, and what the arrows, Enter and Backspace do. Ticks 20 times a second, as the game does.
    /// </summary>
    public static class Phone
    {
        public static readonly string[] WALLPAPERS = { "Titanium", "Aurora", "Holly", "Midnight", "Snowfall" };
        public const uint DEFAULT_COLOR = 0x4A556B;                 // blue titanium, undyed (Phone.DEFAULT_COLOR)

        public static App? open;                                    // the app open, or null: the home screen
        public static int home;                                     // the app picked on the home screen
        public static int turned;                                   // the way the home screen last turned a page
        public static int row;                                      // the row picked in a list (Settings)
        public static int wallpaper;                                // one of WALLPAPERS, or WALLPAPERS.Length: your photo
        public static string wallpaperPhoto = "";                   // that photo's file
        public static bool clock24 = true;
        public static View view = View.HAND;
        public static int flappyBest;
        public static int ticks;
        public static uint color = 0xFF000000 | DEFAULT_COLOR;      // the phone's dye
        public static bool away;                                    // put away (it locks)
        public static float outNow = 1, outBefore = 1;              // how far up it is, this tick and last

        public static string Title(App a) => a switch
        {
            App.TEXTS => "Texts", App.PHONE => "Phone", App.CAMERA => "Camera", App.PHOTOS => "Photos", App.MAPS => "Maps",
            App.CLOCK => "Clock", App.WEATHER => "Weather", App.FLASHLIGHT => "Flashlight", App.SETTINGS => "Settings",
            App.DISCORD => "Discord", App.YAP => "The Dig", App.GUIDE => "Field Guide", App.FLAPPY => "Flappy Robin",
            App.WORD => "Jolly Word", App.FIND_MY => "Find My", _ => "Media",
        };

        public static int AppCount => System.Enum.GetValues(typeof(App)).Length;

        public static void Load()
        {
            wallpaperPhoto = PlayerPrefs.GetString("wallpaperPhoto", "");
            wallpaper = Mathf.Clamp(PlayerPrefs.GetInt("wallpaper", 0), 0, WALLPAPERS.Length - (wallpaperPhoto.Length == 0 ? 1 : 0));
            clock24 = PlayerPrefs.GetInt("clock24", 1) == 1;
            view = PlayerPrefs.GetInt("view", 0) == 1 ? View.FLAT : View.HAND;
            flappyBest = PlayerPrefs.GetInt("flappyBest", 0);
            color = 0xFF000000 | (uint)PlayerPrefs.GetInt("color", (int)DEFAULT_COLOR);
            PhoneFindMy.Load();
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("wallpaper", wallpaper);
            PlayerPrefs.SetString("wallpaperPhoto", wallpaperPhoto);
            PlayerPrefs.SetInt("clock24", clock24 ? 1 : 0);
            PlayerPrefs.SetInt("view", view == View.FLAT ? 1 : 0);
            PlayerPrefs.SetInt("flappyBest", flappyBest);
            PlayerPrefs.SetInt("color", (int)(color & 0xFFFFFF));
            PlayerPrefs.Save();
        }

        public static void Tick()
        {
            ticks++;
            World.Tick();
            outBefore = outNow;
            outNow = Mathf.Clamp01(outNow + (away ? -0.25f : 0.25f));
            PhoneLock.Tick(away);
            PhoneFlappy.Tick();
            Contacts.Tick();
            Friends.Tick();
            PhoneCall.Tick();
            PhoneDiscord.Tick();
            PhoneYap.Tick();
            PhoneMedia.Tick();
        }

        public static void Click() => Sfx.Play(Sfx.Hat, 1.8f, 0.35f);

        /// <summary>Tab: put the phone away (it locks) or take it out.</summary>
        public static void PutAway()
        {
            away = !away;
            if (away && open == App.FLAPPY) PhoneFlappy.Pause();
            Click();
        }

        // ---- keys ----

        public enum Key { UP, DOWN, LEFT, RIGHT, SELECT, BACK }

        public static void Press(Key key, bool repeat)
        {
            if (away) return;
            if (PhoneTyping.active) return;                         // the keys are the box's (PiPhoneApp sends them there)
            if (repeat && open == App.FLAPPY) return;               // one flap a press
            if (PhoneCall.Showing)                                  // a call, over everything: Enter answers, Backspace ends
            {
                if (!repeat)
                {
                    PhoneCall.Key(key == Key.LEFT ? -1 : key == Key.RIGHT ? 1 : 0, key == Key.UP ? -1 : key == Key.DOWN ? 1 : 0,
                        key == Key.SELECT, key == Key.BACK);
                }
                return;
            }
            if (PhoneLock.locked)
            {
                if (key == Key.UP && !repeat) PhoneLock.FaceId();
                return;
            }
            switch (key)
            {
                case Key.UP: Move(0, -1); break;
                case Key.DOWN: Move(0, 1); break;
                case Key.LEFT: Move(-1, 0); break;
                case Key.RIGHT: Move(1, 0); break;
                case Key.SELECT: if (!repeat) Select(); break;
                case Key.BACK: if (!repeat) Back(); break;
            }
        }

        static void Move(int dx, int dy)
        {
            if (open == null)
            {
                int was = home;
                home = HomePages.Move(home, AppCount, dx, dy);
                if (HomePages.Page(home) != HomePages.Page(was)) turned = dx;
                Click();
                return;
            }
            switch (open)
            {
                case App.PHONE:
                    if (dy != 0) PhoneTexts.Move(PhoneCall.Callable(), dy);
                    break;
                case App.TEXTS:
                    if (dy != 0) PhoneTexts.Move(PhoneTexts.Shown(), dy);
                    else if (dx > 0 && PhoneTexts.open == null && !PhoneTexts.composing) PhoneTexts.Compose();
                    break;
                case App.CAMERA: PhoneCamera.Move(dx, dy); break;
                case App.MAPS: if (dx != 0) PhoneMap.Zoom(dx); break;
                case App.DISCORD:
                    if (dy != 0) PhoneDiscord.Scroll(-dy);
                    else if (dx < 0) PhoneDiscord.PickPhoto();
                    else PhoneDiscord.OpenLink();
                    break;
                case App.YAP: PhoneYap.Move(dx, dy); break;
                case App.MEDIA: PhoneMedia.Move(dx, dy); break;
                case App.FIND_MY: PhoneFindMy.Move(dx, dy); break;
                case App.PHOTOS: PhonePhotos.Move(dx, dy); break;
                case App.GUIDE: PhoneGuide.Move(dx, dy); break;
                case App.FLAPPY:
                    if (dy < 0) PhoneFlappy.Flap();
                    break;
                case App.FLASHLIGHT:
                    if (dx != 0) PhoneFlashlight.ToggleStrobe();
                    break;
                case App.WORD:
                    PhoneJollyWord.Move(dx, dy);
                    break;
                case App.SETTINGS:
                    if (dy != 0)
                    {
                        row = (row + dy + 3) % 3;
                        Click();
                    }
                    else
                    {
                        Change(dx);
                        Click();
                    }
                    break;
            }
        }

        static void Select()
        {
            if (open == null && (App)home == App.PHONE && PhoneCall.OnCall)
            {
                PhoneCall.behind = false;                           // the Phone app on a call: back to the call
                Click();
                return;
            }
            if (open == null)
            {
                open = (App)home;
                row = 0;
                Click();
                if (open == App.WORD) PhoneJollyWord.Opened();
                if (open == App.TEXTS || open == App.PHONE) PhoneTexts.Opened();
                if (open == App.CAMERA) PhoneCamera.Opened();
                if (open == App.PHOTOS) PhonePhotos.Opened();
                if (open == App.FIND_MY) PhoneFindMy.Opened();
                if (open == App.DISCORD) PhoneDiscord.Opened();
                if (open == App.YAP) PhoneYap.Opened();
                return;
            }
            switch (open)
            {
                case App.TEXTS: PhoneTexts.Enter(); break;
                case App.CAMERA: PhoneCamera.Enter(); break;
                case App.PHOTOS: PhonePhotos.Enter(); break;
                case App.FIND_MY: PhoneFindMy.Enter(); break;
                case App.DISCORD: PhoneDiscord.Write(); break;
                case App.YAP: PhoneYap.Enter(); break;
                case App.MEDIA: PhoneMedia.Enter(); break;
                case App.GUIDE: PhoneGuide.Enter(); break;
                case App.PHONE:
                    var list = PhoneCall.Callable();
                    if (list.Count > 0) PhoneTexts.Call(list[Mathf.Min(PhoneTexts.row, list.Count - 1)]);
                    break;
                case App.FLAPPY: PhoneFlappy.Flap(); break;
                case App.FLASHLIGHT: PhoneFlashlight.Toggle(); break;
                case App.WORD: PhoneJollyWord.Enter(); break;
                case App.SETTINGS:
                    Change(1);
                    Click();
                    break;
            }
        }

        static void Back()
        {
            if (open == App.WORD && PhoneJollyWord.Back() || open == App.TEXTS && PhoneTexts.Back()
                || open == App.CAMERA && PhoneCamera.Back() || open == App.PHOTOS && PhonePhotos.Back()
                || open == App.FIND_MY && PhoneFindMy.Back() || open == App.YAP && PhoneYap.Back())
            {
                Click();
            }
            else if (open != null)
            {
                if (open == App.FLAPPY) PhoneFlappy.Pause();
                open = null;
                Click();
            }
            else if (PhoneCall.InBackground)                        // on the home screen: back to the call
            {
                PhoneCall.behind = false;
                Click();
            }
        }

        /// <summary>Settings: the row picked, one step left or right.</summary>
        static void Change(int d)
        {
            switch (row)
            {
                case 0: wallpaper = Mod(wallpaper + d, WALLPAPERS.Length + (wallpaperPhoto.Length == 0 ? 0 : 1)); break;
                case 1: clock24 = !clock24; break;
                default: view = view == View.HAND ? View.FLAT : View.HAND; break;
            }
            Save();
        }

        public static int Mod(int a, int n) => ((a % n) + n) % n;
        public static long Mod(long a, long n) => ((a % n) + n) % n;
    }

    /// <summary>The home screen's pages: 3 across, 4 down, and how the arrows move across them (the game's HomePages).</summary>
    public static class HomePages
    {
        public const int COLUMNS = 3, ROWS = 4, PER_PAGE = COLUMNS * ROWS;

        public static int Pages(int n) => Mathf.Max(1, (n + PER_PAGE - 1) / PER_PAGE);
        public static int Page(int app) => app / PER_PAGE;
        public static int OnPage(int p, int n) => Mathf.Min(PER_PAGE, n - p * PER_PAGE);

        public static int Move(int home, int n, int dx, int dy)
        {
            int p = Page(home), count = OnPage(p, n), local = home % PER_PAGE, col = local % COLUMNS, row = local / COLUMNS;
            if (dx != 0)
            {
                int c = col + dx;
                if (c >= 0 && c < RowLength(count, row)) return p * PER_PAGE + row * COLUMNS + c;
                int q = Phone.Mod(p + dx, Pages(n)), there = OnPage(q, n);
                int r = Mathf.Min(row, (there - 1) / COLUMNS);
                return q * PER_PAGE + r * COLUMNS + (dx > 0 ? 0 : RowLength(there, r) - 1);
            }
            int rows = (count + COLUMNS - 1) / COLUMNS;
            do
            {
                row = Phone.Mod(row + dy, rows);
            } while (row * COLUMNS + col >= count);
            return p * PER_PAGE + row * COLUMNS + col;
        }

        static int RowLength(int count, int row) => Mathf.Min(COLUMNS, count - row * COLUMNS);
    }

    /// <summary>
    /// The world the phone is in, standing in for Minecraft's: its clock (a day is 24000 ticks, 20 a second, 0 is
    /// 6 AM), the moon, and the weather where you stand. Holly Jolly Craft's land is all snowy (its winter worldgen),
    /// so it snows now and then, on Snowy Plains, at the game's freezing temperature.
    /// </summary>
    public static class World
    {
        public static long dayTime = 0;
        public static bool raining;
        public static string biome = "Snowy Plains";
        public const float TEMPERATURE = 0f;                         // the pack's snowy land (build_worldgen.py SNOW_TEMP)
        static int weatherTicks = 20 * 60 * 3;

        public static void Tick()
        {
            dayTime++;
            if (--weatherTicks <= 0)
            {
                raining = !raining;
                weatherTicks = 20 * 60 * (raining ? 2 : 4);
            }
        }

        public static int MoonPhase => (int)Phone.Mod(dayTime / 24000, 8);

        /// <summary>0 nothing, 2 snow (snowy land: never rain), as the game's PhoneHud.falling.</summary>
        public static int Falling => raining ? 2 : 0;
    }

    /// <summary>The Flashlight app's state: on or off, and Strobe (off takes Strobe off too, as in the game).</summary>
    public static class PhoneFlashlight
    {
        public static bool on, strobe;
        const int STROBE_TICKS = 2;

        public static void Toggle()
        {
            on = !on;
            if (!on) strobe = false;
            Phone.Click();
        }

        public static void ToggleStrobe()
        {
            strobe = !strobe;
            if (strobe) on = true;
            Phone.Click();
        }

        /// <summary>Whether the light is lit right now (the game's Flashlight.lit).</summary>
        public static bool Lit => on && (!strobe || Phone.Mod(World.dayTime / STROBE_TICKS, 2) == 0);
    }
}
