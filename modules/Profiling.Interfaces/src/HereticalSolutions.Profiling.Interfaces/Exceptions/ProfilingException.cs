using System;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Base class for all profiling-related exceptions.
	/// </summary>
	public class ProfilingException
		: Exception
	{
		/// <summary>Initializes the exception with a message.</summary>
		public ProfilingException(
			string message)
			: base(message)
		{
		}

		/// <summary>Initializes the exception with a message and inner exception.</summary>
		public ProfilingException(
			string message,
			Exception innerException)
			: base(message, innerException)
		{
		}
	}
}
