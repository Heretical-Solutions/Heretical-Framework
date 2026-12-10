namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Sets a console variable.
	/// </summary>
	public class SetCommand
		: BaseConsoleCommand
	{
		/// <inheritdoc/>
		public override string Name => "set";

		/// <inheritdoc/>
		public override string Description => "Sets a console variable";

		/// <inheritdoc/>
		public override string Usage => "set <name> <value>";

		/// <inheritdoc/>
		public override ConsoleCommandResult Execute(
			string[] args,
			IConsoleContext context)
		{
			if (args.Length < 2)
			{
				return ConsoleCommandResult.Error("Usage: set <name> <value>");
			}

			var name = args[0];

			var value = string.Join(" ", args, 1, args.Length - 1);

			context.SetVariable(name, value);

			context.WriteSuccess($"Set {name} = {value}");

			return ConsoleCommandResult.Ok();
		}
	}
}
