using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A binder's <see cref="IBinder.Bind"/> threw. Wraps the original and names the binder.
	/// </summary>
	public class BinderExecutionException : DIException
	{
		public BinderExecutionException(string message) : base(message) { }
		public BinderExecutionException(string message, Exception inner) : base(message, inner) { }
	}
}
