namespace HereticalSolutions.DiligentScript.Lang
{
	/// <summary>
	/// One compile diagnostic with source span and optional suggestion.
	/// </summary>
	public readonly struct DiligentCompileError
	{
		public DiligentCompileError(
			string message,
			int line,
			int column,
			string suggestion = null)
		{
			Message = message;

			Line = line;

			Column = column;

			Suggestion = suggestion;
		}

		public readonly string Message;

		public readonly int Line;

		public readonly int Column;

		public readonly string Suggestion;

		public override string ToString()
		{
			string location = $"{Line}:{Column}";

			return Suggestion != null
				? $"{location}: error: {Message} — did you mean '{Suggestion}'?"
				: $"{location}: error: {Message}";
		}
	}
}
