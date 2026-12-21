namespace HereticalSolutions.MSDF
{
	/// <summary>A glyph placed by the layouter, before mesh emission.</summary>
	public readonly struct PositionedGlyph
	{
		/// <summary>Index of the first UTF-16 code unit in the input string.</summary>
		public readonly int SourceIndex;

		/// <summary>The codepoint actually rendered (after replacement fallback).</summary>
		public readonly int Codepoint;

		public readonly GlyphQuad Quad;

		public readonly int LineIndex;

		/// <summary>Font that supplied this glyph (null for sprites).</summary>
		public readonly IReadOnlyMSDFFont Font;

		/// <summary>Per-span tint (white = inherit component color).</summary>
		public readonly GlyphColor Color;

		public readonly EFontStyle Styles;

		/// <summary>Inline sprite identifier when this quad is a sprite (null otherwise).</summary>
		public readonly string SpriteName;

		public PositionedGlyph(
			int sourceIndex,
			int codepoint,
			GlyphQuad quad,
			int lineIndex,
			IReadOnlyMSDFFont font = null,
			GlyphColor color = default,
			EFontStyle styles = EFontStyle.None,
			string spriteName = null)
		{
			SourceIndex = sourceIndex;
			Codepoint = codepoint;
			Quad = quad;
			LineIndex = lineIndex;
			Font = font;
			Color = color.Equals(default(GlyphColor)) ? GlyphColor.White : color;
			Styles = styles;
			SpriteName = spriteName;
		}

		public bool IsSprite => SpriteName != null;
	}
}
