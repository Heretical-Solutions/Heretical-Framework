namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// One styled run of text. A flat string is a single span with no overrides.
	/// <see cref="FontOverride"/> null → the base font. <see cref="SpriteName"/> non-null →
	/// the span is a single inline sprite (Text is ignored).
	/// </summary>
	public readonly struct TextSpan
	{
		public readonly string Text;

		public readonly IReadOnlyMSDFFont FontOverride;

		/// <summary>Size multiplier relative to the layout's base font size.</summary>
		public readonly float SizeScale;

		/// <summary>Per-span tint; white = inherit the component color.</summary>
		public readonly GlyphColor Color;

		public readonly EFontStyle Styles;

		/// <summary>Vertical offset, as a fraction of the base font size.</summary>
		public readonly float VerticalOffset;

		/// <summary>Inline sprite identifier (resolved through <see cref="ISpriteAtlas"/>).</summary>
		public readonly string SpriteName;

		public TextSpan(
			string text,
			IReadOnlyMSDFFont fontOverride = null,
			float sizeScale = 1f,
			GlyphColor color = default,
			EFontStyle styles = EFontStyle.None,
			float verticalOffset = 0f,
			string spriteName = null)
		{
			Text = text ?? "";
			FontOverride = fontOverride;
			SizeScale = sizeScale <= 0f ? 1f : sizeScale;
			Color = color.Equals(default(GlyphColor)) ? GlyphColor.White : color;
			Styles = styles;
			VerticalOffset = verticalOffset;
			SpriteName = spriteName;
		}

		public bool IsSprite => SpriteName != null;
	}
}
