using System.Text;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Shows command history, optionally filtered by a search term.
	/// Reaches the history through the execution context — no statics or reflection.
	/// </summary>
	public class HistoryCommand
		: BaseConsoleCommand
	{
		/// <inheritdoc/>
		public override string Name => "history";

		/// <inheritdoc/>
		public override string Description => "Shows command history";

		/// <inheritdoc/>
		public override string Usage => "history [search_term]";

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			var history = context.Console.History;

			string[] entries;

			if (args.Length > 0)
			{
				var searchTerm = string.Join(" ", args);

				entries = history.Search(searchTerm);

				if (entries.Length == 0)
				{
					context.WriteLine($"No history entries found matching '{searchTerm}'");

					return ConsoleCommandResult.Ok();
				}
			}
			else
			{
				entries = history.GetAll();

				if (entries.Length == 0)
				{
					context.WriteLine("History is empty");

					return ConsoleCommandResult.Ok();
				}
			}

			var sb = new StringBuilder();

			sb.AppendLine("Command history:");

			for (int i = 0; i < entries.Length; i++)
			{
				sb.AppendLine($"  {i + 1,4}  {entries[i]}");
			}

			context.WriteLine(sb.ToString());

			return ConsoleCommandResult.Ok();
		}
	}
}
