using System.Collections.Generic;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Console execution context handed to commands. Exposes output, variables,
	/// and the owning console/settings — no statics or reflection required.
	/// </summary>
	public class ConsoleContext
		: IConsoleContext
	{
		private readonly IDevConsole console;

		private readonly Dictionary<string, string> variables =
			new Dictionary<string, string>(System.StringComparer.Ordinal);

		public ConsoleContext(IDevConsole console)
		{
			this.console =
				console
				?? throw new System.ArgumentNullException(nameof(console));
		}

		/// <inheritdoc/>
		public IDevConsole Console => console;

		/// <inheritdoc/>
		public IConsoleSettings Settings => console.Settings;

		/// <inheritdoc/>
		public IConsoleOutput Output => console.Output;

		/// <inheritdoc/>
		public void WriteLine(string message)
		{
			console.Output.Append(new ConsoleMessage(
				message,
				ConsoleColor.Default,
				ConsoleMessageType.Normal));
		}

		/// <inheritdoc/>
		public void WriteLine(
			string message,
			ConsoleColor color)
		{
			console.Output.Append(new ConsoleMessage(
				message,
				color,
				ConsoleMessageType.Normal));
		}

		/// <inheritdoc/>
		public void WriteError(string message)
		{
			console.Output.Append(new ConsoleMessage(
				message,
				ConsoleColor.Red,
				ConsoleMessageType.Error));
		}

		/// <inheritdoc/>
		public void WriteWarning(string message)
		{
			console.Output.Append(new ConsoleMessage(
				message,
				ConsoleColor.Yellow,
				ConsoleMessageType.Warning));
		}

		/// <inheritdoc/>
		public void WriteSuccess(string message)
		{
			console.Output.Append(new ConsoleMessage(
				message,
				ConsoleColor.Green,
				ConsoleMessageType.Success));
		}

		/// <inheritdoc/>
		public void Clear()
		{
			console.Output.Clear();
		}

		/// <inheritdoc/>
		public bool TryGetVariable(
			string name,
			out string value)
		{
			return variables.TryGetValue(name, out value);
		}

		/// <inheritdoc/>
		public void SetVariable(
			string name,
			string value)
		{
			variables[name] = value;
		}
	}
}
