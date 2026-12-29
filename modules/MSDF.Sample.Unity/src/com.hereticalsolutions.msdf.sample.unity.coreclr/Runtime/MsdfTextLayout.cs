using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heretical.Msdf
{
    public enum MsdfAlignmentOptions
    {
        TopLeft, TopCenter, TopRight, TopJustified,
        MiddleLeft, MiddleCenter, MiddleRight, MiddleJustified,
        BottomLeft, BottomCenter, BottomRight, BottomJustified,
    }

    public enum MsdfOverflowModes
    {
        Overflow,
        Truncate,
        Ellipsis,
    }

    [Flags]
    public enum MsdfFontStyle
    {
        Regular = 0,
        Bold = 1,
        Italic = 2,
        BoldItalic = 3,
    }

    public struct MsdfTextInput
    {
        public string text;
        public MsdfFontAsset font;
        public float fontSize;
        public MsdfFontStyle style;
        public Color color;
        public float paddingLeft, paddingRight, paddingTop, paddingBottom;
        public float rectWidth, rectHeight;
        public bool wrapEnabled;
        public MsdfOverflowModes overflow;
        public MsdfAlignmentOptions alignment;
        public float lineSpacing;
        public float paragraphSpacing;
        public float characterSpacing;
        public float wordSpacing;
        public bool underline;
        public bool strikethrough;
    }

    public struct MsdfMeshData
    {
        public List<Vector3> vertices;
        public List<Vector2> uvs;
        public List<Vector2> uvs1;
        public List<Color> colors;
        public List<int> triangles;
        public Rect bounds;
        public int lineCount;
        public float contentWidth;
        public float contentHeight;
        public bool truncated;

        public bool IsEmpty => vertices == null || vertices.Count == 0;
    }

    public static class MsdfTextLayout
    {
        const float ItalicSkew = 0.2126f;
        const float BoldAdvanceScale = 1.03f;

        struct Run
        {
            public MsdfGlyphMetrics glyph;
            public float advanceEm;
            public bool isSpace;
        }

        public static MsdfMeshData Build(in MsdfTextInput input)
        {
            var data = new MsdfMeshData
            {
                vertices = new List<Vector3>(128),
                uvs = new List<Vector2>(128),
                uvs1 = new List<Vector2>(128),
                colors = new List<Color>(128),
                triangles = new List<int>(384),
            };

            var font = input.font;
            if (font == null || input.fontSize <= 0f || string.IsNullOrEmpty(input.text))
                return data;

            float s = input.fontSize;
            float advScale = (input.style & MsdfFontStyle.Bold) != 0 ? BoldAdvanceScale : 1f;
            bool italic = (input.style & MsdfFontStyle.Italic) != 0;

            float contentLeft = input.paddingLeft;
            float contentRight = input.rectWidth - input.paddingRight;
            float contentTop = -input.paddingTop;
            float contentBottom = -(input.rectHeight - input.paddingBottom);
            float avail = Mathf.Max(0f, contentRight - contentLeft);

            float lineHeight = (font.metrics.lineHeight > 0f ? font.metrics.lineHeight : 1.2f) * s
                             + input.lineSpacing * s;

            var lines = BreakIntoLines(input, out float widestLine);
            data.lineCount = lines.Count;

            float totalHeight = lines.Count * lineHeight;
            if (lines.Count > 1) totalHeight += (lines.Count - 1) * input.paragraphSpacing * s;
            data.contentWidth = widestLine;
            data.contentHeight = totalHeight;

            float firstBaseline;
            switch (input.alignment)
            {
                case MsdfAlignmentOptions.TopLeft:
                case MsdfAlignmentOptions.TopCenter:
                case MsdfAlignmentOptions.TopRight:
                case MsdfAlignmentOptions.TopJustified:
                    firstBaseline = contentTop - font.metrics.ascender * s;
                    break;
                case MsdfAlignmentOptions.MiddleLeft:
                case MsdfAlignmentOptions.MiddleCenter:
                case MsdfAlignmentOptions.MiddleRight:
                case MsdfAlignmentOptions.MiddleJustified:
                    firstBaseline = (contentTop + contentBottom) * 0.5f + totalHeight * 0.5f - font.metrics.ascender * s;
                    break;
                default:
                    firstBaseline = contentBottom - font.metrics.descender * s + totalHeight - font.metrics.ascender * s;
                    break;
            }

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            bool anyGeometry = false;

            for (int li = 0; li < lines.Count; li++)
            {
                float baseline = firstBaseline - li * lineHeight - li * input.paragraphSpacing * s;
                var line = lines[li];
                float lineWidth = MeasureLine(line, s, input.characterSpacing, input.wordSpacing);

                if (input.overflow != MsdfOverflowModes.Overflow && input.rectHeight > 0f &&
                    baseline - font.metrics.descender * s < contentBottom)
                {
                    data.truncated = true;
                    if (input.overflow == MsdfOverflowModes.Truncate) break;
                }

                float startX;
                switch (input.alignment)
                {
                    case MsdfAlignmentOptions.TopCenter:
                    case MsdfAlignmentOptions.MiddleCenter:
                    case MsdfAlignmentOptions.BottomCenter:
                        startX = contentLeft + (avail - lineWidth) * 0.5f;
                        break;
                    case MsdfAlignmentOptions.TopRight:
                    case MsdfAlignmentOptions.MiddleRight:
                    case MsdfAlignmentOptions.BottomRight:
                        startX = contentRight - lineWidth;
                        break;
                    default:
                        startX = contentLeft;
                        break;
                }

                bool justified = input.alignment == MsdfAlignmentOptions.TopJustified
                              || input.alignment == MsdfAlignmentOptions.MiddleJustified
                              || input.alignment == MsdfAlignmentOptions.BottomJustified;
                int spaceCount = CountSpaces(line);
                float justifyGap = justified && li < lines.Count - 1 && spaceCount > 0 && avail > lineWidth
                    ? (avail - lineWidth) / spaceCount
                    : 0f;

                float pen = startX;
                int lineVertStart = data.vertices.Count;

                foreach (var run in line)
                {
                    float adv = run.advanceEm * s * advScale + input.characterSpacing;
                    if (run.isSpace) adv += input.wordSpacing;

                    if (!run.glyph.isWhitespace)
                    {
                        float qx = pen + run.glyph.quad.x * s;
                        float qy = baseline + run.glyph.quad.y * s;
                        float qw = run.glyph.quad.z * s;
                        float qh = run.glyph.quad.w * s;
                        if (qw > 0f && qh > 0f)
                        {
                            EmitQuad(data, qx, qy, qw, qh, run.glyph.uv, input.color, baseline, italic);
                            Expand(ref minX, ref maxX, qx, qx + qw);
                            Expand(ref minY, ref maxY, qy, qy + qh);
                            anyGeometry = true;
                        }
                    }
                    pen += adv + (run.isSpace ? justifyGap : 0f);
                }

                if (input.underline || input.strikethrough)
                {
                    float w = lineWidth;
                    EmitRule(data, startX, baseline, w, s, font, input, lineVertStart, italic,
                             ref minX, ref maxX, ref minY, ref maxY, ref anyGeometry);
                }
            }

            data.truncated = data.truncated || input.overflow == MsdfOverflowModes.Ellipsis && false;
            if (!anyGeometry) return data;

            data.bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return data;
        }

        static void Expand(ref float lo, ref float hi, float a, float b)
        {
            if (a < lo) lo = a;
            if (b > hi) hi = b;
        }

        static List<List<Run>> BreakIntoLines(in MsdfTextInput input, out float widestLine)
        {
            var result = new List<List<Run>>();
            widestLine = 0f;
            foreach (var raw in SplitHardLines(input.text))
            {
                var words = SplitWords(raw, input);
                if (words.Count == 0)
                {
                    result.Add(new List<Run>());
                    continue;
                }
                foreach (var wrapped in Wrap(words, input))
                {
                    float w = MeasureLine(wrapped, input.fontSize, input.characterSpacing, input.wordSpacing);
                    if (w > widestLine) widestLine = w;
                    result.Add(wrapped);
                }
            }
            return result;
        }

        static IEnumerable<string> SplitHardLines(string text)
        {
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    yield return StripReturn(text, start, i - start);
                    start = i + 1;
                }
            }
            yield return StripReturn(text, start, text.Length - start);
        }

        static string StripReturn(string text, int start, int length)
        {
            var chunk = text.Substring(start, length);
            if (chunk.EndsWith("\r", StringComparison.Ordinal)) chunk = chunk.Substring(0, chunk.Length - 1);
            return chunk;
        }

        static List<List<Run>> SplitWords(string line, in MsdfTextInput input)
        {
            var words = new List<List<Run>>();
            var cur = new List<Run>();
            int i = 0;
            while (i < line.Length)
            {
                int cp;
                int len;
                if (char.IsHighSurrogate(line[i]) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]))
                {
                    cp = char.ConvertToUtf32(line[i], line[i + 1]);
                    len = 2;
                }
                else
                {
                    cp = line[i];
                    len = 1;
                }
                i += len;

                bool isSpace = cp == ' ' || cp == '\t';
                cur.Add(new Run
                {
                    glyph = Resolve(cp, input),
                    advanceEm = AdvanceOf(cp, input),
                    isSpace = isSpace,
                });
                if (isSpace)
                {
                    words.Add(cur);
                    cur = new List<Run>();
                }
            }
            if (cur.Count > 0) words.Add(cur);
            return words;
        }

        static List<List<Run>> Wrap(List<List<Run>> words, in MsdfTextInput input)
        {
            var lines = new List<List<Run>>();
            if (!input.wrapEnabled || input.rectWidth <= 0f)
            {
                var all = new List<Run>();
                foreach (var w in words) all.AddRange(w);
                lines.Add(all);
                return lines;
            }

            float avail = Mathf.Max(0f, input.rectWidth - input.paddingLeft - input.paddingRight);
            var cur = new List<Run>();
            float curW = 0f;

            foreach (var word in words)
            {
                float ww = MeasureLine(word, input.fontSize, input.characterSpacing, input.wordSpacing);
                bool fits = curW + ww <= avail || cur.Count == 0;
                if (!fits)
                {
                    lines.Add(cur);
                    cur = new List<Run>();
                    curW = 0f;
                    // a leading space on a continuation line would add phantom indent
                    if (word.Count > 0 && word[0].isSpace && word.Count > 1)
                    {
                        ww -= MeasureLine(word.GetRange(0, 1), input.fontSize, input.characterSpacing, input.wordSpacing);
                        cur.AddRange(word.GetRange(1, word.Count - 1));
                        curW += ww;
                        continue;
                    }
                }
                cur.AddRange(word);
                curW += ww;
            }
            lines.Add(cur);
            return lines;
        }

        static float MeasureLine(List<Run> runs, float s, float charSpacing, float wordSpacing)
        {
            float w = 0f;
            for (int i = 0; i < runs.Count; i++)
            {
                var r = runs[i];
                w += r.advanceEm * s + charSpacing;
                if (r.isSpace) w += wordSpacing;
            }
            return w;
        }

        static int CountSpaces(List<Run> runs)
        {
            int n = 0;
            for (int i = 0; i < runs.Count; i++) if (runs[i].isSpace) n++;
            return n;
        }

        static MsdfGlyphMetrics Resolve(int codepoint, in MsdfTextInput input)
        {
            if (input.font.TryGetGlyph(codepoint, out var g)) return g;
            if (codepoint == '\t' && input.font.TryGetGlyph(' ', out var tab)) return tab;
            if (input.font.TryGetGlyph('?', out var q)) return q;
            return default;
        }

        static float AdvanceOf(int codepoint, in MsdfTextInput input)
        {
            if (input.font.TryGetGlyph(codepoint, out var g)) return g.advance;
            if (codepoint == '\t' && input.font.TryGetGlyph(' ', out var tab)) return tab.advance * 4f;
            if (input.font.TryGetGlyph('?', out var q)) return q.advance;
            return 0f;
        }

        static void EmitQuad(MsdfMeshData data, float x, float y, float w, float h, Vector4 uv,
                             Color color, float baseline, bool italic)
        {
            int v = data.vertices.Count;
            float u0 = uv.x, v0 = uv.y, u1 = uv.x + uv.z, v1 = uv.y + uv.w;

            // italic shears proportionally to height above the baseline
            float skew = italic ? ItalicSkew : 0f;
            float k0 = (y - baseline) * skew;
            float k1 = (y + h - baseline) * skew;

            data.vertices.Add(new Vector3(x + k0, y, 0f));
            data.vertices.Add(new Vector3(x + w + k0, y, 0f));
            data.vertices.Add(new Vector3(x + w + k1, y + h, 0f));
            data.vertices.Add(new Vector3(x + k1, y + h, 0f));

            data.uvs.Add(new Vector2(u0, v0));
            data.uvs.Add(new Vector2(u1, v0));
            data.uvs.Add(new Vector2(u1, v1));
            data.uvs.Add(new Vector2(u0, v1));
            for (int i = 0; i < 4; i++) data.uvs1.Add(Vector2.zero);

            for (int i = 0; i < 4; i++) data.colors.Add(color);

            data.triangles.Add(v); data.triangles.Add(v + 1); data.triangles.Add(v + 2);
            data.triangles.Add(v); data.triangles.Add(v + 2); data.triangles.Add(v + 3);
        }

        static void EmitRule(MsdfMeshData data, float x, float baseline, float width, float s,
                             MsdfFontAsset font, in MsdfTextInput input, int lineVertStart, bool italic,
                             ref float minX, ref float maxX, ref float minY, ref float maxY, ref bool any)
        {
            if (width <= 0f) return;
            float thickness = Mathf.Max(0.02f, font.metrics.underlineThickness) * s;
            if (thickness <= 0f) thickness = 0.05f * s;

            if (input.underline)
            {
                float y = baseline + font.metrics.underlinePosition * s - thickness * 0.5f;
                EmitSolidQuad(data, x, y, width, thickness, input.color, baseline, italic);
                Expand(ref minX, ref maxX, x, x + width);
                Expand(ref minY, ref maxY, y, y + thickness);
                any = true;
            }
            if (input.strikethrough)
            {
                float mid = baseline + font.metrics.ascender * s * 0.32f;
                float y = mid - thickness * 0.5f;
                EmitSolidQuad(data, x, y, width, thickness, input.color, baseline, italic);
                Expand(ref minX, ref maxX, x, x + width);
                Expand(ref minY, ref maxY, y, y + thickness);
                any = true;
            }
        }

        static void EmitSolidQuad(MsdfMeshData data, float x, float y, float w, float h, Color color,
                                  float baseline, bool italic)
        {
            int v = data.vertices.Count;
            float skew = italic ? ItalicSkew : 0f;
            float k0 = (y - baseline) * skew;
            float k1 = (y + h - baseline) * skew;
            data.vertices.Add(new Vector3(x + k0, y, 0f));
            data.vertices.Add(new Vector3(x + w + k0, y, 0f));
            data.vertices.Add(new Vector3(x + w + k1, y + h, 0f));
            data.vertices.Add(new Vector3(x + k1, y + h, 0f));
            // Decoration quads carry no atlas data: sampling the field at (0,0) reads empty
            // background (sd = -0.5) and the shader would discard them entirely. UV1.x flags them
            // as flat-coloured geometry so the shader bypasses the distance lookup.
            var one = new Vector2(1f, 0f);
            for (int i = 0; i < 4; i++) data.uvs.Add(Vector2.zero);
            for (int i = 0; i < 4; i++) data.uvs1.Add(one);
            for (int i = 0; i < 4; i++) data.colors.Add(color);
            data.triangles.Add(v); data.triangles.Add(v + 1); data.triangles.Add(v + 2);
            data.triangles.Add(v); data.triangles.Add(v + 2); data.triangles.Add(v + 3);
        }
    }
}
