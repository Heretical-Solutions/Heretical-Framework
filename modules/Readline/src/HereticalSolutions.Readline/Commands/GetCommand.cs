namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Gets a console variable value.
	/// </summary>
	public class GetCommand
		: BaseConsoleCommand
	{
		/// <inheritdoc/>
		public override string Name => "get";

		/// <inheritdoc/>
		public override string Description => "Gets a console variable value";

		/// <inheritdoc/>
		public override string Usage => "get <name>";

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			if (args.Length == 0)
			{
				return ConsoleCommandResult.Error("Usage: get <name>");
			}

			var name = args[0];

			if (context.TryGetVariable(name, out var value))
			{
				context.WriteLine($"{name} = {value}");

				return ConsoleCommandResult.Ok();
			}

			return ConsoleCommandResult.Error($"Variable '{name}' not found");
		}
	}
}
