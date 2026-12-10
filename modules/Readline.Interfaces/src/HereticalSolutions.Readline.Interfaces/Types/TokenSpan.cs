namespace HereticalSolutions.Readline
{
	/// <summary>
	/// A single token produced by the command tokenizer, carrying its exact source span
	/// so consumers never need to re-search the raw string.
	/// </summary>
	public struct TokenSpan
	{
		/// <summary>
		/// The token text (unquoted, escape sequences resolved).
		/// </summary>
		public string Text;

		/// <summary>
		/// Start index in the source command line (inclusive). For quoted tokens this is
		/// the opening quote character.
		/// </summary>
		public int Start;

		/// <summary>
		/// End index in the source command line (exclusive). For quoted tokens this is one
		/// past the closing quote (or end of line for an unterminated quote).
		/// </summary>
		public int End;

		/// <summary>
		/// True if the token was wrapped in double quotes in the source.
		/// </summary>
		public bool WasQuoted;

		public override string ToString()
		{
			return WasQuoted
				? $"\"{Text}\" [{Start}..{End}]"
				: $"{Text} [{Start}..{End}]";
		}
	}
}
