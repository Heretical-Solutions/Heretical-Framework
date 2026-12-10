namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Result of a command execution.
	/// </summary>
	public struct ConsoleCommandResult
	{
		public bool Success;

		public string Message;

		public object Data;

		public static ConsoleCommandResult Ok(
			string message = null,
			object data = null)
		{
			return new ConsoleCommandResult
			{
				Success = true,
				Message = message,
				Data = data,
			};
		}

		public static ConsoleCommandResult Error(string message)
		{
			return new ConsoleCommandResult
			{
				Success = false,
				Message = message,
				Data = null,
			};
		}
	}
}
