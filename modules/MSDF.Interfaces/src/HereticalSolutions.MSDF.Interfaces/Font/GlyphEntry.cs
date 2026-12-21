namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Immutable glyph entry: full Unicode scalar value, em-space advance and quad,
	/// normalized atlas UVs. All positions are in em-space at the font's design size;
	/// scale once at layout time (<c>fontSize / DesignSize</c>).
	/// </summary>
	public readonly struct GlyphEntry
	{
		/// <summary>Full Unicode scalar value (supports astral plane, &gt; U+FFFF).</summary>
		public readonly int Codepoint;

		/// <summary>Horizontal advance in em-space at design size.</summary>
		public readonly float Advance;

		/// <summary>Em-space quad relative to the pen position (origin at baseline).</summary>
		public readonly GlyphRect PlaneBounds;

		/// <summary>Normalized (0..1) atlas UV rect.</summary>
		public readonly GlyphRect AtlasUV;

		/// <summary>False for space/control glyphs that have advance but no visible quad.</summary>
		public readonly bool HasVisuals;

		public GlyphEntry(
			int codepoint,
			float advance,
			GlyphRect planeBounds,
			GlyphRect atlasUV,
			bool hasVisuals)
		{
			Codepoint = codepoint;
			Advance = advance;
			PlaneBounds = planeBounds;
			AtlasUV = atlasUV;
			HasVisuals = hasVisuals;
		}
	}
}
