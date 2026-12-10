using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A declared binder/module dependency could not be satisfied.
	/// </summary>
	public class BinderDependencyException : DIException
	{
		public BinderDependencyException(string message) : base(message) { }
		public BinderDependencyException(string message, Exception inner) : base(message, inner) { }
	}
}
