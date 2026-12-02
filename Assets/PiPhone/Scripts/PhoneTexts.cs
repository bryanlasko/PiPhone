using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Texts (the game's PhoneTexts). In the game the server keeps everyone's texts; here the phone keeps your
    /// conversations with its made-up friends (Contacts), who answer a few seconds after you write. The list shows who
    /// you've texted, newest first, unread in blue; Enter opens one: yours blue on the right, theirs grey on the left; up
    /// and down scroll; Enter writes, Backspace goes back. → on the list is New Message: everyone, those on first.
    /// </summary>
    public static class PhoneTexts
    {
        const float TEXT = 0.6f;
        const int LINE = 6, ROW = 16;
        public static readonly List<Thread> threads = new List<Thread>();
        public static Contact open;                                 // the conversation open, or null: the list
        public static bool composing;                               // New Message: picking who to
        public static int row, scroll;

        static PhoneTexts()
        {
            foreach (Contact c in Contacts.all) threads.Add(new Thread(c));
            Seed("Holly", false, "come sledding later?");
            Seed("Noel", true, "did you get the lights up");
            Seed("Noel", false, "yeah finally lol");
            Seed("Noel", false, "the tree is huge this year");
            Seed("Ivy", false, "the snowman is done!!");
            Seed("Ivy", true, "pics or it didn't happen");
        }

        static void Seed(string who, bool mine, string text) => Of(Contacts.Named(who)).texts.Add(new Text(mine, text, -1));

        public static Thread Of(Contact c) => threads.Find(t => t.who == c);

        public static int Unread()
        {
            int n = 0;
            foreach (Thread t in threads) n += t.unread;
            return n;
        }

        /// <summary>The newest unread text, {who, what, how many unread}, for the lock screen, or null.</summary>
        public static string[] NewestUnread()
        {
            Thread best = null;
            foreach (Thread t in threads)
            {
                if (t.unread > 0 && t.texts.Count > 0 && (best == null || t.Last.time > best.Last.time)) best = t;
            }
            return best == null ? null : new[] { best.who.name, best.Last.text, Unread().ToString() };
        }

        /// <summary>The people you have texted, newest first (Texts), or everyone, those on first (New Message, Phone).</summary>
        public static List<Thread> List(bool everyone)
        {
            var output = new List<Thread>();
            foreach (Thread t in threads)
            {
                if (everyone || t.texts.Count > 0) output.Add(t);
            }
            if (everyone) output.Sort((a, b) => a.who.online != b.who.online ? (a.who.online ? -1 : 1) : string.Compare(a.who.name, b.who.name, true));
            else output.Sort((a, b) => b.Last.time.CompareTo(a.Last.time));
            return output;
        }

        public static void Opened()
        {
            open = null;
            composing = false;
            row = scroll = 0;
        }

        public static void Compose()
        {
            composing = true;
            row = 0;
            Phone.Click();
        }

        public static List<Thread> Shown() => List(composing);

        static void OpenThread(Contact c)
        {
            open = c;
            scroll = 0;
            Of(c).unread = 0;
        }

        public static void Move(List<Thread> list, int dy)
        {
            if (open != null)
            {
                scroll = Mathf.Max(0, scroll - dy * 2);
            }
            else if (list.Count > 0)
            {
                row = Phone.Mod(row + dy, list.Count);
                Phone.Click();
            }
        }

        /// <summary>Enter in Texts: open the one picked, or write in the one open.</summary>
        public static void Enter()
        {
            if (composing)
            {
                var everyone = List(true);
                composing = false;
                OpenThread(everyone[Mathf.Min(row, everyone.Count - 1)].who);
                Phone.Click();
            }
            if (open == null)
            {
                var list = List(false);
                if (list.Count > 0)
                {
                    OpenThread(list[Mathf.Min(row, list.Count - 1)].who);
                    Phone.Click();
                }
                return;
            }
            Contact to = open;
            PhoneTyping.Begin("Text " + to.name, text => Send(to, text));
        }

        public static bool Back()
        {
            if (composing)
            {
                composing = false;
                row = 0;
                return true;
            }
            if (open != null)
            {
                open = null;
                return true;
            }
            return false;
        }

        /// <summary>You text someone: they write back a few seconds later (when they're on; else when they come back).</summary>
        public static void Send(Contact c, string text)
        {
            Thread t = Of(c);
            t.texts.Add(new Text(true, text));
            scroll = 0;
            Sfx.Play(Sfx.Hat, 2.4f, 0.25f);
            t.waiting = text;
            Answer(c);
        }

        /// <summary>Their answer to your last text, if there is one waiting and they're on.</summary>
        public static void Answer(Contact c)
        {
            Thread t = Of(c);
            if (t.waiting == null || !c.online) return;
            string said = t.waiting;
            t.waiting = null;
            Friends.After(Random.Range(2.5f, 7f), () => Receive(c, Friends.Answer(c, said)));
        }

        /// <summary>A text comes in: unread (a bell) unless you're looking at it.</summary>
        public static void Receive(Contact c, string text)
        {
            Thread t = Of(c);
            t.texts.Add(new Text(false, text));
            bool reading = open == c && Phone.open == App.TEXTS && !Phone.away && !PhoneLock.locked && !PhoneCall.Showing;
            if (reading)
            {
                Sfx.Play(Sfx.Hat, 1.4f, 0.3f);
            }
            else
            {
                t.unread++;
                Sfx.Play(Sfx.Bell, 1.5f, 0.6f);
            }
        }

        /// <summary>The Phone app: Enter calls the one picked (if they're on).</summary>
        public static void Call(Thread t)
        {
            if (t == null) return;
            if (!t.who.online)
            {
                PhoneHud.Toast(t.who.name + " isn't on: text them instead");
                return;
            }
            PhoneCall.Call(t.who);
        }

        /// <summary>A list of people: a round face (a dot on it: on or not), the name, a line under it, how many unread; the row picked lit.</summary>
        public static void People(Gui g, PhoneFont font, List<Thread> list, float x0, float y0, float w, float h, bool contacts)
        {
            float cx = x0 + w / 2f;
            if (list.Count == 0)
            {
                float my = y0 + h / 2f - 26;
                Draw.RoundRect(g, cx - 10, my, 20, 14, 5.5f, PhoneUi.PICKED);
                Draw.RoundRect(g, cx - 7, my + 10.5f, 5, 5, 1.2f, PhoneUi.PICKED);
                PhoneUi.Center(g, font, contacts ? "Nobody's here yet" : "No texts yet", cx, my + 22, PhoneUi.BODY, PhoneUi.INK, w - 8);
                if (!contacts) PhoneUi.Center(g, font, "→ to write one", cx, my + 31, PhoneUi.SMALL, PhoneUi.INK2);
                return;
            }
            int rows = (int)(h / ROW), sel = Mathf.Min(row, list.Count - 1);
            int first = Mathf.Max(0, Mathf.Min(sel - rows / 2, list.Count - rows));
            for (int i = first; i < Mathf.Min(list.Count, first + rows); i++)
            {
                Thread t = list[i];
                float y = (int)y0 + (i - first) * ROW;
                if (i == sel) PhoneUi.Picked(g, x0 + 2, y, w - 4, ROW - 1);
                else if (i + 1 != sel && i + 1 < Mathf.Min(list.Count, first + rows)) PhoneUi.Hairline(g, x0 + 20, x0 + w - 3, y + ROW - 0.75f);
                PhoneUi.Face(g, font, t.who, x0 + 5, y + 2, 11, t.who.online, i == sel ? PhoneUi.PICKED : 0xFF000000);
                bool unread = t.unread > 0;
                PhoneUi.Text(g, font, t.who.name, x0 + 20, y + 2.5f, PhoneUi.BODY, PhoneUi.INK, w - 25 - (unread ? 10 : 0));
                string under = contacts ? (t.who.online ? "On now" : "Offline") : t.texts.Count == 0 ? "" : (t.Last.mine ? "You: " : "") + t.Last.text;
                PhoneUi.Text(g, font, under, x0 + 20, y + 9.25f, 0.55f, unread ? PhoneUi.INK : PhoneUi.INK2, w - 25 - (unread ? 10 : 0));
                if (unread)
                {
                    PhoneUi.Circle(g, x0 + w - 9, y + 7.5f, 3.75f, PhoneUi.BLUE);
                    PhoneUi.Center(g, font, t.unread > 9 ? "9+" : t.unread.ToString(), x0 + w - 9, y + 5.25f, PhoneUi.TINY, PhoneUi.INK);
                }
            }
        }

        /// <summary>The conversation open: newest at the bottom, yours blue on the right, theirs grey on the left, the box you write in under them.</summary>
        public static void Conversation(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            Thread t = Of(open);
            float by = y0 + h - 11;
            Draw.RoundRect(g, x0 + 4, by, w - 19, 9, 4.5f, PhoneUi.CARD);
            PhoneUi.Text(g, font, "Text " + t.who.name, x0 + 9, by + 2.25f, PhoneUi.SMALL, PhoneUi.INK3, w - 30);
            PhoneUi.Circle(g, x0 + w - 8.5f, by + 4.5f, 4.5f, PhoneUi.BLUE);
            PhoneUi.Center(g, font, "↑", x0 + w - 8.5f, by + 2.25f, PhoneUi.SMALL, PhoneUi.INK);
            h -= 13;
            int wrap = (int)(w * 0.72f / TEXT);
            if (t.texts.Count == 0)
            {
                PhoneUi.Center(g, font, "Say hi to " + t.who.name, x0 + w / 2f, y0 + h / 2f - 6, PhoneUi.BODY, PhoneUi.INK2, w - 8);
                if (!t.who.online) PhoneUi.Center(g, font, "They'll get it when they're back", x0 + w / 2f, y0 + h / 2f + 3, PhoneUi.TINY + 0.05f, PhoneUi.INK3, w - 8);
                return;
            }
            var bubbles = new List<(List<string> lines, bool mine)>();
            foreach (Text x in t.texts) bubbles.Add((font.Split(x.text, wrap), x.mine));
            int total = 0;
            foreach (var b in bubbles) total += b.lines.Count * LINE + 6;
            scroll = Mathf.Min(scroll * LINE, Mathf.Max(0, total - h + 4)) / LINE;
            int y = y0 + h - 2 + scroll * LINE;
            for (int i = bubbles.Count - 1; i >= 0 && y > y0; i--)
            {
                var b = bubbles[i];
                int bh = b.lines.Count * LINE + 3, bw = 0;
                foreach (string l in b.lines) bw = Mathf.Max(bw, Draw.R(font.Width(l) * TEXT));
                bw += 8;
                y -= bh + 3;
                int bx = b.mine ? x0 + w - 4 - bw : x0 + 4;
                if (y + bh < y0 || y > y0 + h) continue;
                int top = Mathf.Max(y, y0), bottom = Mathf.Min(y + bh, y0 + h);
                uint color = b.mine ? PhoneUi.BLUE : 0xFF26262A;
                if (top == y && bottom == y + bh) Draw.RoundRect(g, bx, y, bw, bh, 4, color);
                else g.Fill(bx, top, bx + bw, bottom, color);
                for (int j = 0; j < b.lines.Count; j++)
                {
                    int ly = y + 2 + j * LINE;
                    if (ly >= y0 && ly + LINE <= y0 + h) PhoneUi.Text(g, font, b.lines[j], bx + 4, ly, TEXT, 0xFFFFFFFF);
                }
            }
        }
    }
}
