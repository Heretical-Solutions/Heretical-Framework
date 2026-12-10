namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Provides context and utilities for command execution.
	/// Commands receive everything they need through this interface;
	/// no static singletons or reflection are required.
	/// </summary>
	public interface IConsoleContext
	{
		/// <summary>
		/// Writes a line of output to the console.
		/// </summary>
		void WriteLine(string message);

		/// <summary>
		/// Writes a line of output with the specified color.
		/// </summary>
		void WriteLine(
			string message,
			ConsoleColor color);

		/// <summary>
		/// Writes an error message to the console.
		/// </summary>
		void WriteError(string message);

		/// <summary>
		/// Writes a warning message to the console.
		/// </summary>
		void WriteWarning(string message);

		/// <summary>
		/// Writes a success message to the console.
		/// </summary>
		void WriteSuccess(string message);

		/// <summary>
		/// Clears the console output.
		/// </summary>
		void Clear();

		/// <summary>
		/// Gets a variable value from the console environment.
		/// </summary>
		bool TryGetVariable(
			string name,
			out string value);

		/// <summary>
		/// Sets a variable value in the console environment.
		/// </summary>
		void SetVariable(
			string name,
			string value);

		/// <summary>
		/// Gets the console this context belongs to.
		/// </summary>
		IDevConsole Console { get; }

		/// <summary>
		/// Gets the console settings.
		/// </summary>
		IConsoleSettings Settings { get; }

		/// <summary>
		/// Gets the console output buffer.
		/// </summary>
		IConsoleOutput Output { get; }
	}
}
