namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Thrown when a profiler backend fails to initialize or encounters a
	/// fatal error during operation.
	/// </summary>
	public class ProfilingBackendException
		: ProfilingException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public ProfilingBackendException(
			string message)
			: base(message)
		{
		}

		/// <summary>Initializes the exception with a message and inner exception.</summary>
		public ProfilingBackendException(
			string message,
			System.Exception innerException)
			: base(message, innerException)
		{
		}
	}
}
