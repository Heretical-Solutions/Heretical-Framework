namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Echoes text to the console output.
	/// </summary>
	public class EchoCommand
		: BaseConsoleCommand
	{
		/// <inheritdoc/>
		public override string Name => "echo";

		/// <inheritdoc/>
		public override string Description => "Outputs text to the console";

		/// <inheritdoc/>
		public override string Usage => "echo <text>";

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			if (args.Length == 0)
			{
				context.WriteLine(string.Empty);

				return ConsoleCommandResult.Ok();
			}

			context.WriteLine(string.Join(" ", args));

			return ConsoleCommandResult.Ok();
		}
	}
}
