namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Result of an autocomplete operation.
	/// </summary>
	public struct AutoCompleteResult
	{
		/// <summary>
		/// Array of suggestions.
		/// </summary>
		public string[] Suggestions;

		/// <summary>
		/// The partial text being completed.
		/// </summary>
		public string PartialText;

		/// <summary>
		/// Start position of the text being completed.
		/// </summary>
		public int StartPosition;

		/// <summary>
		/// End position of the text being completed.
		/// </summary>
		public int EndPosition;

		/// <summary>
		/// Common prefix of all suggestions (for Tab completion).
		/// </summary>
		public string CommonPrefix;

		public static AutoCompleteResult Empty => new AutoCompleteResult
		{
			Suggestions = new string[0],
			PartialText = string.Empty,
			StartPosition = 0,
			EndPosition = 0,
			CommonPrefix = string.Empty,
		};
	}
}
