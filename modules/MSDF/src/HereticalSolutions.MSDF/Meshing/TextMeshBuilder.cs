using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Default <see cref="ITextMeshBuilder"/>: 4 vertices + 6 indices per glyph.
	/// Vertex order BL, BR, TR, TL; triangles 0-2-1, 0-3-2 (clockwise front faces —
	/// the winding proven by the legacy module's shader and scene).
	/// Per-glyph styles/colors are multiplied into the base color; the writer applies
	/// style geometry (italic shear, bold vertex channel) and submesh bucketing.
	/// </summary>
	public sealed class TextMeshBuilder : ITextMeshBuilder
	{
		public int LastVertexCount { get; private set; }

		public int LastIndexCount { get; private set; }

		public int Build(
			IReadOnlyList<PositionedGlyph> glyphs,
			in GlyphColor color,
			ITextMeshWriter writer)
		{
			if (writer == null)
				throw new System.ArgumentNullException(nameof(writer));

			int count = glyphs?.Count ?? 0;

			writer.Begin(count);

			for (int i = 0; i < count; i++)
			{
				var glyph = glyphs[i];

				// Base color × per-span color (channel-wise).
				var c = glyph.Color;
				var effective = new GlyphColor(
					color.R * c.R, color.G * c.G, color.B * c.B, color.A * c.A);

				object key = glyph.IsSprite
					? MeshBucketKeys.SpriteAtlas
					: (object)glyph.Font ?? MeshBucketKeys.BaseFont;

				writer.WriteGlyph(in glyph.Quad, in effective, glyph.Styles, key);
			}

			writer.End();

			LastVertexCount = count * 4;
			LastIndexCount = count * 6;
			return LastVertexCount;
		}
	}
}
