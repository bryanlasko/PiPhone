using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The Discord app (the game's PhoneDiscord). In the game it is the server's real Discord channel; here it is a
    /// #general that lives in the phone, where the friends and a couple of others chat, answer you, and say what they
    /// think of your photos. Newest at the bottom; up and down scroll; Enter writes (as you); left sends a photo (Photos,
    /// then back here); right opens the link in the message at the bottom (right again: in your browser).
    /// </summary>
    public static class PhoneDiscord
    {
        const float TEXT = 0.75f;
        const int LINE = 7, PICTURE_H = 56;
        public const string CHANNEL = "general";
        public static string bottomLink = "";
        static readonly Regex URL = new Regex("https?://[^\\s<>\"]+");

        sealed class Message
        {
            public string author, text, image;
            public bool friend;                                     // one of the phone's friends (green), else only on Discord (blue)
        }

        static readonly List<Message> messages = new List<Message>();
        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        static int scroll, seen;
        static float linkAsked = -9, nextChat = 60;
        static readonly string[] OTHERS = { "snowy_owl", "elf_on_a_shelf" };
        static readonly string[][] OTHER_CHAT =
        {
            new[] { "anyone up for a snowball fight later", "the plow went by at 5am, I'm awake now", "who's bringing the sled", "brr", "lol same" },
            new[] { "secret santa names go out friday", "I've been watching. all of you.", "remember to be nice this week", "the cookies in the break room are mine" },
        };

        static PhoneDiscord()
        {
            Say("snowy_owl", false, "anyone up for a snowball fight later");
            Say("Noel", true, "the tree farm is giving out free cocoa today");
            Say("Nick", true, "who left the sleigh in the driveway");
            Say("Holly", true, "the lights walk map is up https://en.wikipedia.org/wiki/Christmas_lights");
            Say("elf_on_a_shelf", false, "secret santa names go out friday");
            seen = messages.Count;
        }

        static void Say(string author, bool friend, string text, string image = null) =>
            messages.Add(new Message { author = author, friend = friend, text = text, image = image });

        static void Post(string author, bool friend, string text, string image = null)
        {
            Say(author, friend, text, image);
            if (scroll > 0) scroll += 2;                            // keep your place while reading back
            bool reading = Phone.open == App.DISCORD && !Phone.away && !PhoneLock.locked;
            if (reading) seen = messages.Count;
            else if (author != "You") Sfx.Play(Sfx.Chime, 1.2f, 0.25f);
        }

        public static void Opened()
        {
            scroll = 0;
            Seen();
        }

        public static void Seen() => seen = messages.Count;

        /// <summary>The newest message you haven't seen, {who, what, how many new}, for the lock screen, or null.</summary>
        public static string[] Newest()
        {
            int n = messages.Count - seen;
            if (n <= 0) return null;
            Message m = messages[messages.Count - 1];
            return new[] { m.author, m.text.Length == 0 && m.image != null ? "[photo]" : m.text, n.ToString() };
        }

        public static void Scroll(int d) => scroll = Mathf.Max(0, scroll + d * 2);

        public static void Write() => PhoneTyping.Begin("Message #" + CHANNEL, text => Mine(text, null));

        /// <summary>Left: send a photo (Photos, then back here).</summary>
        public static void PickPhoto()
        {
            Phone.Click();
            Phone.open = App.PHOTOS;
            PhonePhotos.Opened();
            PhonePhotos.fromDiscord = true;
        }

        public static void SendPhoto(string file) => Mine("", file);

        /// <summary>You say something (or send a photo): a friend or two answer a few seconds later.</summary>
        static void Mine(string text, string image)
        {
            Post("You", true, text, image);
            scroll = 0;
            var on = Contacts.all.FindAll(c => c.online);
            int answers = Mathf.Min(on.Count, Random.Range(1, 3));
            for (int i = 0; i < answers; i++)
            {
                Contact c = on[Random.Range(0, on.Count)];
                on.Remove(c);
                string reply = image != null
                    ? Pick("omg cute", "where is that??", "nice pic", "the lighting in this", "frame it", "ok photographer")
                    : Friends.Answer(c, text);
                Friends.After(Random.Range(3f, 9f) + i * 3, () => Post(c.name, true, reply));
            }
        }

        static string Pick(params string[] a) => a[Random.Range(0, a.Length)];

        /// <summary>Right: the link at the bottom; right again opens it in your browser.</summary>
        public static void OpenLink()
        {
            if (bottomLink.Length == 0) return;
            if (Time.realtimeSinceStartup - linkAsked < 4)
            {
                Application.OpenURL(bottomLink);
                linkAsked = -9;
            }
            else
            {
                linkAsked = Time.realtimeSinceStartup;
                PhoneHud.Toast("→ again opens it in your browser");
            }
            Phone.Click();
        }

        /// <summary>Now and then someone says something.</summary>
        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextChat) return;
            nextChat = now + Random.Range(60f, 150f);
            if (Random.value < 0.35f)
            {
                int i = Random.Range(0, OTHERS.Length);
                Post(OTHERS[i], false, OTHER_CHAT[i][Random.Range(0, OTHER_CHAT[i].Length)]);
            }
            else
            {
                var on = Contacts.all.FindAll(c => c.online);
                if (on.Count > 0)
                {
                    Contact c = on[Random.Range(0, on.Count)];
                    Post(c.name, true, c.Say());
                }
            }
        }

        public static string Link(string text)
        {
            Match m = URL.Match(text);
            return m.Success ? Regex.Replace(m.Value, "[.,!?)]+$", "") : "";
        }

        static Texture2D Picture(string file)
        {
            if (!pictures.TryGetValue(file, out Texture2D t))
            {
                t = PhonePhotos.Load(file);
                pictures[file] = t;
            }
            return t;
        }

        struct Line
        {
            public string text, image;
            public uint color;
            public int lines, message;
            public bool bold;
        }

        public static void Render(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            float by = y0 + h - 11;                                 // where you write (Enter), as in Discord
            Draw.RoundRect(g, x0 + 3, by, w - 6, 9, 4.5f, 0xFF383A40);
            PhoneUi.Circle(g, x0 + 8, by + 4.5f, 3, 0xFFB5BAC1);
            Draw.Rect(g, x0 + 6.25f, by + 4.2f, x0 + 9.75f, by + 4.8f, 0xFF383A40);
            Draw.Rect(g, x0 + 7.7f, by + 2.75f, x0 + 8.3f, by + 6.25f, 0xFF383A40);
            PhoneUi.Text(g, font, "Message #" + CHANNEL, x0 + 14, by + 2.25f, PhoneUi.SMALL, 0xFF80848E, w - 20);
            h -= 13;
            int wrap = (int)((w - 5) / TEXT);
            var lines = new List<Line>();
            for (int k = 0; k < messages.Count; k++)
            {
                Message m = messages[k];
                lines.Add(new Line { text = m.author, color = m.friend ? 0xFF57F287 : 0xFF949CF7, lines = 1, message = k, bold = true });
                bool linked = Link(m.text).Length > 0;
                if (m.text.Length > 0)
                {
                    foreach (string s in font.Split(m.text, wrap)) lines.Add(new Line { text = s, color = linked ? 0xFF4EA1FF : 0xFFDBDEE1, lines = 1, message = k });
                }
                if (m.image != null)
                {
                    Texture2D img = Picture(m.image);
                    int ph = img != null ? Draw.R(img.height * Mathf.Min((w - 6f) / img.width, (float)PICTURE_H / img.height)) : LINE;
                    int n = (ph + 2 + LINE - 1) / LINE;
                    lines.Add(new Line { image = m.image, lines = n, message = k });
                    for (int j = 1; j < n; j++) lines.Add(new Line { message = k });
                }
            }
            int fit = (h - 2) / LINE;
            scroll = Mathf.Min(scroll, Mathf.Max(0, lines.Count - fit));
            int last = lines.Count - scroll;
            bottomLink = last > 0 ? Link(messages[lines[last - 1].message].text) : "";
            int bottomY = y0 + h - LINE - 1, first = Mathf.Max(0, last - fit);
            int top = bottomY - (fit - 1) * LINE, bottom = bottomY + LINE;
            int y = bottomY;
            for (int i = last - 1; i >= first; i--, y -= LINE)
            {
                Line l = lines[i];
                if (l.text == null) continue;
                PhoneUi.Text(g, font, l.text, x0 + 3, y, TEXT, l.color);
                if (l.bold) PhoneUi.Text(g, font, l.text, x0 + 3.2f, y, TEXT, l.color);   // bold: drawn again a hair to the right
            }
            for (int i = Mathf.Max(0, first - 12); i < last; i++)    // pictures: as much of each as is on the screen
            {
                Line l = lines[i];
                if (l.image != null && i + l.lines > first) Picture(g, font, l.image, x0 + 3, bottomY - (last - 1 - i) * LINE, w - 6, top, bottom);
            }
        }

        static void Picture(Gui g, PhoneFont font, string file, int x, int y, int w, int top, int bottom)
        {
            Texture2D img = Picture(file);
            if (img == null)
            {
                if (y >= top && y + LINE <= bottom) PhoneUi.Text(g, font, "[photo]", x, y, TEXT, 0xFF888888);
                return;
            }
            float s = Mathf.Min((float)w / img.width, (float)PICTURE_H / img.height);
            int dw = Mathf.Max(1, Draw.R(img.width * s)), dh = Mathf.Max(1, Draw.R(img.height * s));
            int from = Mathf.Max(y + 1, top), to = Mathf.Min(y + 1 + dh, bottom);
            if (to <= from) return;
            float v = (from - (y + 1)) / s, rows = (to - from) / s;
            g.Blit(img, x, from, dw, to - from, 0, v, img.width, rows, img.width, img.height);
        }
    }
}
