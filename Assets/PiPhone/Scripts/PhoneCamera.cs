using System.IO;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The Camera app. In the game the whole screen becomes the viewfinder (Minecraft's own view, zoomed) and a photo is
    /// a screenshot; here the phone has real lenses: a camera on its back, beside the flash, and one in the pill on its
    /// front for selfies, and the screen shows what the lens sees, as a real phone does. Left and right change the lens
    /// (.5x to 5x; the selfie's 1x, .5x and .3x), up or down turns to the selfie camera and back, Enter takes the photo
    /// (a PNG in the Photos folder). Then, as in the game, "Send to #general?": Enter sends it, Backspace keeps it.
    /// </summary>
    public static class PhoneCamera
    {
        public static readonly float[] ZOOMS = { 0.5f, 1, 2, 3, 5 };
        static readonly string[] LENSES = { ".5", "1", "2", "3", "5" };
        public static readonly string[] SELFIE_LENSES = { "1x", ".5x", ".3x" };
        static readonly float[] SELFIE_FOVS = { 64, 82, 100 };    // up and down, in degrees (the game's 100, 125 and 145 across)
        const float FOV = 66;                                       // the 1x lens, up and down
        public const int PHOTO_W = 900, PHOTO_H = 1900;             // the screen's shape

        public static int zoom = 1, selfieLens = 1;
        public static bool selfie;
        public static string justTaken;                             // waiting for "send to #general?"
        public static Camera lens;
        public static RenderTexture view;
        static float fov = FOV, flashAt = -9, turnedAt = -9;
        static Texture2D last;                                      // the last photo, small, for the corner

        // where the lenses are on the model (millimeters): beside the flash on the back, in the pill on the front
        static readonly Vector3 BACK = new Vector3(18, 62, 7), FRONT = new Vector3(6, 66.5f, -5);

        public static string Folder
        {
            get
            {
                string f = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(f);
                return f;
            }
        }

        /// <summary>Destroy, in Play or in the editor's own runs (the screenshots).</summary>
        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public static void Opened()
        {
            selfie = false;
            zoom = 1;
            selfieLens = 1;
            justTaken = null;
            fov = FOV;
        }

        public static void Move(int dx, int dy)
        {
            if (justTaken != null) return;
            if (dx != 0 && selfie)
            {
                int z = Mathf.Clamp(selfieLens + dx, 0, SELFIE_LENSES.Length - 1);
                if (z != selfieLens) selfieLens = z;
            }
            else if (dx != 0)
            {
                int z = Mathf.Clamp(zoom + dx, 0, ZOOMS.Length - 1);
                if (z != zoom) zoom = z;
            }
            else
            {
                selfie = !selfie;
                turnedAt = Time.realtimeSinceStartup;
            }
            Phone.Click();
        }

        public static void Enter()
        {
            if (justTaken != null)                                  // "send to #general?": yes
            {
                PhoneDiscord.SendPhoto(justTaken);
                justTaken = null;
                Phone.Click();
                return;
            }
            Shoot();
        }

        /// <summary>Backspace: "send to #general?": no, keep it on the phone.</summary>
        public static bool Back()
        {
            if (justTaken == null) return false;
            justTaken = null;
            return true;
        }

        /// <summary>The lens where it is on the phone, looking out of its side, as wide as the lens picked.</summary>
        public static void Aim(Transform phone)
        {
            if (lens == null) return;
            float want = selfie ? SELFIE_FOVS[selfieLens] : 2 * Mathf.Atan(Mathf.Tan(FOV * 0.5f * Mathf.Deg2Rad) / ZOOMS[zoom]) * Mathf.Rad2Deg;
            fov = Mathf.Abs(want - fov) < 0.2f ? want : fov + (want - fov) * (Application.isPlaying ? Mathf.Min(1, Time.unscaledDeltaTime * 14) : 1);
            lens.fieldOfView = fov;
            lens.transform.position = phone.TransformPoint(selfie ? FRONT : BACK);
            lens.transform.rotation = phone.rotation * (selfie ? Quaternion.Euler(0, 180, 0) : Quaternion.identity);
            lens.cullingMask = ~(1 << PiPhoneApp.FLAT_LAYER) & (selfie ? ~0 : ~(1 << PiPhoneApp.SELF_LAYER));
        }

        static void Shoot()
        {
            if (lens == null) return;
            var rt = new RenderTexture(PHOTO_W, PHOTO_H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            lens.targetTexture = rt;
            lens.Render();
            lens.targetTexture = view;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(PHOTO_W, PHOTO_H, TextureFormat.RGB24, false, true);
            tex.ReadPixels(new Rect(0, 0, PHOTO_W, PHOTO_H), 0, 0);
            RenderTexture.active = was;
            rt.Release();
            Kill(rt);
            if (selfie)                                             // a selfie is kept as you saw it, mirrored
            {
                Color32[] px = tex.GetPixels32();
                for (int y = 0; y < PHOTO_H; y++)
                {
                    int row = y * PHOTO_W;
                    System.Array.Reverse(px, row, PHOTO_W);
                }
                tex.SetPixels32(px);
            }
            tex.Apply();
            string file = Path.Combine(Folder, "photo_" + System.DateTime.Now.ToString("yyyy-MM-dd_HH.mm.ss") + ".png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            if (last != null) Kill(last);
            last = tex;
            flashAt = Time.realtimeSinceStartup;
            Sfx.Play(Sfx.Shutter, 1, 0.7f);
            justTaken = file;
        }

        public static void Render(Gui g, PhoneFont font)
        {
            int x0 = PhoneHud.SX0, x1 = PhoneHud.SX1, y0 = PhoneHud.SY0, y1 = PhoneHud.SY1, soft = PhoneHud.SOFT;
            float mid = PhoneHud.W / 2f;
            if (view != null)
            {
                float tw = view.width, th = view.height;
                if (selfie) g.Blit(view, x0, y0, x1 - x0, y1 - y0, tw, 0, -tw, th, tw, th);
                else g.Blit(view, x0, y0, x1 - x0, y1 - y0, 0, 0, tw, th, tw, th);
            }
            float turned = Time.realtimeSinceStartup - turnedAt;      // turning round: a moment of black, as a phone does
            if (turned < 0.25f) g.Fill(x0, y0, x1, y1, PhoneUi.Alpha(0xFF000000, Draw.R(255 * (1 - turned / 0.25f))));
            g.FillGradient(x0, y0, x1, PhoneHud.TOP + 6, 0x90000000, 0x00000000);
            g.Fill(x0, soft - 34, x1, soft, 0xA0000000);
            // the lenses
            string[] names = selfie ? SELFIE_LENSES : LENSES;
            int pick = selfie ? selfieLens : zoom;
            float gap = 11, lx = mid - (names.Length - 1) * gap / 2, ly = soft - 42;
            Draw.RoundRect(g, lx - 6.5f, ly - 4.5f, (names.Length - 1) * gap + 13, 9, 4.5f, 0x66000000);
            for (int i = 0; i < names.Length; i++)
            {
                float cx = lx + i * gap;
                bool on = i == pick;
                if (on) PhoneUi.Circle(g, cx, ly, 4, 0xCC1C1C1E);
                string label = on && !selfie ? names[i] + "×" : names[i];
                PhoneUi.Center(g, font, label, cx, ly - 2, on ? 0.55f : 0.45f, on ? PhoneUi.YELLOW : PhoneUi.INK);
            }
            // the shutter, the last photo, the turn-round button
            float sy = soft - 17;
            PhoneUi.Ring(g, mid, sy, 10.5f, 1.25f, 0xFFFFFFFF);
            PhoneUi.Circle(g, mid, sy, 8.5f, 0xFFFFFFFF);
            if (last != null) PhoneUi.Cover(g, last, x0 + 8, sy - 7, 14, 14, 2.5f);
            else Draw.RoundRect(g, x0 + 8, sy - 7, 14, 14, 2.5f, 0xFF2C2C30);
            PhoneUi.Circle(g, x1 - 15, sy, 7, 0x40FFFFFF);
            PhoneUi.Center(g, font, "↕", x1 - 15, sy - 3, 0.7f, PhoneUi.INK);
            PhoneUi.Center(g, font, selfie ? "SELFIE" : "PHOTO", mid, soft - 32, 0.45f, PhoneUi.YELLOW);
            // the flash of the shutter
            float since = Time.realtimeSinceStartup - flashAt;
            if (since < 0.3f) g.Fill(x0, y0, x1, y1, PhoneUi.Alpha(0xFFFFFFFF, Draw.R(230 * (1 - since / 0.3f))));
            // "send to #general?"
            if (justTaken != null && since > 0.25f)
            {
                float w = x1 - x0 - 12, h = 24, y = PhoneHud.CONTENT + 46;
                Draw.RoundRect(g, x0 + 6, y, w, h, 6, 0xF01C1C1E);
                PhoneUi.Center(g, font, "Send to #general?", mid, y + 4, PhoneUi.BODY, PhoneUi.INK);
                PhoneUi.Center(g, font, "⏎ Send    ⌫ Keep", mid, y + 14, PhoneUi.SMALL, PhoneUi.INK2);
            }
        }
    }
}
