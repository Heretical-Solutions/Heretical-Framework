using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Main developer console interface.
	/// </summary>
	public interface IDevConsole
	{
		/// <summary>
		/// Gets whether the console is currently visible.
		/// </summary>
		bool IsVisible { get; }

		/// <summary>
		/// Shows the console.
		/// </summary>
		void Show();

		/// <summary>
		/// Hides the console.
		/// </summary>
		void Hide();

		/// <summary>
		/// Toggles console visibility.
		/// </summary>
		void Toggle();

		/// <summary>
		/// Executes a command line (tokenizes, resolves, runs).
		/// Never throws for user-input problems; failures surface as
		/// <see cref="ConsoleCommandResult.Error"/>.
		/// </summary>
		ConsoleCommandResult ExecuteCommand(string commandLine);

		/// <summary>
		/// Gets the command registry.
		/// </summary>
		ICommandRegistry CommandRegistry { get; }

		/// <summary>
		/// Gets the command history.
		/// </summary>
		ICommandHistory History { get; }

		/// <summary>
		/// Gets the autocomplete engine.
		/// </summary>
		IAutoCompleteEngine AutoComplete { get; }

		/// <summary>
		/// Gets the console output buffer.
		/// </summary>
		IConsoleOutput Output { get; }

		/// <summary>
		/// Gets the console settings.
		/// </summary>
		IConsoleSettings Settings { get; }

		/// <summary>
		/// Event raised when a command is executed.
		/// </summary>
		event Action<string> OnCommandExecuted;

		/// <summary>
		/// Event raised when console visibility changes.
		/// </summary>
		event Action<bool> OnVisibilityChanged;
	}
}
