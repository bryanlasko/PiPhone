using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The people in the phone. In the game they are the other players on the server; here they live only in the phone:
    /// made-up friends who are "on" or not, text back, answer and make calls, talk in Discord and share where they
    /// are in Find My. Each has a color and their initial for a face, as the game shows a player's skin.
    /// </summary>
    public sealed class Contact
    {
        public readonly string name;
        public readonly uint color;
        public bool online, shares;
        public Vector3 place;                                       // where they are, in meters from you (x east, y up, z north)
        public string where;                                        // in plain words, for Find My
        public readonly string[] chatter;                           // what they say, in texts, calls and Discord

        public Contact(string name, uint color, bool online, bool shares, Vector3 place, string where, params string[] chatter)
        {
            this.name = name;
            this.color = color;
            this.online = online;
            this.shares = shares;
            this.place = place;
            this.where = where;
            this.chatter = chatter;
        }

        public string Say() => chatter[Random.Range(0, chatter.Length)];
    }

    public static class Contacts
    {
        public static readonly List<Contact> all = new List<Contact>
        {
            new Contact("Holly", 0xFFD64545, true, true, new Vector3(-120, 4, 220), "At the ice rink",
                "omg the snow is SO good today", "come sledding later?", "lol", "wait really??", "i'm making hot cocoa", "brb",
                "did you see the lights on main street", "that's so jolly of you"),
            new Contact("Noel", 0xFF3E8ED0, true, true, new Vector3(520, 12, -80), "At the tree farm",
                "yo", "bet", "just finished wrapping presents", "who took the last cookie", "send pics", "the tree is huge this year",
                "sounds good", "hahaha"),
            new Contact("Ivy", 0xFF3FA66B, true, true, new Vector3(35, 0, 60), "Next door",
                "hiii", "you around?", "the snowman is done!!", "i'm cold", "my phone is at 4%", "okay okay", "love that",
                "are we still doing secret santa"),
            new Contact("Nick", 0xFFE0A030, true, false, new Vector3(0, 0, 0), "",
                "sup", "on my way", "lmao", "can't talk, baking", "the elves are on strike", "nice", "ho ho ho"),
            new Contact("Carol", 0xFF9B59D0, false, false, new Vector3(0, 0, 0), "",
                "sorry was asleep", "tomorrow?", "merry christmas!!", "ok"),
        };

        public static Contact Named(string name) => all.Find(c => c.name == name);

        /// <summary>Once a tick: those sharing wander a little; now and then someone comes on or goes off.</summary>
        public static void Tick()
        {
            if (Phone.ticks % 20 != 0) return;
            foreach (Contact c in all)
            {
                if (c.shares) c.place += new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
            }
            if (Random.value < 0.004f)
            {
                Contact c = Named("Carol");
                c.online = !c.online;
                if (c.online) PhoneTexts.Answer(c);
            }
        }
    }

    /// <summary>A text, and a conversation with someone (the game's TextsPayload.Text and Thread).</summary>
    public sealed class Text
    {
        public readonly bool mine;
        public readonly string text;
        public readonly float time;

        public Text(bool mine, string text, float time)
        {
            this.mine = mine;
            this.text = text;
            this.time = time;
        }

        public Text(bool mine, string text) : this(mine, text, Time.realtimeSinceStartup) { }
    }

    public sealed class Thread
    {
        public readonly Contact who;
        public readonly List<Text> texts = new List<Text>();
        public int unread;
        public string waiting;                                      // your last text, not answered yet

        public Thread(Contact who) => this.who = who;
        public Text Last => texts[texts.Count - 1];
    }

    /// <summary>
    /// What the friends do on their own: answer your texts a few seconds later (something that fits, if they can tell),
    /// text you out of the blue now and then, and call you once in a while.
    /// </summary>
    public static class Friends
    {
        struct Later
        {
            public float at;
            public System.Action what;
        }

        static readonly List<Later> later = new List<Later>();
        static float nextText = 75, nextCall = 160;

        public static void After(float seconds, System.Action what) => later.Add(new Later { at = Time.realtimeSinceStartup + seconds, what = what });

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (now >= later[i].at)
                {
                    var w = later[i].what;
                    later.RemoveAt(i);
                    w();
                }
            }
            if (now > nextText)
            {
                nextText = now + Random.Range(90f, 240f);
                var on = Contacts.all.FindAll(c => c.online);
                if (on.Count > 0)
                {
                    Contact c = on[Random.Range(0, on.Count)];
                    PhoneTexts.Receive(c, c.Say());
                }
            }
            if (now > nextCall && !Phone.away && !PhoneLock.locked)
            {
                nextCall = now + Random.Range(240f, 480f);
                var on = Contacts.all.FindAll(c => c.online);
                if (on.Count > 0 && PhoneCall.state == PhoneCall.NONE) PhoneCall.Incoming(on[Random.Range(0, on.Count)]);
            }
        }

        /// <summary>What someone says back to a text: an answer that fits what you said if it's plain, else their own chatter.</summary>
        public static string Answer(Contact c, string said)
        {
            string s = said.ToLowerInvariant();
            if (s.Contains("hi") || s.Contains("hey") || s.Contains("hello") || s.Contains("yo")) return Pick("hey!!", "heyyy", "hi :)", "yo what's up");
            if (s.Contains("merry") || s.Contains("christmas")) return Pick("merry christmas!!", "MERRY CHRISTMAS", "happy holidays :D");
            if (s.Contains("?")) return Pick("hmm maybe", "yeah for sure", "idk ask nick", "no way", "100%", "let me check");
            if (s.Contains("lol") || s.Contains("haha") || s.Contains("lmao")) return Pick("LMAO", "hahaha", "dead");
            return c.Say();
        }

        static string Pick(params string[] a) => a[Random.Range(0, a.Length)];
    }
}
