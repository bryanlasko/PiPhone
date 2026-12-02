using System.Collections.Generic;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// Minecraft's GuiGraphics, as much of it as the phone uses: rectangles, top-to-bottom gradients, pictures and text,
    /// moved and scaled by a stack of poses, drawn straight into a render texture. The phone's Java code draws with
    /// exactly these calls, so its screens port line for line. Colors are 0xAARRGGBB, as in the game.
    /// </summary>
    public sealed class Gui
    {
        static Material picture, text;
        readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();
        Matrix4x4 pose = Matrix4x4.identity;
        Color tint = Color.white;

        static Material Make(bool isText)
        {
            var m = new Material(Shader.Find("PiPhone/Gui")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetFloat("_Text", isText ? 1 : 0);
            return m;
        }

        /// <summary>Start drawing into target, whose picture covers x0..x1 across and y0..y1 down (y down, as in the game).</summary>
        public void Begin(RenderTexture target, float x0, float x1, float y0, float y1)
        {
            if (picture == null)
            {
                picture = Make(false);
                text = Make(true);
            }
            stack.Clear();
            pose = Matrix4x4.identity;
            tint = Color.white;
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(x0, x1, y1, y0);
            GL.Clear(true, true, new Color(0, 0, 0, 0));
        }

        public void End()
        {
            GL.PopMatrix();
            RenderTexture.active = null;
        }

        // ---- the pose ----

        public void Push() => stack.Push(pose);
        public void Pop() => pose = stack.Pop();
        public void Translate(float x, float y) => pose *= Matrix4x4.Translate(new Vector3(x, y, 0));
        public void Scale(float x, float y) => pose *= Matrix4x4.Scale(new Vector3(x, y, 1));
        /// <summary>Turns what's drawn after clockwise on the screen (degrees), as the game's Axis.ZP.rotationDegrees.</summary>
        public void Rotate(float degrees) => pose *= Matrix4x4.Rotate(Quaternion.Euler(0, 0, degrees));

        /// <summary>RenderSystem.setShaderColor: everything drawn after is multiplied by it.</summary>
        public void SetColor(float r, float g, float b, float a) => tint = new Color(r, g, b, a);

        // ---- drawing ----

        static Color Argb(uint c) => new Color((c >> 16 & 0xFF) / 255f, (c >> 8 & 0xFF) / 255f, (c & 0xFF) / 255f, (c >> 24) / 255f);

        void Corner(Color c, float u, float v, float x, float y)
        {
            GL.TexCoord2(u, v);
            GL.MultiTexCoord3(1, c.r * tint.r, c.g * tint.g, c.b * tint.b);
            GL.MultiTexCoord2(2, c.a * tint.a, 0);
            Vector3 p = pose.MultiplyPoint3x4(new Vector3(x, y, 0));
            GL.Vertex3(p.x, p.y, 0);
        }

        void Quad(Material m, Texture tex, float x0, float y0, float x1, float y1, Color top, Color bottom, float u0, float v0, float u1, float v1)
        {
            m.mainTexture = tex != null ? tex : Texture2D.whiteTexture;
            m.SetPass(0);
            GL.Begin(GL.QUADS);
            Corner(top, u0, v0, x0, y0);
            Corner(bottom, u0, v1, x0, y1);
            Corner(bottom, u1, v1, x1, y1);
            Corner(top, u1, v0, x1, y0);
            GL.End();
        }

        /// <summary>GuiGraphics.fill.</summary>
        public void Fill(float x0, float y0, float x1, float y1, uint color)
        {
            if (x0 > x1) (x0, x1) = (x1, x0);
            if (y0 > y1) (y0, y1) = (y1, y0);
            if ((color >> 24) == 0) return;
            Color c = Argb(color);
            Quad(picture, null, x0, y0, x1, y1, c, c, 0, 0, 1, 1);
        }

        /// <summary>GuiGraphics.fillGradient: top color at the top, bottom at the bottom.</summary>
        public void FillGradient(float x0, float y0, float x1, float y1, uint top, uint bottom)
        {
            Quad(picture, null, x0, y0, x1, y1, Argb(top), Argb(bottom), 0, 0, 1, 1);
        }

        /// <summary>GuiGraphics.blit: u, v, uw by vh of a tw by th picture, drawn w by h at x, y (vh below 0: upside down).</summary>
        public void Blit(Texture tex, float x, float y, float w, float h, float u, float v, float uw, float vh, float tw, float th)
        {
            Quad(picture, tex, x, y, x + w, y + h, Color.white, Color.white, u / tw, 1 - v / th, (u + uw) / tw, 1 - (v + vh) / th);
        }

        /// <summary>The whole picture, w by h at x, y.</summary>
        public void Blit(Texture tex, float x, float y, float w, float h) => Blit(tex, x, y, w, h, 0, 0, 1, 1, 1, 1);

        // ---- text ----

        /// <summary>Font.adjustColor: a color with no alpha given is solid.</summary>
        static uint Solid(uint c) => (c & 0xFC000000) == 0 ? c | 0xFF000000 : c;

        /// <summary>GuiGraphics.drawString; shadow as the phone's font draws it (soft: faint, half a pixel off).</summary>
        public int DrawString(PhoneFont font, string s, float x, float y, uint color, bool shadow = true)
        {
            if (string.IsNullOrEmpty(s)) return (int)x;
            color = Solid(color);
            if (shadow)
            {
                int a = Mathf.RoundToInt((color >> 24) * 0.42f);
                if (a >= 8) Glyphs(font, s, x + 0.45f, y + 0.45f, (uint)a << 24);
            }
            Glyphs(font, s, x, y, color);
            return (int)x + font.Width(s);
        }

        /// <summary>GuiGraphics.drawCenteredString (with the shadow, as the game's does).</summary>
        public void DrawCenteredString(PhoneFont font, string s, int x, int y, uint color)
        {
            DrawString(font, s, x - font.Width(s) / 2, y, color, true);
        }

        void Glyphs(PhoneFont font, string s, float x, float y, uint color)
        {
            Color c = Argb(color);
            font.Prepare(s);
            foreach (var g in font.Layout(s, x, y))
            {
                text.mainTexture = g.texture;
                text.SetPass(0);
                GL.Begin(GL.QUADS);
                Corner(c, g.tl.x, g.tl.y, g.x0, g.y0);                  // (a glyph may lie turned in the font's texture)
                Corner(c, g.bl.x, g.bl.y, g.x0, g.y1);
                Corner(c, g.br.x, g.br.y, g.x1, g.y1);
                Corner(c, g.tr.x, g.tr.y, g.x1, g.y0);
                GL.End();
            }
        }
    }
}
