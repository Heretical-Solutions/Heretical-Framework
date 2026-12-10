using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Registry for managing console commands.
	/// Lookup is case-insensitive (ordinal); canonical casing is preserved.
	/// </summary>
	public interface ICommandRegistry
	{
		/// <summary>
		/// Registers a command (overwrites any existing command with the same name).
		/// </summary>
		void RegisterCommand(IConsoleCommand command);

		/// <summary>
		/// Unregisters a command by name or alias (removes its aliases too).
		/// </summary>
		bool UnregisterCommand(string commandName);

		/// <summary>
		/// Gets a command by name or alias.
		/// </summary>
		bool TryGetCommand(
			string commandName,
			out IConsoleCommand command);

		/// <summary>
		/// Gets all registered commands (by primary name, not aliases).
		/// </summary>
		IEnumerable<IConsoleCommand> GetAllCommands();

		/// <summary>
		/// Gets command name/alias suggestions based on partial input, sorted and deduplicated.
		/// </summary>
		string[] GetCommandSuggestions(string partialCommandName);
	}
}
