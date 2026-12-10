using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A dependency cycle was detected. The message contains the full cycle path.
	/// </summary>
	public class BinderCycleException : DIException
	{
		public BinderCycleException(string message) : base(message) { }
		public BinderCycleException(string message, Exception inner) : base(message, inner) { }
	}
}
