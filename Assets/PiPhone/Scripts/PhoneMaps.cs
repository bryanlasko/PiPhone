using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Which way things are: the way the phone points (its back, as a phone's compass does: turn it with the mouse),
    /// the way from you to a place, how far (the game's Bearing). Meters; x east, z north; degrees clockwise from north.
    /// </summary>
    public static class Bearing
    {
        public static float heading;                                // set by PiPhoneApp as the phone turns

        public static float YawTo(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;

        /// <summary>How far right of straight ahead a place is, -180 to 180.</summary>
        public static float Turn(float x, float z) => Mathf.DeltaAngle(heading, YawTo(x, z));

        static readonly string[] POINTS = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };

        public static string Point(float yaw) => POINTS[Phone.Mod(Mathf.RoundToInt(yaw / 45), 8)];

        public static string Distance(float m) => m < 1000 ? Mathf.RoundToInt(m) + " m" : (m / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";

        /// <summary>An arrow pointing turn degrees right of straight up, centered on x, y, 7 high at size 1 (the game's FindMy.arrow).</summary>
        public static void Arrow(Gui g, float x, float y, float turn, float size, uint color)
        {
            g.Push();
            g.Translate(x, y);
            g.Rotate(turn);
            g.Scale(size, size);
            g.Fill(-1, -1, 1, 4, color);
            g.Fill(-3, -1, 3, 0, color);
            g.Fill(-2, -2, 2, -1, color);
            g.Fill(-1, -4, 1, -2, color);
            g.Pop();
        }
    }

    /// <summary>
    /// The Maps app. In the game it is the Minecraft land round you from above, in map colors, north up; here it is the
    /// snowy town round your house (made up, the same every time): streets, houses, a frozen lake with an ice rink, a
    /// tree farm, pine woods. You're the arrow, turning as the phone turns; friends who share where they are (Find My)
    /// show as their faces. Left and right zoom; a sheet under it says where you are and which way you face.
    /// </summary>
    public static class PhoneMap
    {
        public const int CELLS = 44, PX = 2;
        static readonly float[] STEPS = { 4, 8, 16 };               // meters a cell
        static readonly string[] ZOOM_NAMES = { "Streets", "Town", "Around town" };
        static int zoom = 1, built = -1;
        static Texture2D map;

        public static void Zoom(int d)
        {
            int z = Mathf.Clamp(zoom + d, 0, STEPS.Length - 1);
            if (z != zoom)
            {
                zoom = z;
                Phone.Click();
            }
        }

        public static float Step => STEPS[zoom];

        // ---- the town ----

        static float Hash(int x, int z)
        {
            uint h = (uint)(x * 374761393 + z * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        const float STREET_Z = 120, STREET_X = 150, ROAD = 7;

        /// <summary>The color of the land at x, z (meters).</summary>
        public static uint Land(float x, float z)
        {
            float shade = Mathf.PerlinNoise(x * 0.01f + 50, z * 0.01f + 50);
            uint snow = PhoneUi.Mix(0xFFE6ECF3, 0xFFF8FAFC, shade);
            // the frozen lake, the rink on it
            float lx = (x + 130) / 75, lz = (z - 215) / 48;
            if (lx * lx + lz * lz < 1)
            {
                if (Mathf.Abs(x + 120) < 18 && Mathf.Abs(z - 220) < 10) return 0xFFF4FBFF;
                return lx * lx + lz * lz > 0.82f ? 0xFF9EC3DA : 0xFFB9D7EA;
            }
            // the tree farm: rows of little trees
            if (Mathf.Abs(x - 520) < 75 && Mathf.Abs(z + 80) < 50)
            {
                return Phone.Mod(Mathf.FloorToInt(x / 6), 2) == 0 && Phone.Mod(Mathf.FloorToInt(z / 6), 2) == 0 ? 0xFF2E6B3C : 0xFFDDE7DF;
            }
            bool town = Mathf.Abs(x) < 420 && Mathf.Abs(z) < 420;
            // streets
            float sx = Phone.Mod(Mathf.RoundToInt(x + 30), (int)STREET_X), sz = Phone.Mod(Mathf.RoundToInt(z - 40), (int)STREET_Z);
            bool road = town && (sx < ROAD || sz < ROAD) || Mathf.Abs(z - 40) < ROAD / 2 + 1 && Mathf.Abs(x) < 900;
            if (road) return 0xFFA3ACB6;
            // pine woods
            float wood = Mathf.PerlinNoise(x * 0.006f + 10, z * 0.006f + 10);
            if (!town && wood > 0.55f || town && wood > 0.74f)
            {
                return Hash(Mathf.FloorToInt(x / 5), Mathf.FloorToInt(z / 5)) < 0.55f ? 0xFF2F5D3A : 0xFF3F7349;
            }
            // houses: one in each lot along the streets
            if (town)
            {
                int lot = 36, gx = Mathf.FloorToInt((x + 30) / lot), gz = Mathf.FloorToInt((z - 40) / lot);
                float ox = Phone.Mod(Mathf.RoundToInt(x + 30), lot), oz = Phone.Mod(Mathf.RoundToInt(z - 40), lot);
                if (Hash(gx, gz) < 0.6f && ox > 10 && ox < 27 && oz > 10 && oz < 25)
                {
                    if (gx == 0 && gz == -2) return 0xFFE0A030;        // yours
                    uint[] roofs = { 0xFF9C4A46, 0xFF6B7684, 0xFF8A6A50, 0xFF5E7A68 };
                    return roofs[(int)(Hash(gz, gx) * roofs.Length) % roofs.Length];
                }
            }
            return snow;
        }

        /// <summary>Where a place is, in words (the sheet's title).</summary>
        public static string Place(float x, float z)
        {
            float lx = (x + 130) / 75, lz = (z - 215) / 48;
            if (lx * lx + lz * lz < 1.4f) return "Frost Lake";
            if (Mathf.Abs(x - 520) < 90 && Mathf.Abs(z + 80) < 65) return "Pine Tree Farm";
            if (Mathf.Abs(x) < 60 && Mathf.Abs(z) < 60) return "Holly Lane";
            if (Mathf.Abs(x) < 420 && Mathf.Abs(z) < 420) return "Holly Jolly Town";
            return "The Pine Woods";
        }

        static void Build()
        {
            if (map == null) map = new Texture2D(CELLS, CELLS, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[CELLS * CELLS];
            float step = Step;
            for (int j = 0; j < CELLS; j++)
            {
                for (int i = 0; i < CELLS; i++)
                {
                    float x = (i - CELLS / 2f + 0.5f) * step, z = (CELLS / 2f - j - 0.5f) * step;   // row 0 is the north edge
                    uint c = Land(x, z);
                    px[(CELLS - 1 - j) * CELLS + i] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            }
            map.SetPixels32(px);
            map.Apply();
            built = zoom;
        }

        public static void Render(Gui g, PhoneFont font)
        {
            int size = CELLS * PX, x0 = PhoneHud.SX0 + (PhoneHud.SX1 - PhoneHud.SX0 - size) / 2, y0 = PhoneHud.SY0;
            if (built != zoom || map == null) Build();
            g.Blit(map, x0, y0, size, size, 0, 0, CELLS, CELLS, CELLS, CELLS);
            float mid = size / 2f;
            var drawn = PhoneFindMy.MapMarkers(g, font, x0, y0, size, Step);
            Bearing.Arrow(g, x0 + mid, y0 + mid, Bearing.heading, 0.9f, 0xFF1C1C1E);   // you
            Bearing.Arrow(g, x0 + mid, y0 + mid, Bearing.heading, 0.6f, PhoneUi.BLUE);
            g.FillGradient(PhoneHud.SX0, PhoneHud.SY0, PhoneHud.SX1, PhoneHud.TOP + 8, 0xA0000000, 0x00000000);
            int sx0 = PhoneHud.SX0, sx1 = PhoneHud.SX1;
            float top = y0 + size - 4, x = sx0 + 6, w = sx1 - sx0 - 12;
            Draw.RoundRect(g, sx0, top, sx1 - sx0, PhoneHud.SY1 - top + 10, 8, PhoneUi.CARD);
            Draw.RoundRect(g, PhoneHud.W / 2f - 8, top + 2.5f, 16, 1.5f, 0.75f, 0xFF5A5A5E);
            PhoneUi.Text(g, font, Place(0, 0), x, top + 7, PhoneUi.HEAD, PhoneUi.INK, w);
            string[] names = { "N", "W", "Alt" }, at = { "64.75°", "147.3°", "150 m" };
            float cw = (w - 6) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float cx = x + i * (cw + 3), cy = top + 19;
                Draw.RoundRect(g, cx, cy, cw, 20, 4, PhoneUi.PICKED);
                PhoneUi.Text(g, font, names[i], cx + 3, cy + 2.5f, PhoneUi.TINY, PhoneUi.INK3);
                PhoneUi.Center(g, font, at[i], cx + cw / 2, cy + 9.5f, 0.62f, PhoneUi.INK, cw - 2);
            }
            // which way the phone points: a needle on a compass, north up as the map is
            float ncx = x + 7, ncy = top + 51, yaw = Bearing.heading * Mathf.Deg2Rad;
            float dx = Mathf.Sin(yaw), dy = -Mathf.Cos(yaw);
            PhoneUi.Ring(g, ncx, ncy, 6.5f, 0.6f, 0xFF5A5A5E);
            Draw.Line(g, ncx, ncy, ncx - dx * 3.5f, ncy - dy * 3.5f, 1, 0xFFD0D0D4);
            Draw.Line(g, ncx, ncy, ncx + dx * 4.5f, ncy + dy * 4.5f, 1, PhoneUi.RED);
            string facing = Bearing.Point(Bearing.heading);
            PhoneUi.Text(g, font, "Facing " + facing, x + 18, top + 45, PhoneUi.BODY, PhoneUi.INK);
            PhoneUi.Text(g, font, ZOOM_NAMES[zoom] + (drawn > 0 ? " · " + drawn + (drawn == 1 ? " friend" : " friends") : ""), x + 18, top + 53, PhoneUi.SMALL, PhoneUi.INK2, w - 18);
        }
    }

    /// <summary>
    /// The Find My app (the game's PhoneFindMy), two tabs switched with ← → or Enter on the tab bar. People: a switch for
    /// sharing where you are (off until you turn it on), then the friends who share theirs, how far and which way, an
    /// arrow turning as the phone turns; Enter on one opens their page, a big arrow and the distance. Devices: this
    /// πPhone (here the only one: it is the phone you hold). Backspace goes back to the list.
    /// </summary>
    public static class PhoneFindMy
    {
        const int ROW = 16, SWITCH = 16, TABS = 13;
        const uint GREEN = 0xFF34C759, BLUE = 0xFF0A84FF;
        public const int PEOPLE = 0, DEVICES = 1;
        public static bool sharing;
        public static int tab = PEOPLE, row;
        public static Contact open;                                 // a person's page, or null
        public static bool deviceOpen;

        public static void Load() => sharing = PlayerPrefs.GetInt("sharing", 0) == 1;

        static List<Contact> People() => sharing ? Contacts.all.FindAll(c => c.shares) : new List<Contact>();

        static int Rows() => tab == PEOPLE ? 2 + People().Count : 2;

        public static void Opened()
        {
            open = null;
            deviceOpen = false;
            row = 0;
        }

        public static void Move(int dx, int dy)
        {
            if (open != null || deviceOpen) return;
            if (dx != 0)
            {
                tab = tab == PEOPLE ? DEVICES : PEOPLE;
                row = 0;
            }
            else
            {
                row = Phone.Mod(row + dy, Rows());
            }
            Phone.Click();
        }

        public static void Enter()
        {
            if (open != null || deviceOpen) return;
            if (row == 0)
            {
                Move(1, 0);
                return;
            }
            if (tab == PEOPLE)
            {
                if (row == 1)
                {
                    sharing = !sharing;
                    PlayerPrefs.SetInt("sharing", sharing ? 1 : 0);
                    PlayerPrefs.Save();
                }
                else if (row - 2 < People().Count)
                {
                    open = People()[row - 2];
                }
            }
            else
            {
                deviceOpen = true;
            }
            Phone.Click();
        }

        public static bool Back()
        {
            if (open == null && !deviceOpen) return false;
            open = null;
            deviceOpen = false;
            return true;
        }

        public static string Title() => open != null ? open.name : deviceOpen ? "This πPhone" : "Find My";

        public static string Mid()
        {
            if (open != null || deviceOpen) return "";
            if (row == 0) return tab == PEOPLE ? "⏎ Devices" : "⏎ People";
            if (tab == PEOPLE) return row == 1 ? (sharing ? "⏎ Stop" : "⏎ Share") : "⏎ Find";
            return "⏎ Find";
        }

        static float Far(Contact c) => c.place.magnitude;

        // ---- drawing ----

        public static void Render(Gui g, PhoneFont font, int x, int y, int w, int h)
        {
            if (open != null)
            {
                PersonPage(g, font, x, y, w);
                return;
            }
            if (deviceOpen)
            {
                DevicePage(g, font, x, y, w);
                return;
            }
            Tabs(g, font, x, y, w);
            if (tab == PEOPLE) PeopleList(g, font, x, y + TABS + 3, w, h - TABS - 3);
            else DeviceList(g, font, x, y + TABS + 3, w, h - TABS - 3);
        }

        static void Tabs(Gui g, PhoneFont font, int x, int y, int w)
        {
            float half = (w - 8) / 2f;
            PhoneUi.Card(g, x + 3, y + 1, w - 6, TABS - 1);
            if (row == 0) PhoneUi.Picked(g, x + 3.5f, y + 1.5f, w - 7, TABS - 2);
            float sx = x + 4 + (tab == PEOPLE ? 0 : half);
            g.Fill(Draw.R(sx), y + 2, Draw.R(sx + half), y + TABS - 1, 0xFF48484E);
            PhoneUi.Center(g, font, "People", x + 4 + half / 2, y + 4.5f, PhoneUi.SMALL, tab == PEOPLE ? PhoneUi.INK : PhoneUi.INK2);
            PhoneUi.Center(g, font, "Devices", x + 4 + half * 1.5f, y + 4.5f, PhoneUi.SMALL, tab == DEVICES ? PhoneUi.INK : PhoneUi.INK2);
        }

        static void PeopleList(Gui g, PhoneFont font, int x, int y, int w, int h)
        {
            float cx = x + w / 2f;
            PhoneUi.Card(g, x + 3, y, w - 6, SWITCH);
            if (row == 1) PhoneUi.Picked(g, x + 4, y + 1, w - 8, SWITCH - 2);
            PhoneUi.Text(g, font, "Share my location", x + 8, y + 5, PhoneUi.SMALL + 0.05f, PhoneUi.INK, w - 34);
            PhoneUi.Toggle(g, x + w - 23.5f, y + 3, sharing, GREEN);
            int ly = y + SWITCH + 4;
            PhoneUi.Center(g, font, "Friends' locations will show", cx, y + h - 13, PhoneUi.TINY + 0.05f, PhoneUi.INK3);
            PhoneUi.Center(g, font, "in the Maps app", cx, y + h - 7, PhoneUi.TINY + 0.05f, PhoneUi.INK3);
            if (!sharing)
            {
                float ty = PhoneUi.Wrap(g, font, "Share yours to see friends who share theirs.", cx, ly + 10, PhoneUi.BODY, PhoneUi.INK, w - 16) + 4;
                PhoneUi.Wrap(g, font, "Only friends who share can see you.", cx, ty, PhoneUi.SMALL, PhoneUi.INK2, w - 16);
                return;
            }
            var people = People();
            int rows = Mathf.Max(1, (y + h - 16 - ly) / ROW), sel = row - 2;
            int first = Mathf.Max(0, Mathf.Min(sel - rows / 2, people.Count - rows));
            for (int i = first; i < Mathf.Min(people.Count, first + rows); i++)
            {
                Contact p = people[i];
                int ry = ly + (i - first) * ROW;
                if (i == sel) PhoneUi.Picked(g, x + 2, ry, w - 4, ROW - 1);
                else if (i + 1 != sel && i + 1 < Mathf.Min(people.Count, first + rows)) PhoneUi.Hairline(g, x + 20, x + w - 3, ry + ROW - 0.75f);
                PhoneUi.Face(g, font, p, x + 5, ry + 2, 11, null, 0);
                PhoneUi.Text(g, font, p.name, x + 20, ry + 2.5f, PhoneUi.BODY, PhoneUi.INK, w - 36);
                string under = Bearing.Distance(Far(p)) + " " + Bearing.Point(Bearing.YawTo(p.place.x, p.place.z));
                PhoneUi.Text(g, font, under, x + 20, ry + 9.25f, 0.55f, PhoneUi.INK2, w - 36);
                Bearing.Arrow(g, x + w - 10, ry + 7.5f, Bearing.Turn(p.place.x, p.place.z), 0.6f, GREEN);
            }
        }

        static void DeviceList(Gui g, PhoneFont font, int x, int y, int w, int h)
        {
            PhoneUi.Text(g, font, "1 device on you", x + 6, y + 1, PhoneUi.SMALL, PhoneUi.INK2, w - 12);
            int ry = y + 9;
            if (row == 1) PhoneUi.Picked(g, x + 2, ry, w - 4, ROW - 1);
            PhoneIcon(g, x + 6, ry + 2);
            string name = "This πPhone";
            PhoneUi.Text(g, font, name, x + 20, ry + 2.5f, PhoneUi.BODY, PhoneUi.INK, w - 40);
            float nx = x + 20 + font.Width(name) * PhoneUi.BODY + 3;
            PhoneUi.Text(g, font, "Primary", nx, ry + 3.5f, PhoneUi.TINY + 0.05f, GREEN, w - (nx - x) - 4);
            PhoneUi.Text(g, font, "With you", x + 20, ry + 9.25f, 0.55f, PhoneUi.INK2, w - 34);
        }

        static void PhoneIcon(Gui g, float x, float y)
        {
            uint body = 0xFF000000 | Phone.color;
            g.Fill(x + 1, y, x + 8, y + 11, body);
            g.Fill(x + 2, y + 1, x + 7, y + 10, 0xFF1C1C1E);
            g.Fill(x + 4, y + 1, x + 5, y + 2, body);
        }

        static void Small(Gui g, PhoneFont font, string s, float x, float y, uint color) => PhoneUi.Center(g, font, s, x, y, 0.6f, color, 86);

        static void PersonPage(Gui g, PhoneFont font, int x, int y, int w)
        {
            Contact p = open;
            float cx = x + w / 2f, ay = y + 52;
            PhoneUi.Face(g, font, p, cx - 9, y + 4, 18, null, 0);
            PhoneUi.Circle(g, cx, ay, 22, PhoneUi.CARD);
            PhoneUi.Ring(g, cx, ay, 21.6f, 0.6f, 0xFF3A3A3E);
            float north = -Bearing.heading * Mathf.Deg2Rad;
            Small(g, font, "N", cx + Mathf.Sin(north) * 16, ay - 2 - Mathf.Cos(north) * 16, 0xFFE0392F);
            Bearing.Arrow(g, cx, ay, Bearing.Turn(p.place.x, p.place.z), 2.4f, GREEN);
            g.Push();
            g.Translate(cx, y + 80);
            g.Scale(1.1f, 1.1f);
            g.DrawCenteredString(font, Bearing.Distance(Far(p)), 0, 0, 0xFFFFFFFF);
            g.Pop();
            float up = p.place.y;
            string way = Bearing.Point(Bearing.YawTo(p.place.x, p.place.z)) + (Mathf.Abs(up) < 3 ? ", level with you" : ", " + Mathf.RoundToInt(Mathf.Abs(up)) + " m " + (up > 0 ? "above" : "below"));
            Small(g, font, way, cx, y + 92, 0xFFCCCCCC);
            Small(g, font, p.where + ", " + PhoneMap.Place(p.place.x, p.place.z), cx, y + 101, 0xFFCCCCCC);
        }

        static void DevicePage(Gui g, PhoneFont font, int x, int y, int w)
        {
            float cx = x + w / 2f;
            g.Push();
            g.Translate(cx - 9, y + 4);
            g.Scale(2, 2);
            PhoneIcon(g, 0, 0);
            g.Pop();
            Small(g, font, "With you", cx, y + 34, 0xFFFFFFFF);
            Small(g, font, PhoneMap.Place(0, 0), cx, y + 44, 0xFFAAAAAA);
            Small(g, font, "Facing " + Bearing.Point(Bearing.heading), cx, y + 54, 0xFF888888);
            Small(g, font, "Shows where you are", cx, y + 66, GREEN);
        }

        /// <summary>The friends who share, on the map: their face with their name over it, at its edge if beyond it. Returns how many.</summary>
        public static int MapMarkers(Gui g, PhoneFont font, int x, int y, int size, float step)
        {
            int n = 0;
            float mid = size / 2f, edge = mid - 5;
            foreach (Contact p in People())
            {
                float ox = p.place.x / step * PhoneMap.PX, oz = -p.place.z / step * PhoneMap.PX;
                float far = Mathf.Max(Mathf.Abs(ox), Mathf.Abs(oz));
                if (far > edge)
                {
                    ox *= edge / far;
                    oz *= edge / far;
                }
                int px = Draw.R(x + mid + ox), pz = Draw.R(y + mid + oz);
                PhoneUi.Circle(g, px, pz, 4, 0xFFFFFFFF);
                PhoneUi.Face(g, font, p, px - 3.25f, pz - 3.25f, 6.5f, null, 0);
                g.Push();
                g.Translate(px, Mathf.Max(y + 1, pz - 9));
                g.Scale(0.5f, 0.5f);
                g.DrawCenteredString(font, p.name, 0, 0, 0xFFFFFFFF);
                g.Pop();
                n++;
            }
            return n;
        }
    }
}
