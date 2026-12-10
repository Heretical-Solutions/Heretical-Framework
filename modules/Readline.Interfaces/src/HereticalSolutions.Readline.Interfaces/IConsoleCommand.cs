namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Represents a console command that can be executed.
	/// </summary>
	public interface IConsoleCommand
	{
		/// <summary>
		/// Gets the command name (e.g., "help", "echo", "clear").
		/// </summary>
		string Name { get; }

		/// <summary>
		/// Gets a short description of what the command does.
		/// </summary>
		string Description { get; }

		/// <summary>
		/// Gets detailed usage information with argument descriptions.
		/// </summary>
		string Usage { get; }

		/// <summary>
		/// Gets command aliases (alternative names).
		/// </summary>
		string[] Aliases { get; }

		/// <summary>
		/// Executes the command with the provided arguments.
		/// </summary>
		/// <param name="args">Command arguments (excluding command name).</param>
		/// <param name="context">Execution context.</param>
		/// <returns>Execution result.</returns>
		ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context);

		/// <summary>
		/// Gets autocomplete suggestions for the given argument index and partial input.
		/// </summary>
		/// <param name="argIndex">Zero-based argument index.</param>
		/// <param name="partialArg">Partial argument text.</param>
		/// <param name="previousArgs">Previously entered arguments.</param>
		/// <returns>Array of suggestions.</returns>
		string[] GetAutocompleteSuggestions(
			int argIndex,
			string partialArg,
			string[] previousArgs);
	}
}
