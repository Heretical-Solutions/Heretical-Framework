namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Manages command history (like bash history).
	/// </summary>
	public interface ICommandHistory
	{
		/// <summary>
		/// Gets the number of entries currently stored.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Adds a command to history. Skips empty entries and consecutive duplicates.
		/// </summary>
		void Add(string command);

		/// <summary>
		/// Gets the previous command in history (up arrow).
		/// </summary>
		bool TryGetPrevious(out string command);

		/// <summary>
		/// Gets the next command in history (down arrow). Past the end, returns false
		/// and resets the cursor (the UI clears the input).
		/// </summary>
		bool TryGetNext(out string command);

		/// <summary>
		/// Resets the history cursor to the end.
		/// </summary>
		void ResetCursor();

		/// <summary>
		/// Clears all history.
		/// </summary>
		void Clear();

		/// <summary>
		/// Gets all history entries, oldest to newest.
		/// </summary>
		string[] GetAll();

		/// <summary>
		/// Searches history for commands containing the search term (ordinal, case-sensitive).
		/// </summary>
		string[] Search(string searchTerm);
	}
}
