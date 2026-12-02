using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The phone's typeface (phone.ttf, the medium cut of Inter the game uses) measured as Minecraft measures it: its
    /// font file says size 9.5, so a line is 9 units tall, letters sit on a baseline 7 down, and a string's width is its
    /// letters' advances added up and rounded up. Signs the typeface lacks (⌫ ⏎ ↑ ↔) come from the system's symbol font,
    /// as the game takes them from its own. Letters are rasterized large (PX) and drawn scaled down.
    /// </summary>
    public sealed class PhoneFont
    {
        const int PX = 48;
        const float SIZE = 9.5f, BASELINE = 7f;
        const float K = PX / SIZE;                                  // pixels of the rasterized font to one unit
        readonly Font main, fallback;

        public struct Glyph
        {
            public float x0, y0, x1, y1;
            public Vector2 tl, tr, bl, br;
            public Texture texture;
        }

        public PhoneFont(Font main)
        {
            this.main = main;
            fallback = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Segoe UI Emoji", "Segoe UI", "Arial Unicode MS", "Arial" }, PX);
        }

        Font For(char c) => main.HasCharacter(c) || fallback == null ? main : fallback;

        /// <summary>Puts the string's letters in the fonts' textures (call before Layout).</summary>
        public void Prepare(string s)
        {
            main.RequestCharactersInTexture(s, PX);
            fallback?.RequestCharactersInTexture(s, PX);
        }

        float Advance(char c)
        {
            Font f = For(c);
            f.RequestCharactersInTexture(c.ToString(), PX);
            return f.GetCharacterInfo(c, out CharacterInfo ci, PX) ? ci.advance / K : 0;
        }

        /// <summary>Font.width: the string's width in units, rounded up.</summary>
        public int Width(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            float w = 0;
            foreach (char c in s) w += Advance(c);
            return Mathf.CeilToInt(w);
        }

        public IEnumerable<Glyph> Layout(string s, float x, float y)
        {
            float pen = x, baseline = y + BASELINE;
            foreach (char c in s)
            {
                Font f = For(c);
                if (!f.GetCharacterInfo(c, out CharacterInfo ci, PX)) continue;
                if (ci.maxX > ci.minX && ci.maxY > ci.minY)
                {
                    yield return new Glyph
                    {
                        x0 = pen + ci.minX / K, x1 = pen + ci.maxX / K,
                        y0 = baseline - ci.maxY / K, y1 = baseline - ci.minY / K,
                        tl = ci.uvTopLeft, tr = ci.uvTopRight, bl = ci.uvBottomLeft, br = ci.uvBottomRight,
                        texture = f.material.mainTexture,
                    };
                }
                pen += ci.advance / K;
            }
        }

        /// <summary>Font.plainSubstrByWidth: as much of the start of s as fits in width.</summary>
        public string SubstrByWidth(string s, float width)
        {
            float w = 0;
            for (int i = 0; i < s.Length; i++)
            {
                w += Advance(s[i]);
                if (w > width) return s.Substring(0, i);
            }
            return s;
        }

        /// <summary>Font.split: s in lines no wider than width, broken between words (a word too long is broken where it must).</summary>
        public List<string> Split(string s, float width)
        {
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach (string word in s.Split(' '))
            {
                string tried = line.Length == 0 ? word : line + " " + word;
                if (Width(tried) <= width)
                {
                    line.Clear().Append(tried);
                    continue;
                }
                if (line.Length > 0) lines.Add(line.ToString());
                line.Clear();
                string rest = word;
                while (Width(rest) > width && rest.Length > 1)
                {
                    string part = SubstrByWidth(rest, width);
                    if (part.Length == 0) part = rest.Substring(0, 1);
                    lines.Add(part);
                    rest = rest.Substring(part.Length);
                }
                line.Append(rest);
            }
            if (line.Length > 0 || lines.Count == 0) lines.Add(line.ToString());
            return lines;
        }
    }
}
