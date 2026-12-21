namespace HereticalSolutions.MSDF
{
	/// <summary>Summary of a layout pass.</summary>
	public struct TextLayoutResult
	{
		/// <summary>Number of glyphs written to the output sink.</summary>
		public int GlyphCount;

		/// <summary>Number of lines (including empty lines from trailing newlines).</summary>
		public int LineCount;

		/// <summary>Width of the widest line in local units.</summary>
		public float TotalWidth;

		/// <summary>
		/// Block height in local units: ascender-to-descender of one line plus
		/// (LineCount − 1) × scaled line height.
		/// </summary>
		public float TotalHeight;

		/// <summary>True when MaxLines enforcement dropped content.</summary>
		public bool Truncated;
	}
}
