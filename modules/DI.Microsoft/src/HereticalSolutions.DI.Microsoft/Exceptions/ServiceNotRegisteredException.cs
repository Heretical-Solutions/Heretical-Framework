using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Thrown when a resolution is requested for a service that has no
	/// registration in the container.
	/// </summary>
	public class ServiceNotRegisteredException : DIException
	{
		/// Initializes the exception with a message.
		public ServiceNotRegisteredException(string message)
			: base(message) { }

		/// Initializes the exception with a message and an inner exception.
		public ServiceNotRegisteredException(string message, Exception inner)
			: base(message, inner) { }
	}
}