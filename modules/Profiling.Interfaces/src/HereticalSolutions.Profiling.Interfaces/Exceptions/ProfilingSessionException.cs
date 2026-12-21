namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Thrown when a profiling session encounters an invalid operation, such as
	/// ending a frame that was never begun, or operating on a disposed session.
	/// </summary>
	public class ProfilingSessionException
		: ProfilingException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public ProfilingSessionException(
			string message)
			: base(message)
		{
		}
	}
}
