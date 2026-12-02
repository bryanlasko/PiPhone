using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The Photos app (the game's PhonePhotos): the pictures in the phone's Photos folder, newest first, so every photo
    /// from the Camera is here (and any PNG or JPEG you drop in it). Left and right go through them; Enter, then Enter
    /// again, sends the one showing to #general in Discord; up makes it the wallpaper ("Your photo" in Settings).
    /// </summary>
    public static class PhonePhotos
    {
        const int MAX = 300;
        static List<string> photos = new List<string>();
        public static int index;
        public static bool confirm;                                 // Enter once: "send?"; Enter again sends
        public static bool fromDiscord;                             // picked from Discord (← there): back to it after
        public static bool fromYap;                                 // picked from The Dig: a caption, posted there
        static string shown;
        static Texture2D picture;
        static bool broken;

        public static void Opened()
        {
            confirm = false;
            fromDiscord = fromYap = false;
            index = 0;
            var list = new List<string>();
            foreach (string f in Directory.GetFiles(PhoneCamera.Folder))
            {
                string n = f.ToLowerInvariant();
                if (n.EndsWith(".png") || n.EndsWith(".jpg") || n.EndsWith(".jpeg")) list.Add(f);
            }
            list.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            photos = list.Count > MAX ? list.GetRange(0, MAX) : list;
        }

        public static string Showing => photos.Count == 0 ? null : photos[Mathf.Min(index, photos.Count - 1)];

        public static void Move(int dx, int dy)
        {
            if (photos.Count == 0) return;
            if (dx != 0)
            {
                index = Mathf.Clamp(index + dx, 0, photos.Count - 1);
                confirm = false;
                Phone.Click();
            }
            else if (dy < 0)                                        // the wallpaper
            {
                Phone.wallpaperPhoto = Showing;
                Phone.wallpaper = Phone.WALLPAPERS.Length;
                Phone.Save();
                PhoneHud.Toast("Now your wallpaper");
                Phone.Click();
            }
        }

        public static void Enter()
        {
            if (photos.Count == 0) return;
            if (fromYap)
            {
                fromYap = false;
                PhoneYap.Picked(Showing);
                return;
            }
            if (!confirm)
            {
                confirm = true;
                Phone.Click();
                return;
            }
            confirm = false;
            PhoneDiscord.SendPhoto(Showing);
            Phone.Click();
            if (fromDiscord)                                        // back to the chat it came from
            {
                fromDiscord = false;
                Phone.open = App.DISCORD;
                PhoneDiscord.Opened();
            }
            else
            {
                PhoneHud.Toast("Sent to #general");
            }
        }

        public static bool Back()
        {
            if (confirm)
            {
                confirm = false;
                return true;
            }
            if (fromDiscord)
            {
                fromDiscord = false;
                Phone.open = App.DISCORD;
                PhoneDiscord.Opened();
                return true;
            }
            if (fromYap)
            {
                fromYap = false;
                PhoneYap.Back(PhoneYap.photoFor);
                return true;
            }
            return false;
        }

        /// <summary>A picture file read into a texture (its colors as they are: the phone's pictures aren't converted).</summary>
        public static Texture2D Load(string file)
        {
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                if (tex.LoadImage(File.ReadAllBytes(file))) return tex;
                PhoneCamera.Kill(tex);
            }
            catch (IOException)
            {
            }
            return null;
        }

        static void Show(string file)
        {
            if (file == shown) return;
            PhoneCamera.Kill(picture);
            shown = file;
            picture = Load(file);
            broken = picture == null;
        }

        public static void Render(Gui g, PhoneFont font, int x0, int y0, int w, int h)
        {
            float cx = x0 + w / 2f;
            if (photos.Count == 0)
            {
                float my = y0 + h / 2f - 24;
                Draw.RoundRect(g, cx - 11, my + 2, 22, 15, 3.5f, PhoneUi.PICKED);
                Draw.RoundRect(g, cx - 4, my, 8, 4, 1.5f, PhoneUi.PICKED);
                PhoneUi.Circle(g, cx, my + 9.5f, 4.5f, 0xFF000000);
                PhoneUi.Circle(g, cx, my + 9.5f, 2.75f, PhoneUi.PICKED);
                PhoneUi.Center(g, font, "No photos yet", cx, my + 24, PhoneUi.BODY, PhoneUi.INK);
                PhoneUi.Center(g, font, "Take one with the Camera", cx, my + 33, PhoneUi.SMALL, PhoneUi.INK2, w - 6);
                return;
            }
            index = Mathf.Min(index, photos.Count - 1);
            string file = photos[index];
            Show(file);
            PhoneUi.Center(g, font, File.GetLastWriteTime(file).ToString("d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture), cx, y0 + 2, PhoneUi.SMALL, PhoneUi.INK);
            int top = y0 + 12, room = h - 34;
            if (!broken && picture != null)
            {
                float s = Mathf.Min((w - 4f) / picture.width, (float)room / picture.height);
                float dw = picture.width * s, dh = picture.height * s;
                PhoneUi.Picture(g, picture, x0 + (w - dw) / 2, top + (room - dh) / 2, dw, dh, 3);
            }
            else
            {
                PhoneUi.Center(g, font, "Can't show this one", cx, top + room / 2f - 3, PhoneUi.SMALL, PhoneUi.INK2);
            }
            float by = y0 + h - 19;
            Draw.RoundRect(g, cx - 20, by, 40, 1.5f, 0.75f, 0x40FFFFFF);
            float mark = Mathf.Max(4, 40f / photos.Count), at = photos.Count < 2 ? 0 : (40 - mark) * index / (photos.Count - 1f);
            Draw.RoundRect(g, cx - 20 + at, by, mark, 1.5f, 0.75f, PhoneUi.INK);
            PhoneUi.Center(g, font, (index + 1) + " of " + photos.Count, cx, by + 3.5f, PhoneUi.TINY, PhoneUi.INK2);
            if (confirm)
            {
                string ask = "⏎ again sends it to #general";
                float aw = Mathf.Min(w - 6, PhoneUi.Width(font, ask, PhoneUi.TINY + 0.05f) + 8);
                Draw.RoundRect(g, cx - aw / 2, by + 9, aw, 8, 4, 0xFF4A3A12);
                PhoneUi.Center(g, font, ask, cx, by + 11, PhoneUi.TINY + 0.05f, 0xFFFFD27A, aw - 6);
            }
        }
    }

    /// <summary>A photo as the wallpaper (the game's PhoneWallpaper): read once, drawn cut to the screen from its middle.</summary>
    public static class PhoneWallpaper
    {
        static string loaded;
        static Texture2D tex;

        public static Texture2D Get(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (file != loaded)
            {
                PhoneCamera.Kill(tex);
                loaded = file;
                tex = File.Exists(file) ? PhonePhotos.Load(file) : null;
            }
            return tex;
        }
    }
}
