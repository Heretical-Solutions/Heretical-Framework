using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Base class for console commands with default implementations.
	/// </summary>
	public abstract class BaseConsoleCommand
		: IConsoleCommand
	{
		/// <inheritdoc/>
		public abstract string Name { get; }

		/// <inheritdoc/>
		public abstract string Description { get; }

		/// <inheritdoc/>
		public virtual string Usage => Name;

		/// <inheritdoc/>
		public virtual string[] Aliases => Array.Empty<string>();

		/// <inheritdoc/>
		public abstract ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context);

		/// <inheritdoc/>
		public virtual string[] GetAutocompleteSuggestions(
			int argIndex,
			string partialArg,
			string[] previousArgs)
		{
			// Default: no autocomplete suggestions.
			return Array.Empty<string>();
		}
	}
}
