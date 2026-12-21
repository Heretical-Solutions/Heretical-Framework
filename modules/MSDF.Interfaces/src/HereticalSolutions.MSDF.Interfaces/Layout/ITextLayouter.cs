namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Lays out a flat string into positioned glyph quads. Single measurement walk:
	/// the wrap pass and the emission pass consume the same measured run, so line
	/// widths always match emitted geometry (unlike the legacy two-pass approach).
	/// </summary>
	public interface ITextLayouter
	{
		/// <summary>
		/// Raised once per source codepoint that the font does not contain,
		/// regardless of the configured <see cref="MissingGlyphPolicy"/>.
		/// </summary>
		event System.Action<int> OnMissingGlyph;

		TextLayoutResult Layout(
			string text,
			IReadOnlyMSDFFont font,
			float fontSize,
			in TextLayoutSettings settings,
			ITextGlyphSink output);

		/// <summary>
		/// Span-based layout (rich text / inline sprites). A flat string is sugar over a
		/// single span; this is the full contract.
		/// </summary>
		TextLayoutResult Layout(
			System.Collections.Generic.IReadOnlyList<TextSpan> spans,
			IReadOnlyMSDFFont baseFont,
			float fontSize,
			in TextLayoutSettings settings,
			ITextGlyphSink output);
	}
}
