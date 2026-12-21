using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Runtime fault with fiber/PC/source context. Faults are exceptional —
	/// thrown by handlers, caught by the machine, surfaced via OnFault.
	/// </summary>
	public sealed class DiligentRuntimeFaultException
		: Exception
	{
		public DiligentRuntimeFaultException(
			string message,
			int fiberId = -1,
			int pc = -1,
			string location = null)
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
