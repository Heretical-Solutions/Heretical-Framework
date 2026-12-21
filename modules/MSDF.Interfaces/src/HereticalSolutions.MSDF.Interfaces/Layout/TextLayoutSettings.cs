namespace HereticalSolutions.MSDF
{
	/// <summary>Layout configuration for one text block.</summary>
	public struct TextLayoutSettings
	{
		/// <summary>Maximum line width in local units; <c>float.MaxValue</c> = no wrap.</summary>
		public float MaxLineWidth;

		/// <summary>Maximum line count; 0 = unlimited.</summary>
		public int MaxLines;

		/// <summary>Multiplier over the font's line height.</summary>
		public float LineSpacing;

		public HorizontalAlign Horizontal;

		public VerticalAnchor Vertical;

		public OverflowMode Overflow;

		public MissingGlyphPolicy MissingPolicy;

		/// <summary>First-choice replacement for missing glyphs (default '?').</summary>
		public int ReplacementCodepoint;

		/// <summary>Word wrap at break chars when true; always break anywhere when false.</summary>
		public bool WordWrap;

		/// <summary>Characters a line may break after. Default " \t".</summary>
		public string BreakCharacters;

		/// <summary>Tab stop width in space advances. Default 4.</summary>
		public int TabWidth;

		/// <summary>Sprite atlas for inline sprites (<c>&lt;sprite name=...&gt;</c>); null disables.</summary>
		public ISpriteAtlas SpriteAtlas;

		public static TextLayoutSettings Default => new TextLayoutSettings
		{
			MaxLineWidth = float.MaxValue,
			MaxLines = 0,
			LineSpacing = 1f,
			Horizontal = HorizontalAlign.Left,
			Vertical = VerticalAnchor.Baseline,
			Overflow = OverflowMode.Overflow,
			MissingPolicy = MissingGlyphPolicy.ReplacementChar,
			ReplacementCodepoint = '?',
			WordWrap = true,
			BreakCharacters = " \t",
			TabWidth = 4
		};
	}
}
