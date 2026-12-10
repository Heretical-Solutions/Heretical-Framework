using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Shows available commands and their descriptions.
	/// Uses the console via the execution context (no statics or reflection), and the
	/// registry via constructor injection for argument autocomplete.
	/// </summary>
	public class HelpCommand
		: BaseConsoleCommand
	{
		private readonly ICommandRegistry commandRegistry;

		public HelpCommand(ICommandRegistry commandRegistry)
		{
			this.commandRegistry =
				commandRegistry
				?? throw new ArgumentNullException(nameof(commandRegistry));
		}

		/// <inheritdoc/>
		public override string Name => "help";

		/// <inheritdoc/>
		public override string Description => "Shows available commands or detailed help for a specific command";

		/// <inheritdoc/>
		public override string Usage => "help [command]";

		/// <inheritdoc/>
		public override string[] Aliases => new[] { "?", "man" };

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			var registry = context.Console.CommandRegistry;

			// No arguments: list all commands.
			if (args.Length == 0)
			{
				var commands = new List<IConsoleCommand>(registry.GetAllCommands());

				commands.Sort(
					(a, b) => string.CompareOrdinal(
						a.Name,
						b.Name));

				var sb = new StringBuilder();

				sb.AppendLine("Available commands:");
				sb.AppendLine();

				foreach (var command in commands)
				{
					sb.AppendLine($"  {command.Name,-20} {command.Description}");

					if (command.Aliases != null
						&& command.Aliases.Length > 0)
					{
						sb.AppendLine($"  {"",-20} (aliases: {string.Join(", ", command.Aliases)})");
					}
				}

				sb.AppendLine();
				sb.AppendLine("Type 'help <command>' for detailed information about a specific command.");

				context.WriteLine(sb.ToString());

				return ConsoleCommandResult.Ok();
			}

			// Detailed help for a specific command.
			var commandName = args[0];

			if (!registry.TryGetCommand(commandName, out var cmd))
			{
				return ConsoleCommandResult.Error($"Unknown command: {commandName}");
			}

			var detail = new StringBuilder();

			detail.AppendLine($"Command: {cmd.Name}");
			detail.AppendLine($"Description: {cmd.Description}");
			detail.AppendLine($"Usage: {cmd.Usage}");

			if (cmd.Aliases != null
				&& cmd.Aliases.Length > 0)
			{
				detail.AppendLine($"Aliases: {string.Join(", ", cmd.Aliases)}");
			}

			context.WriteLine(detail.ToString());

			return ConsoleCommandResult.Ok();
		}

		/// <inheritdoc/>
		public override string[] GetAutocompleteSuggestions(
			int argIndex,
			string partialArg,
			string[] previousArgs)
		{
			// Complete command names for the first argument.
			if (argIndex == 0)
			{
				return commandRegistry.GetCommandSuggestions(partialArg);
			}

			return base.GetAutocompleteSuggestions(argIndex, partialArg, previousArgs);
		}
	}
}
