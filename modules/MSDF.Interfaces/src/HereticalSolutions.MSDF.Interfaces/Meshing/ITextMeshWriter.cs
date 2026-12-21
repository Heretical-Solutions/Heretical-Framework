namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Sink for mesh data produced by <see cref="ITextMeshBuilder"/>.
	/// Implementations own their buffer/allocation strategy; the builder only writes.
	/// Indices are <c>int</c> end to end — the legacy module's <c>ushort</c> ceiling
	/// (silent corruption past 65535 vertices) is designed out. A writer may choose a
	/// 16-bit index format downstream when the final vertex count allows it.
	/// </summary>
	public interface ITextMeshWriter
	{
		/// <summary>Called before emission with the expected glyph count.</summary>
		void Begin(int glyphCapacityHint);

		/// <summary>
		/// Writes one glyph quad in a submesh bucket. Quads sharing a
		/// <paramref name="submeshKey"/> (font for text, sprite-atlas key for sprites)
		/// are grouped into one submesh; the writer maps keys to submesh indices in
		/// first-seen order.
		/// </summary>
		void WriteGlyph(
			in GlyphQuad quad,
			in GlyphColor color,
			EFontStyle styles,
			object submeshKey);

		/// <summary>Called after the last quad. Writers may commit/apply here.</summary>
		void End();
	}

	/// <summary>Compatibility adapter: legacy quad-only writes into one submesh.</summary>
	public static class TextMeshWriterExtensions
	{
		public static void WriteQuad(this ITextMeshWriter writer, in GlyphQuad quad, in GlyphColor color)
		{
			writer.WriteGlyph(in quad, in color, EFontStyle.None, null);
		}
	}
}
