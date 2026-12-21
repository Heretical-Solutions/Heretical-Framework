namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Parses markup into styled spans. Implementations must never throw on malformed
	/// input — malformed tags are emitted as literal text.
	/// </summary>
	public interface IRichTextParser
	{
		bool TryParse(
			string text,
			IFontResolver fontResolver,
			out System.Collections.Generic.List<TextSpan> spans,
			out string error);
	}
}
