namespace HereticalSolutions.MSDF
{
	/// <summary>What to do with a codepoint the font does not contain.</summary>
	public enum MissingGlyphPolicy
	{
		/// <summary>Emit nothing (zero advance).</summary>
		Skip,

		/// <summary>
		/// Substitute <see cref="TextLayoutSettings.ReplacementCodepoint"/>, falling back
		/// through U+FFFD, then space advance, then skip.
		/// </summary>
		ReplacementChar
	}
}
