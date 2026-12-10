using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Base type for all DI exceptions.
	/// </summary>
	public class DIException : Exception
	{
		public DIException(string message) : base(message) { }
		public DIException(string message, Exception inner) : base(message, inner) { }
	}
}
