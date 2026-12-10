using System.Text;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Clears the console output.
	/// </summary>
	public class ClearCommand
		: BaseConsoleCommand
	{
		/// <inheritdoc/>
		public override string Name => "clear";

		/// <inheritdoc/>
		public override string Description => "Clears the console output";

		/// <inheritdoc/>
		public override string[] Aliases => new[] { "cls" };

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			context.Clear();

			return ConsoleCommandResult.Ok();
		}
	}
}
