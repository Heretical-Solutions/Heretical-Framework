using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Main developer console implementation. Orchestrates execution and owns the
	/// registry, history, autocomplete, output buffer, and settings.
	/// Dependencies are injected via the constructor; there is no static singleton.
	/// </summary>
	public class DevConsole
		: IDevConsole
	{
		private readonly IConsoleContext context;

		private readonly ICommandTokenizer tokenizer;

		private bool isVisible;

		/// <summary>
		/// Creates a console with in-memory settings of the given capacities.
		/// </summary>
		public DevConsole(
			int maxMessages = 1000,
			int maxHistorySize = 1000)
			: this(new ConsoleSettings(maxMessages, maxHistorySize))
		{
		}

		/// <summary>
		/// Creates a console with the provided settings.
		/// </summary>
		public DevConsole(IConsoleSettings settings)
			: this(
				settings,
				new CommandTokenizer(),
				new CommandRegistry())
		{
		}

		/// <summary>
		/// Creates a console with fully injected dependencies.
		/// </summary>
		public DevConsole(
			IConsoleSettings settings,
			ICommandTokenizer tokenizer,
			ICommandRegistry commandRegistry)
		{
			Settings =
				settings
				?? throw new ArgumentNullException(nameof(settings));

			this.tokenizer =
				tokenizer
				?? throw new ArgumentNullException(nameof(tokenizer));

			CommandRegistry =
				commandRegistry
				?? throw new ArgumentNullException(nameof(commandRegistry));

			Output = new ConsoleOutputBuffer(Settings.MaxMessages);

			History = new CommandHistory(Settings.MaxHistory);

			AutoComplete = new AutoCompleteEngine(
				CommandRegistry,
				this.tokenizer);

			context = new ConsoleContext(this);

			RegisterBuiltInCommands();
		}

		/// <inheritdoc/>
		public bool IsVisible => isVisible;

		/// <inheritdoc/>
		public ICommandRegistry CommandRegistry { get; }

		/// <inheritdoc/>
		public ICommandHistory History { get; }

		/// <inheritdoc/>
		public IAutoCompleteEngine AutoComplete { get; }

		/// <inheritdoc/>
		public IConsoleOutput Output { get; }

		/// <inheritdoc/>
		public IConsoleSettings Settings { get; }

		/// <inheritdoc/>
		public event Action<string> OnCommandExecuted;

		/// <inheritdoc/>
		public event Action<bool> OnVisibilityChanged;

		/// <inheritdoc/>
		public void Show()
		{
			if (isVisible)
			{
				return;
			}

			isVisible = true;

			OnVisibilityChanged?.Invoke(true);
		}

		/// <inheritdoc/>
		public void Hide()
		{
			if (!isVisible)
			{
				return;
			}

			isVisible = false;

			OnVisibilityChanged?.Invoke(false);
		}

		/// <inheritdoc/>
		public void Toggle()
		{
			if (isVisible)
			{
				Hide();
			}
			else
			{
				Show();
			}
		}

		/// <inheritdoc/>
		public ConsoleCommandResult ExecuteCommand(string commandLine)
		{
			if (string.IsNullOrWhiteSpace(commandLine))
			{
				return ConsoleCommandResult.Error("Empty command");
			}

			History.Add(commandLine);

			Output.Append(new ConsoleMessage(
				"> " + commandLine,
				ConsoleColor.Cyan,
				ConsoleMessageType.Command));

			var tokens = tokenizer.Tokenize(commandLine);

			if (tokens.Length == 0)
			{
				return ConsoleCommandResult.Error("Invalid command");
			}

			var commandName = tokens[0].Text;

			var args = new string[tokens.Length - 1];

			for (int i = 1; i < tokens.Length; i++)
			{
				args[i - 1] = tokens[i].Text;
			}

			if (!CommandRegistry.TryGetCommand(commandName, out var command))
			{
				var error =
					$"Unknown command: '{commandName}'. Type 'help' for available commands.";

				Output.Append(new ConsoleMessage(
					error,
					ConsoleColor.Red,
					ConsoleMessageType.Error));

				return ConsoleCommandResult.Error(error);
			}

			try
			{
				var result = command.Execute(args, context);

				if (!string.IsNullOrEmpty(result.Message))
				{
					var color = result.Success
						? ConsoleColor.Default
						: ConsoleColor.Red;

					var type = result.Success
						? ConsoleMessageType.Normal
						: ConsoleMessageType.Error;

					Output.Append(new ConsoleMessage(
						result.Message,
						color,
						type));
				}

				OnCommandExecuted?.Invoke(commandLine);

				return result;
			}
			catch (Exception ex)
			{
				var error = $"Command error: {ex.Message}";

				Output.Append(new ConsoleMessage(
					error,
					ConsoleColor.Red,
					ConsoleMessageType.Error));

				return ConsoleCommandResult.Error(error);
			}
		}

		private void RegisterBuiltInCommands()
		{
			CommandRegistry.RegisterCommand(new HelpCommand(CommandRegistry));

			CommandRegistry.RegisterCommand(new ClearCommand());

			CommandRegistry.RegisterCommand(new EchoCommand());

			CommandRegistry.RegisterCommand(new HistoryCommand());

			CommandRegistry.RegisterCommand(new SetCommand());

			CommandRegistry.RegisterCommand(new GetCommand());
		}
	}
}
