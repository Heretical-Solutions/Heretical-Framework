using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A phase rule was violated (resolve-before-build or register-after-build).
	/// </summary>
	public class ContainerPhaseException : DIException
	{
		public ContainerPhaseException(string message) : base(message) { }
		public ContainerPhaseException(string message, Exception inner) : base(message, inner) { }
	}
}
