namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Provides autocomplete functionality for commands and arguments.
	/// A pure function: input + cursor -> suggestions. No UI/cycling state is held here.
	/// </summary>
	public interface IAutoCompleteEngine
	{
		/// <summary>
		/// Gets autocomplete suggestions for the current input.
		/// </summary>
		AutoCompleteResult GetSuggestions(
			string currentInput,
			int cursorPosition);

		/// <summary>
		/// Applies a suggestion to the input as a full completion
		/// (appends a trailing space after the completed token).
		/// </summary>
		bool ApplySuggestion(
			string currentInput,
			int cursorPosition,
			string suggestion,
			out string newInput,
			out int newCursorPosition);

		/// <summary>
		/// Applies a suggestion to the input.
		/// </summary>
		/// <param name="currentInput">The current input text.</param>
		/// <param name="cursorPosition">The cursor position in <paramref name="currentInput"/>.</param>
		/// <param name="suggestion">The suggestion to apply.</param>
		/// <param name="addTrailingSpace">
		/// True to append a space after the completed token (full completion);
		/// false to leave the text as-is (common-prefix expansion).
		/// </param>
		/// <param name="newInput">The resulting input text.</param>
		/// <param name="newCursorPosition">The resulting cursor position.</param>
		bool ApplySuggestion(
			string currentInput,
			int cursorPosition,
			string suggestion,
			bool addTrailingSpace,
			out string newInput,
			out int newCursorPosition);
	}
}
