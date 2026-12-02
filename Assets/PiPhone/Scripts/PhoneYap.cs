using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The Dig (the game's PhoneYap): an anonymous board. In the game it is the server's; here it lives in the phone,
    /// and the town posts on it now and then. The board: newest first, each with its text, a mark if it has a photo,
    /// how many replies, how long ago and its score; up and down pick, Enter opens, right posts something new, left
    /// posts a photo with a caption (Photos, then the caption). A thread: the post and its replies, each under its name
    /// in the thread ("OP", "Blue Penguin"), yours marked; up and down pick a post, Enter replies, left replies with a
    /// photo, right twice deletes it if it is yours. = and - vote on what's picked. Nobody's name is ever shown.
    /// </summary>
    public static class PhoneYap
    {
        const float TEXT = 0.6f;
        const int LINE = 6;
        public const int SPLASH = 30;

        public sealed class Post
        {
            public string name, text, photo;
            public uint color;
            public float time;
            public bool mine;
            public int score, vote;
            public readonly List<Post> replies = new List<Post>();
        }

        static readonly List<Post> board = new List<Post>();
        public static Post open;
        public static int row, scroll, sel, splash;
        static int tallTop = -1, tallBottom = -1;
        public static bool deleting;
        static float nextPost = 150, nextReply = 50;
        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        static readonly string[] COLORS = { "Blue", "Red", "Green", "Gold", "Silver", "Purple", "Orange" };
        static readonly uint[] TINTS = { 0xFF6FA8FF, 0xFFFF7A6E, 0xFF6EDC8C, 0xFFFFD27A, 0xFFC8CDD4, 0xFFC69BFF, 0xFFFFA65A };
        static readonly string[] ANIMALS = { "Penguin", "Reindeer", "Owl", "Fox", "Polar Bear", "Moose", "Hare", "Seal" };
        static readonly string[] POSTS =
        {
            "who keeps building snowmen on my lawn. they're good but still", "hot take: candy canes are mid",
            "lost a red mitten near the rink, if found pls return to the lost & found", "the lights on maple st are unreal this year",
            "is the cocoa place open late tonight", "someone parallel parked a sleigh outside the bakery and honestly respect",
            "the plow buried my car again", "best sledding hill in town? go", "unpopular opinion: fruitcake is good",
        };
        static readonly string[] REPLIES =
        {
            "real", "this", "lmao", "no way", "agreed", "who asked", "it's me. I'm the snowman guy", "facts", "ratio",
            "the one behind the school", "until 9 I think", "can confirm", "same thing happened to me", "bold of you",
        };

        static PhoneYap()
        {
            var r = new JavaRandom(1225);
            for (int i = 0; i < 4; i++)
            {
                var p = new Post { name = "OP", text = POSTS[i], color = 0xFFFFD27A, time = -600 * (i + 1) - r.NextInt(500), score = 2 + r.NextInt(14) };
                int n = 1 + r.NextInt(4);
                for (int j = 0; j < n; j++) Reply(p, REPLIES[r.NextInt(REPLIES.Length)], p.time + 60 * (j + 1), r.NextInt(6));
                board.Add(p);
            }
        }

        static void Reply(Post thread, string text, float time, int score, string photo = null, bool mine = false)
        {
            string name;
            uint tint;
            if (mine && thread.mine)
            {
                name = "OP";
                tint = 0xFFFFD27A;
            }
            else
            {
                Post before = mine ? thread.replies.Find(x => x.mine) : null;
                if (before != null)
                {
                    name = before.name;
                    tint = before.color;
                }
                else
                {
                    int k = thread.replies.Count + (thread.text.Length % 5);
                    name = COLORS[k % COLORS.Length] + " " + ANIMALS[(k * 3 + 1) % ANIMALS.Length];
                    tint = TINTS[k % TINTS.Length];
                }
            }
            thread.replies.Add(new Post { name = name, color = tint, text = text, time = time, score = score, photo = photo, mine = mine });
        }

        public static void Opened()
        {
            splash = SPLASH;
            open = null;
            row = scroll = sel = 0;
            tallTop = tallBottom = -1;
            deleting = false;
        }

        public static void Tick()
        {
            if (splash > 0) splash--;
            float now = Time.realtimeSinceStartup;
            if (now > nextPost)                                    // someone in town posts
            {
                nextPost = now + Random.Range(180f, 320f);
                board.Insert(0, new Post { name = "OP", text = POSTS[Random.Range(0, POSTS.Length)], color = 0xFFFFD27A, time = now });
                if (open == null && row > 0) row++;
            }
            if (now > nextReply && board.Count > 0)                // someone answers a thread, likelier yours
            {
                nextReply = now + Random.Range(45f, 110f);
                var mine = board.FindAll(p => p.mine);
                Post t = mine.Count > 0 && Random.value < 0.6f ? mine[Random.Range(0, mine.Count)] : board[Random.Range(0, Mathf.Min(6, board.Count))];
                Reply(t, REPLIES[Random.Range(0, REPLIES.Length)], now, 0);
                t.score += Random.Range(0, 3);
            }
        }

        static string Ago(float time)
        {
            float s = Mathf.Max(0, Time.realtimeSinceStartup - time);
            return s < 60 ? "now" : s < 3600 ? (int)(s / 60) + "m" : s < 86400 ? (int)(s / 3600) + "h" : (int)(s / 86400) + "d";
        }

        /// <summary>= or -: a vote on the thread picked (the board) or the post picked in it; the same again takes it back.</summary>
        public static void Vote(int v)
        {
            Post p;
            if (open != null) p = sel == 0 ? open : open.replies[Mathf.Min(sel, open.replies.Count) - 1];
            else if (board.Count > 0 && splash == 0) p = board[Mathf.Min(row, board.Count - 1)];
            else return;
            int now = p.vote == v ? 0 : v;
            p.score += now - p.vote;
            p.vote = now;
            Sfx.Play(Sfx.Hat, v > 0 ? 2.0f : 1.2f, 0.5f);
        }

        public static void Move(int dx, int dy)
        {
            deleting = deleting && dx > 0;
            if (open != null)
            {
                if (dy > 0 && tallBottom >= 0 && scroll < tallBottom || dy < 0 && tallTop >= 0 && scroll > tallTop)
                {
                    scroll += dy;
                }
                else if (dy != 0)
                {
                    sel = Mathf.Clamp(sel + dy, 0, open.replies.Count);
                    Phone.Click();
                }
                else if (dx < 0)
                {
                    PickPhoto(open);
                }
                else if (dx > 0 && open.mine)
                {
                    if (deleting)
                    {
                        board.Remove(open);
                        open = null;
                        deleting = false;
                    }
                    else
                    {
                        deleting = true;
                    }
                    Phone.Click();
                }
                return;
            }
            if (splash > 0) return;
            if (dy != 0 && board.Count > 0)
            {
                row = Phone.Mod(row + dy, board.Count);
                Phone.Click();
            }
            else if (dx > 0)
            {
                PhoneTyping.Begin("Post to The Dig", text => New(text, null));
            }
            else if (dx < 0)
            {
                PickPhoto(null);
            }
        }

        static void New(string text, string photo)
        {
            board.Insert(0, new Post { name = "OP", text = text, photo = photo, color = 0xFFFFD27A, time = Time.realtimeSinceStartup, mine = true, score = 1, vote = 1 });
            row = 0;
            nextReply = Mathf.Min(nextReply, Time.realtimeSinceStartup + Random.Range(6f, 14f));
        }

        // ---- a photo: Photos to pick it, then its caption, then back here ----

        public static Post photoFor;

        static void PickPhoto(Post thread)
        {
            Phone.Click();
            photoFor = thread;
            Phone.open = App.PHOTOS;
            PhonePhotos.Opened();
            PhonePhotos.fromYap = true;
        }

        /// <summary>Photos, Enter on one: write its caption, then it's posted (or the reply sent) and The Dig is back.</summary>
        public static void Picked(string file)
        {
            Post thread = photoFor;
            PhoneTyping.Begin(thread == null ? "A caption" : "A reply", text =>
            {
                if (thread == null) New(text, file);
                else Reply(thread, text, Time.realtimeSinceStartup, 1, file, true);
            }, true);
            Back(thread);
        }

        /// <summary>Back from Photos: the thread it was for open again (or the board).</summary>
        public static void Back(Post thread)
        {
            Phone.open = App.YAP;
            Opened();
            splash = 0;
            if (thread != null && board.Contains(thread)) open = thread;
        }

        public static void Enter()
        {
            if (splash > 0) return;
            if (open == null)
            {
                if (board.Count > 0)
                {
                    open = board[Mathf.Min(row, board.Count - 1)];
                    scroll = sel = 0;
                    tallTop = tallBottom = -1;
                    Phone.Click();
                }
                return;
            }
            Post t = open;
            PhoneTyping.Begin("A reply", text => Reply(t, text, Time.realtimeSinceStartup, 1, null, true));
        }

        public static bool Back()
        {
            if (open == null) return false;
            open = null;
            deleting = false;
            return true;
        }

        static Texture2D Picture(string file)
        {
            if (file == null) return null;
            if (!pictures.TryGetValue(file, out Texture2D t)) pictures[file] = t = PhonePhotos.Load(file);
            return t;
        }

        // ---- drawing ----

        public static void Render(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            if (splash > 0) Splash(g, font, x0, y0, w, h);
            else if (open != null) Thread(g, font, x0, y0, w, h);
            else List(g, font, x0, y0, w, h);
        }

        static void Splash(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            g.Fill(x0, y0, x0 + w, y0 + h, 0xFF15302A);
            int cx = x0 + w / 2, cy = y0 + h / 2 - 14, t = SPLASH - splash;
            int dig = (t / 4) % 2;
            g.Fill(cx - 1, cy - 12 + dig, cx + 1, cy + 2 + dig, 0xFFB98A55);
            g.Fill(cx - 3, cy - 13 + dig, cx + 3, cy - 11 + dig, 0xFFB98A55);
            g.Fill(cx - 4, cy + 2 + dig, cx + 4, cy + 9 + dig, 0xFFC8CDD4);
            g.Fill(cx - 3, cy + 9 + dig, cx + 3, cy + 10 + dig, 0xFFC8CDD4);
            g.Fill(x0 + 10, cy + 10, x0 + w - 10, cy + 13, 0xFF6B4A2E);
            for (int i = 0; i < t / 6 && i < 4; i++) g.Fill(cx + 8 + i * 2, cy + 9 - i, cx + 18 - i, cy + 10, 0xFF7E5A38);
            g.Push();
            g.Translate(cx, cy + 20);
            g.Scale(0.9f, 0.9f);
            g.DrawCenteredString(font, "What's the Scoop", 0, 0, 0xFFFFFFFF);
            g.Pop();
            Small(g, font, new string('.', 1 + (t / 5) % 3), cx, cy + 30, 0xFFAAAAAA, true);
        }

        static void List(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            PhoneUi.Right(g, font, "← photo", x0 + w - 6, y0 - 13.5f, PhoneUi.TINY, 0xFF7FE0C8);
            PhoneUi.Right(g, font, "= − vote", x0 + w - 6, y0 - 8, PhoneUi.TINY, 0xFF7FE0C8);
            if (board.Count == 0)
            {
                PhoneUi.Center(g, font, "Nothing here yet", x0 + w / 2f, y0 + h / 2f - 14, PhoneUi.BODY, PhoneUi.INK);
                PhoneUi.Center(g, font, "Post the first one", x0 + w / 2f, y0 + h / 2f - 5, PhoneUi.SMALL, 0xFF9FC4BA);
                return;
            }
            int rowH = 24, rows = Mathf.Max(1, (h - 1) / rowH), pick = Mathf.Min(row, board.Count - 1);
            int first = Mathf.Max(0, Mathf.Min(pick - rows / 2, board.Count - rows));
            for (int i = first; i < Mathf.Min(board.Count, first + rows); i++)
            {
                Post t = board[i];
                int y = y0 + 1 + (i - first) * rowH;
                Draw.RoundRect(g, x0 + 3, y, w - 6, rowH - 2, 4, i == pick ? 0xFF2A5348 : 0xFF183A32);
                var lines = font.Split((t.photo != null ? "▣ " : "") + (t.text.Length == 0 ? "(a photo)" : t.text), (int)((w - 10) / TEXT));
                for (int j = 0; j < Mathf.Min(2, lines.Count); j++) PhoneUi.Text(g, font, lines[j], x0 + 6, y + 2 + j * LINE, TEXT, 0xFFFFFFFF);
                string meta = t.replies.Count + (t.replies.Count == 1 ? " reply" : " replies") + " · " + Ago(t.time) + (t.mine ? " · yours" : "");
                Score(g, font, x0 + w - 6, y + 15.5f, t.score, t.vote);
                Small(g, font, meta, x0 + 6, y + 15.5f, t.mine ? 0xFFFFD27A : 0xFF8FB3A9, false);
            }
        }

        static int PictureHeight(string photo, int w, int pictureH)
        {
            Texture2D img = Picture(photo);
            return img != null ? Draw.R(img.height * Mathf.Min((w - 8f) / img.width, (float)pictureH / img.height)) : 24;
        }

        static void Thread(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            Post t = open;
            int wrap = (int)((w - 10) / TEXT), pictureH = 50;
            var items = new List<Post> { t };
            items.AddRange(t.replies);
            sel = Mathf.Min(sel, items.Count - 1);
            int y = y0 + 3 - scroll * LINE, selTop = 0, selBottom = 0;
            for (int k = 0; k < items.Count; k++)
            {
                Post it = items[k];
                var lines = font.Split(it.text, wrap);
                string name = (k == 0 ? "OP" : it.name) + (it.mine ? " (you)" : "") + " · " + Ago(it.time);
                int top = y;
                if (k == sel)
                {
                    int ih = LINE + 1 + (it.photo != null ? PictureHeight(it.photo, w, pictureH) + 2 : 0) + lines.Count * LINE + 3;
                    int a = Mathf.Max(top - 1, y0), b = Mathf.Min(top + ih, y0 + h);
                    if (b > a) g.Fill(x0 + 2, a, x0 + w - 2, b, 0xFF2A5348);
                    selTop = top - (y0 + 3 - scroll * LINE);
                    selBottom = selTop + ih;
                }
                if (y + LINE > y0 && y < y0 + h)
                {
                    Small(g, font, name, x0 + 4, y, k == 0 ? 0xFFFFD27A : it.color, false);
                    Score(g, font, x0 + w - 4, y, it.score, it.vote);
                }
                y += LINE + 1;
                if (it.photo != null)
                {
                    Texture2D img = Picture(it.photo);
                    int ph = PictureHeight(it.photo, w, pictureH);
                    if (y >= y0 && y + ph <= y0 + h)
                    {
                        if (img != null) PhoneUi.Picture(g, img, x0 + 4, y, Draw.R(img.width * ((float)ph / img.height)), ph, 2);
                        else g.Fill(x0 + 4, y, x0 + 40, y + ph, 0x40FFFFFF);
                    }
                    y += ph + 2;
                }
                foreach (string l in lines)
                {
                    if (y >= y0 && y + LINE <= y0 + h) PhoneUi.Text(g, font, l, x0 + 4, y, TEXT, 0xFFEEEEEE);
                    y += LINE;
                }
                y += 3;
                if (k == 0)
                {
                    if (y - 2 >= y0 && y - 2 < y0 + h) Draw.Rect(g, x0 + 4, y - 2, x0 + w - 4, y - 1.75f, 0x50FFFFFF);
                    y += 2;
                }
            }
            int total = y + scroll * LINE - y0;
            scroll = Mathf.Min(scroll, Mathf.Max(0, (total - h) / LINE + 1));
            int topScroll = Mathf.Max(0, selTop / LINE), bottomScroll = Mathf.Max(0, (selBottom - h + 4 + LINE - 1) / LINE);
            tallTop = bottomScroll > topScroll ? topScroll : -1;
            tallBottom = bottomScroll > topScroll ? bottomScroll : -1;
            if (bottomScroll > topScroll) scroll = Mathf.Max(topScroll, Mathf.Min(bottomScroll, scroll));
            else if (selTop < scroll * LINE) scroll = topScroll;
            else if (selBottom > scroll * LINE + h - 4) scroll = bottomScroll;
            if (deleting)
            {
                Draw.RoundRect(g, x0 + 3, y0 + h - 10, w - 6, 9, 4.5f, 0xFFA02828);
                Small(g, font, "→ again: delete your post", x0 + w / 2f, y0 + h - 7, 0xFFFFFFFF, true);
            }
        }

        /// <summary>A score, right-aligned at x: up arrow, the number, down arrow, your vote's arrow lit (orange up, blue down).</summary>
        static void Score(Gui g, PhoneFont font, float x, float y, int score, int vote)
        {
            string up = "▲", down = "▼", n = " " + score + " ";
            float wDown = font.Width(down) * TEXT, wN = font.Width(n) * TEXT, wUp = font.Width(up) * TEXT;
            Small(g, font, down, x - wDown, y, vote < 0 ? 0xFF6FA8FF : 0xFF777777, false);
            Small(g, font, n, x - wDown - wN, y, score > 0 ? 0xFFFFB060 : score < 0 ? 0xFF6FA8FF : 0xFFCCCCCC, false);
            Small(g, font, up, x - wDown - wN - wUp, y, vote > 0 ? 0xFFFF8A3D : 0xFF777777, false);
        }

        static void Small(Gui g, PhoneFont font, string s, float x, float y, uint color, bool centred)
        {
            g.Push();
            g.Translate(x, y);
            g.Scale(TEXT, TEXT);
            string fit = font.SubstrByWidth(s, (int)(86 / TEXT));
            if (centred) g.DrawCenteredString(font, fit, 0, 0, color);
            else g.DrawString(font, fit, 0, 0, color, false);
            g.Pop();
        }
    }
}
