using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// A container feature was invoked that the adapter does not support.
	/// </summary>
	public class ContainerCapabilityException : DIException
	{
		public ContainerCapabilityException(string message) : base(message) { }
		public ContainerCapabilityException(string message, Exception inner) : base(message, inner) { }
	}
}
