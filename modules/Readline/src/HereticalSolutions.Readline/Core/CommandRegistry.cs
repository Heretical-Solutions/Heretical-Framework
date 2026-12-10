using System;
using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Command registry. Case-insensitive (ordinal) lookup for names and aliases;
	/// canonical casing is preserved for display and application.
	/// </summary>
	public class CommandRegistry
		: ICommandRegistry
	{
		private readonly Dictionary<string, IConsoleCommand> commands =
			new Dictionary<string, IConsoleCommand>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, IConsoleCommand> aliases =
			new Dictionary<string, IConsoleCommand>(StringComparer.OrdinalIgnoreCase);

		/// <inheritdoc/>
		public void RegisterCommand(IConsoleCommand command)
		{
			if (command == null
				|| string.IsNullOrWhiteSpace(command.Name))
			{
				return;
			}

			commands[command.Name] = command;

			if (command.Aliases != null)
			{
				foreach (var alias in command.Aliases)
				{
					if (!string.IsNullOrWhiteSpace(alias))
					{
						aliases[alias] = command;
					}
				}
			}
		}

		/// <inheritdoc/>
		public bool UnregisterCommand(string commandName)
		{
			if (string.IsNullOrWhiteSpace(commandName))
			{
				return false;
			}

			// By primary name.
			if (commands.TryGetValue(commandName, out var command))
			{
				commands.Remove(commandName);

				if (command.Aliases != null)
				{
					foreach (var alias in command.Aliases)
					{
						if (!string.IsNullOrWhiteSpace(alias))
						{
							aliases.Remove(alias);
						}
					}
				}

				return true;
			}

			// By alias: resolve to the owning command and unregister by primary name.
			if (aliases.TryGetValue(commandName, out command))
			{
				return UnregisterCommand(command.Name);
			}

			return false;
		}

		/// <inheritdoc/>
		public bool TryGetCommand(
			string commandName,
			out IConsoleCommand command)
		{
			if (string.IsNullOrWhiteSpace(commandName))
			{
				command = null;

				return false;
			}

			if (commands.TryGetValue(commandName, out command))
			{
				return true;
			}

			if (aliases.TryGetValue(commandName, out command))
			{
				return true;
			}

			command = null;

			return false;
		}

		/// <inheritdoc/>
		public IEnumerable<IConsoleCommand> GetAllCommands()
		{
			return commands.Values;
		}

		/// <inheritdoc/>
		public string[] GetCommandSuggestions(string partialCommandName)
		{
			var matches = new List<string>();

			var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			if (string.IsNullOrWhiteSpace(partialCommandName))
			{
				foreach (var name in commands.Keys)
				{
					if (seen.Add(name))
					{
						matches.Add(name);
					}
				}
			}
			else
			{
				foreach (var name in commands.Keys)
				{
					if (name.StartsWith(partialCommandName, StringComparison.OrdinalIgnoreCase)
						&& seen.Add(name))
					{
						matches.Add(name);
					}
				}

				foreach (var alias in aliases.Keys)
				{
					if (alias.StartsWith(partialCommandName, StringComparison.OrdinalIgnoreCase)
						&& seen.Add(alias))
					{
						matches.Add(alias);
					}
				}
			}

			matches.Sort(StringComparer.OrdinalIgnoreCase);

			return matches.ToArray();
		}
	}
}
