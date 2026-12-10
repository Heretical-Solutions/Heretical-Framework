using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A module-level failure (dependency, cycle, or install error).
	/// </summary>
	public class ModuleException : DIException
	{
		public ModuleException(string message) : base(message) { }
		public ModuleException(string message, Exception inner) : base(message, inner) { }
	}
}
