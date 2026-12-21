using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Emits laid-out glyphs as mesh quads through an <see cref="ITextMeshWriter"/>.
	/// </summary>
	public interface ITextMeshBuilder
	{
		/// <summary>Vertex count of the last build (4 per glyph).</summary>
		int LastVertexCount { get; }

		/// <summary>Index count of the last build (6 per glyph).</summary>
		int LastIndexCount { get; }

		/// <summary>
		/// Builds mesh data from positioned glyphs. Per-glyph color/styles are applied;
		/// <paramref name="color"/> is the base tint multiplied channel-wise with each
		/// glyph's span color.
		/// </summary>
		int Build(
			IReadOnlyList<PositionedGlyph> glyphs,
			in GlyphColor color,
			ITextMeshWriter writer);
	}
}
