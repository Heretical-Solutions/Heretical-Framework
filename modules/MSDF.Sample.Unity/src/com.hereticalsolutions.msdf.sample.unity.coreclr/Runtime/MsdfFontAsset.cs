using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heretical.Msdf
{
    [Serializable]
    public struct MsdfGlyphMetrics
    {
        public int codepoint;
        public int glyphIndex;

        [Tooltip("Glyph quad in em units, relative to the pen position on the baseline. X/Y is the lower-left corner.")]
        public Vector4 quad;

        [Tooltip("Glyph region inside the atlas texture, in UV space (x, y lower-left, width, height).")]
        public Vector4 uv;

        [Tooltip("Pen advance in em units.")]
        public float advance;

        [Tooltip("Whitespace glyphs occupy no atlas region but still advance the pen.")]
        public bool isWhitespace;
    }

    [Serializable]
    public struct MsdfFontMetrics
    {
        [Tooltip("Distance from the baseline to the top of the tallest glyph, in em units.")]
        public float ascender;
        [Tooltip("Distance from the baseline to the bottom of the deepest glyph, in em units (negative).")]
        public float descender;
        [Tooltip("Vertical distance between consecutive baselines, in em units.")]
        public float lineHeight;
        public float underlinePosition;
        public float underlineThickness;
    }

    [CreateAssetMenu(menuName = "MSDF/Font Asset", fileName = "MsdfFontAsset", order = 0)]
    public sealed class MsdfFontAsset : ScriptableObject
    {
        [Tooltip("The MSDF atlas. Distances live in RGB; the texture must be non-sRGB and uncompressed.")]
        public Texture2D atlas;

        [Tooltip("Material that samples this atlas. Created automatically by the atlas builder.")]
        public Material material;

        public MsdfFontMetrics metrics;

        [Tooltip("Pixel size (em height) the atlas was generated at. fontSize scales relative to this.")]
        public int samplePointSize;

        [Tooltip("Signed-distance range in atlas texels. The shader needs this to convert distance to coverage.")]
        public float distanceRange;

        [Tooltip("Atlas texture dimensions, kept explicitly so the shader does not depend on import settings.")]
        public Vector2Int atlasSize;

        [Tooltip("Glyph records keyed by Unicode codepoint.")]
        public List<MsdfGlyphMetrics> glyphs = new List<MsdfGlyphMetrics>();

        [Tooltip("Font family name reported by the font file.")]
        public string faceName;

        [Tooltip("True when the source font supplied kerning pairs, which are folded into the advances.")]
        public bool hasKerning;

        Dictionary<int, MsdfGlyphMetrics> lookup;

        public MsdfGlyphMetrics? GetGlyph(int codepoint)
        {
            if (lookup == null) BuildLookup();
            return lookup != null && lookup.TryGetValue(codepoint, out var g) ? g : (MsdfGlyphMetrics?)null;
        }

        public bool TryGetGlyph(int codepoint, out MsdfGlyphMetrics glyph)
        {
            if (lookup == null) BuildLookup();
            return lookup.TryGetValue(codepoint, out glyph);
        }

        public int GlyphCount => glyphs.Count;

        void BuildLookup()
        {
            lookup = new Dictionary<int, MsdfGlyphMetrics>(glyphs.Count);
            for (int i = 0; i < glyphs.Count; i++)
            {
                var g = glyphs[i];
                lookup[g.codepoint] = g;
            }
        }
    }
}
