using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Thrown by <see cref="DiligentStackMachine.Run"/> when a fiber suspends on
	/// something that can never resolve synchronously (timer/event/task/join).
	/// </summary>
	public sealed class DiligentSuspensionException
		: Exception
	{
		public DiligentSuspensionException(
			string message,
			int fiberId,
			int pc,
			string location)
			: base(location != null ? $"{message} ({location})" : message)
		{
			FiberId = fiberId;

			PC = pc;

			Location = location;
		}

		public int FiberId { get; }

		public int PC { get; }

		public string Location { get; }
	}
}
