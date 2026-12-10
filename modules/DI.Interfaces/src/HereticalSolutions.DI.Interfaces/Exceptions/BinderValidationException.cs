using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Post-build validation failed: a declared bind target was not registered.
	/// </summary>
	public class BinderValidationException : DIException
	{
		public BinderValidationException(string message) : base(message) { }
		public BinderValidationException(string message, Exception inner) : base(message, inner) { }
	}
}
