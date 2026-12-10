using System;

namespace HereticalSolutions.Readline.Tests
{
	/// <summary>
	/// A configurable fake command for testing the registry and console.
	/// </summary>
	public class FakeConsoleCommand
		: IConsoleCommand
	{
		private readonly Func<string[], IConsoleContext, ConsoleCommandResult> execute;

		private readonly Func<int, string, string[], string[]> suggest;

		public FakeConsoleCommand(
			string name,
			string[] aliases = null,
			Func<string[], IConsoleContext, ConsoleCommandResult> execute = null,
			Func<int, string, string[], string[]> suggest = null)
		{
			Name = name;

			Aliases = aliases ?? Array.Empty<string>();

			this.execute = execute ?? ((args, ctx) => ConsoleCommandResult.Ok());

			this.suggest = suggest ?? ((i, p, prev) => Array.Empty<string>());
		}

		public string Name { get; }

		public string Description => "fake";

		public string Usage => Name;

		public string[] Aliases { get; }

		public ConsoleCommandResult Execute(string[] args, IConsoleContext context)
		{
			return execute(args, context);
		}

		public string[] GetAutocompleteSuggestions(
			int argIndex,
			string partialArg,
			string[] previousArgs)
		{
			return suggest(argIndex, partialArg, previousArgs);
		}
	}
}
