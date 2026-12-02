using UnityEngine;
using UnityEngine.Rendering;

namespace PiPhone
{
    /// <summary>
    /// The πPhone's 3D model: the same file the game draws (piphone.mesh, made by the games repo's
    /// tools/make_phone_model.py), four-cornered faces in millimeters about the phone's middle, each corner with its
    /// own color and how much of the dye it takes, and the display's faces with where on the screen's picture they are.
    /// Built as a Unity mesh with two parts: the body (submesh 0) and the display (submesh 1). Minecraft's z points out
    /// of the screen and Unity's into it, so z is turned round: the screen faces -z, toward a camera looking along +z.
    /// </summary>
    public static class PhoneModel
    {
        const int FLOATS = 10;                                      // a corner: place 3, direction 3, color 3, dye 1
        public static float width, height, thick;
        static float[] body, display;
        static Color32[] colors;
        static uint dyed;
        public static Mesh mesh;

        public static Mesh Load()
        {
            var bytes = Resources.Load<TextAsset>("PiPhone/piphone").bytes;
            int at = 0;
            int Int()
            {
                int v = bytes[at] << 24 | bytes[at + 1] << 16 | bytes[at + 2] << 8 | bytes[at + 3];
                at += 4;
                return v;
            }
            float Float() => System.BitConverter.Int32BitsToSingle(Int());
            if (Int() != 0x50495048 || Int() != 1) throw new System.Exception("not a phone model");   // "PIPH", version 1
            width = Float();
            height = Float();
            thick = Float();
            Float();
            Float();
            int faces = Int(), screens = Int();
            body = new float[faces * 4 * FLOATS];
            display = new float[screens * 4 * 5];
            for (int i = 0; i < body.Length; i++) body[i] = Float();
            for (int i = 0; i < display.Length; i++) display[i] = Float();

            int nb = faces * 4, nd = screens * 4;
            var verts = new Vector3[nb + nd];
            var normals = new Vector3[nb + nd];
            var uvs = new Vector2[nb + nd];
            for (int i = 0; i < nb; i++)
            {
                int o = i * FLOATS;
                verts[i] = new Vector3(body[o], body[o + 1], -body[o + 2]);
                normals[i] = new Vector3(body[o + 3], body[o + 4], -body[o + 5]);
            }
            for (int i = 0; i < nd; i++)
            {
                int o = i * 5;
                verts[nb + i] = new Vector3(display[o], display[o + 1], -display[o + 2]);
                normals[nb + i] = new Vector3(0, 0, -1);
                uvs[nb + i] = new Vector2(display[o + 3], 1 - display[o + 4]);   // the picture's top at the phone's top
            }
            mesh = new Mesh { name = "πPhone", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(Quads(0, faces), 0);
            mesh.SetTriangles(Quads(nb, screens), 1);
            colors = new Color32[nb + nd];
            dyed = 1;                                               // (not a color: the first Dye always fills them)
            Dye(Phone.color);
            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] Quads(int first, int count)
        {
            var t = new int[count * 6];
            for (int q = 0; q < count; q++)
            {
                int v = first + q * 4, o = q * 6;
                t[o] = v; t[o + 1] = v + 1; t[o + 2] = v + 2;
                t[o + 3] = v; t[o + 4] = v + 2; t[o + 5] = v + 3;
            }
            return t;
        }

        /// <summary>The body in a dye (0xRRGGBB): each corner's color times the dye as much as it takes it (PhoneModel.dye).</summary>
        public static void Dye(uint tint)
        {
            tint &= 0xFFFFFF;
            if (mesh == null || tint == dyed) return;
            float tr = (tint >> 16 & 0xFF) / 255f, tg = (tint >> 8 & 0xFF) / 255f, tb = (tint & 0xFF) / 255f;
            int n = body.Length / FLOATS;
            for (int i = 0; i < n; i++)
            {
                int o = i * FLOATS;
                float t = body[o + 9];
                colors[i] = new Color32(Channel(body[o + 6] * (1 - t + t * tr)), Channel(body[o + 7] * (1 - t + t * tg)), Channel(body[o + 8] * (1 - t + t * tb)), 255);
            }
            for (int i = n; i < colors.Length; i++) colors[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = colors;
            dyed = tint;
        }

        static byte Channel(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255), 0, 255);
    }
}
