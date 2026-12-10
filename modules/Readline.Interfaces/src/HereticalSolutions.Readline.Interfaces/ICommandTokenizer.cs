namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Splits a command line into tokens with exact source spans. Quote-aware.
	/// This is the single tokenizer used by both execution and autocomplete,
	/// guaranteeing they never disagree about how a line is parsed.
	/// </summary>
	public interface ICommandTokenizer
	{
		/// <summary>
		/// Tokenizes a command line.
		/// Rules: whitespace-delimited outside quotes; double quotes group text (and may be
		/// escaped as \"); an unterminated quote is treated as closed at end of line.
		/// </summary>
		/// <param name="commandLine">The raw command line.</param>
		/// <returns>Tokens in order, each with its exact source span.</returns>
		TokenSpan[] Tokenize(string commandLine);
	}
}
