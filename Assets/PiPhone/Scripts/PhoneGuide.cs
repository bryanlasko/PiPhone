using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The Field Guide (in place of the game's Pokédex, which needs Cobblemon): winter animals, one a page. Left and
    /// right go through them; Enter marks the one showing as spotted, and the phone remembers what you've spotted.
    /// </summary>
    public static class PhoneGuide
    {
        sealed class Entry
        {
            public readonly string name, kind, where, fact;
            public readonly uint color;

            public Entry(string name, string kind, uint color, string where, string fact)
            {
                this.name = name;
                this.kind = kind;
                this.color = color;
                this.where = where;
                this.fact = fact;
            }
        }

        static readonly Entry[] ALL =
        {
            new Entry("Robin", "Bird", 0xFFE0482E, "Gardens, hedges and parks",
                "Robins keep their patch all winter, and both males and females sing to defend it."),
            new Entry("Snowy Owl", "Bird", 0xFFE9EDF1, "Open tundra, and further south in hard winters",
                "Unlike most owls, it hunts by day as well as by night."),
            new Entry("Red Fox", "Mammal", 0xFFD2691E, "Woods, fields and towns",
                "In snow it listens for mice under the surface, then pounces in head first."),
            new Entry("Reindeer", "Mammal", 0xFF8B6B4A, "Arctic tundra and forest",
                "Both males and females grow antlers, and the females keep theirs all winter."),
            new Entry("Snowshoe Hare", "Mammal", 0xFFC9C3B6, "Northern forests",
                "Its coat turns from brown to white for winter, and its big back feet work like snowshoes."),
            new Entry("Cardinal", "Bird", 0xFFC41E3A, "Woodland edges and gardens",
                "It doesn't fly south, so its red stands out against the snow all winter."),
            new Entry("Chickadee", "Bird", 0xFF4A4A4E, "Forests and bird feeders",
                "It hides seeds in hundreds of places and remembers where they are."),
            new Entry("Arctic Fox", "Mammal", 0xFFDDE4EA, "Arctic tundra",
                "Its thick winter coat and furry paws keep it warm at fifty below."),
        };

        const string KEY = "guide.spotted";
        public static int index;
        static int spotted = -1;

        static int Spotted
        {
            get
            {
                if (spotted < 0) spotted = PlayerPrefs.GetInt(KEY, 0);
                return spotted;
            }
        }

        public static bool ShowingSpotted => (Spotted & 1 << index) != 0;

        static int Count()
        {
            int n = 0;
            for (int i = 0; i < ALL.Length; i++) if ((Spotted & 1 << i) != 0) n++;
            return n;
        }

        public static void Move(int dx, int dy)
        {
            if (dx == 0) return;
            index = (index + dx + ALL.Length) % ALL.Length;
            Phone.Click();
        }

        /// <summary>Enter: spotted it (or, again, not after all).</summary>
        public static void Enter()
        {
            spotted = Spotted ^ 1 << index;
            PlayerPrefs.SetInt(KEY, spotted);
            PlayerPrefs.Save();
            Phone.Click();
            if (ShowingSpotted) Sfx.Play(Sfx.Chime, 1.4f, 0.4f);
        }

        static bool Light(uint c) => ((c >> 16 & 255) * 0.3f + (c >> 8 & 255) * 0.59f + (c & 255) * 0.11f) > 170;

        public static void Render(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            Entry e = ALL[index];
            PhoneUi.Text(g, font, Count() + " of " + ALL.Length + " spotted", x0 + 6, y0, PhoneUi.SMALL, PhoneUi.INK2, w - 12);
            float cx0 = x0 + 4, cy = y0 + 10, cw = w - 8, ch = h - 14;
            Draw.RoundRect(g, cx0, cy, cw, ch, 5, 0x50000000);
            float bx = cx0 + 14, by = cy + 14;                       // its badge: its colour, its first letter
            PhoneUi.Circle(g, bx, by, 10, e.color);
            PhoneUi.Ring(g, bx, by, 10, 0.5f, 0x40FFFFFF);
            PhoneUi.Center(g, font, e.name.Substring(0, 1), bx, by - 5, 1.1f, Light(e.color) ? 0xFF1C2228 : 0xFFFFFFFF);
            float tx = bx + 14, tw = cx0 + cw - tx - 4;
            PhoneUi.Text(g, font, e.name, tx, cy + 6, PhoneUi.HEAD, PhoneUi.INK, tw);
            PhoneUi.Text(g, font, e.kind, tx, cy + 15.5f, PhoneUi.SMALL, PhoneUi.INK2, tw);
            if (ShowingSpotted)
            {
                float pw = PhoneUi.Width(font, "Spotted", PhoneUi.TINY) + 9, px = cx0 + cw - pw - 4;
                Draw.RoundRect(g, px, cy + 15, pw, 6, 3, 0xFF1F7A3A);
                PhoneUi.Circle(g, px + 3.5f, cy + 18, 1.2f, PhoneUi.GREEN);
                PhoneUi.Text(g, font, "Spotted", px + 6, cy + 16.25f, PhoneUi.TINY, PhoneUi.INK);
            }
            float y = cy + 30;
            Draw.Rect(g, cx0 + 5, y, cx0 + cw - 5, y + 0.25f, 0x30FFFFFF);
            PhoneUi.Text(g, font, "WHERE", cx0 + 5, y + 3, PhoneUi.TINY, PhoneUi.INK2);
            y = PhoneUi.WrapLeft(g, font, e.where, cx0 + 5, y + 8, PhoneUi.BODY, PhoneUi.INK, cw - 10);
            PhoneUi.Text(g, font, "DID YOU KNOW", cx0 + 5, y + 3, PhoneUi.TINY, PhoneUi.INK2);
            PhoneUi.WrapLeft(g, font, e.fact, cx0 + 5, y + 8, PhoneUi.BODY, PhoneUi.INK, cw - 10);
            float gap = 5, dx = cx0 + cw / 2 - (ALL.Length - 1) * gap / 2;   // which page: a dot each, spotted ones green
            for (int i = 0; i < ALL.Length; i++)
            {
                uint c = i == index ? PhoneUi.INK : (Spotted & 1 << i) != 0 ? 0xFF2E9E55 : 0x50FFFFFF;
                PhoneUi.Circle(g, dx + i * gap, cy + ch - 5, i == index ? 1.4f : 1.1f, c);
            }
        }
    }
}
