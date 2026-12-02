using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Typing on the phone (the game's PhoneTypeScreen): a box at the bottom of the screen with the grey hint until you
    /// type; Enter sends, Esc doesn't. Typing "@" lists who you can mention above the box, and Tab puts in the next one.
    /// The game's box sits beside the phone in Minecraft's own interface; here it is drawn on the phone itself.
    /// </summary>
    public static class PhoneTyping
    {
        public static bool active;
        static string text = "", hint = "";
        static System.Action<string> send;
        static bool empty;
        static List<string> matches = new List<string>();
        static int pick, start = -1;
        const int MAX = 300;

        public static void Begin(string hintText, System.Action<string> onSend, bool allowEmpty = false)
        {
            active = true;
            text = "";
            hint = hintText;
            send = onSend;
            empty = allowEmpty;
            matches.Clear();
            pick = 0;
            Phone.Click();
        }

        public static void Cancel() => active = false;

        /// <summary>The keys of a frame: what was typed (Input.inputString), Backspace (pressed or repeating), Enter, Esc, Tab, a paste.</summary>
        public static void Keys(string chars, bool backspace, bool enter, bool escape, bool tab, string paste)
        {
            if (!active) return;
            if (Phone.away)
            {
                active = false;
                return;
            }
            foreach (char c in chars)
            {
                if (c == '\b' || c == '\n' || c == '\r' || c == '\t' || char.IsControl(c)) continue;
                if (text.Length < MAX) text += c;
                Suggest();
            }
            if (!string.IsNullOrEmpty(paste))
            {
                text = (text + paste.Replace('\n', ' ').Replace('\r', ' '));
                if (text.Length > MAX) text = text.Substring(0, MAX);
                Suggest();
            }
            if (backspace && text.Length > 0)
            {
                text = text.Substring(0, text.Length - 1);
                Suggest();
            }
            if (tab) Complete();
            if (enter)
            {
                string t = text.Trim();
                active = false;
                if (t.Length > 0 || empty) send?.Invoke(t);
                Phone.Click();
            }
            if (escape) active = false;
        }

        /// <summary>The word being typed, if it starts with @: who it could be.</summary>
        static void Suggest()
        {
            int from = text.Length;
            while (from > 0 && !char.IsWhiteSpace(text[from - 1])) from--;
            string word = text.Substring(from);
            pick = 0;
            start = from;
            matches.Clear();
            if (word.StartsWith("@"))
            {
                string t = word.Substring(1).ToLowerInvariant();
                foreach (Contact c in Contacts.all)
                {
                    if (c.name.ToLowerInvariant().StartsWith(t)) matches.Add("@" + c.name);
                }
            }
        }

        static void Complete()
        {
            if (matches.Count == 0 || start < 0) return;
            if (pick > 0)
            {
                string last = matches[(pick - 1) % matches.Count] + " ";
                if (text.Length >= start + last.Length && text.Substring(start, last.Length) == last) text = text.Substring(0, start);
            }
            else
            {
                text = text.Substring(0, start);
            }
            text += matches[pick % matches.Count] + " ";
            pick++;
        }

        /// <summary>The box, over the bottom of the screen; who you can mention above it.</summary>
        public static void Render(Gui g, PhoneFont font)
        {
            if (!active) return;
            int x0 = PhoneHud.SX0, x1 = PhoneHud.SX1;
            float by = PhoneHud.SOFT - 14, w = x1 - x0 - 8, size = PhoneUi.SMALL;
            g.Fill(x0, by - 3, x1, PhoneHud.SY1, 0xE6000000);
            Draw.RoundRect(g, x0 + 4, by, w, 11, 5.5f, 0xFF2C2C30);
            float room = (w - 10) / size;
            bool caret = (int)(Time.realtimeSinceStartup * 2) % 2 == 0;
            if (text.Length == 0)
            {
                PhoneUi.Text(g, font, hint, x0 + 8, by + 3, size, PhoneUi.INK3, w - 10);
                if (caret) Draw.Rect(g, x0 + 7.5f, by + 2.5f, x0 + 8, by + 8.5f, PhoneUi.BLUE);
            }
            else
            {
                string shown = text;
                while (shown.Length > 0 && font.Width(shown) > room) shown = shown.Substring(1);   // the end of it, if it's long
                PhoneUi.Text(g, font, shown, x0 + 8, by + 3, size, PhoneUi.INK);
                float cx = x0 + 8 + PhoneUi.Width(font, shown, size) + 0.5f;
                if (caret) Draw.Rect(g, cx, by + 2.5f, cx + 0.5f, by + 8.5f, PhoneUi.BLUE);
            }
            PhoneUi.Text(g, font, "⏎ Send   Esc Cancel" + (matches.Count > 0 ? "   Tab fill in" : ""), x0 + 5, by + 13.5f, PhoneUi.TINY, PhoneUi.INK2);
            if (matches.Count == 0) return;
            int n = Mathf.Min(5, matches.Count);
            float y = by - 3 - n * 7 - 2;
            Draw.RoundRect(g, x0 + 4, y, w, n * 7 + 2, 3, 0xF0202024);
            int first = pick == 0 ? 0 : (pick - 1) % matches.Count;
            for (int i = 0; i < n; i++)
            {
                string m = matches[(first + i) % matches.Count];
                Contact c = Contacts.Named(m.Substring(1));
                if (c != null) PhoneUi.Face(g, font, c, x0 + 6, y + 1.5f + i * 7, 5, null, 0);
                PhoneUi.Text(g, font, m, x0 + 13, y + 1.75f + i * 7, PhoneUi.SMALL, i == 0 && pick > 0 ? PhoneUi.BLUE : PhoneUi.INK, w - 12);
            }
        }
    }
}
