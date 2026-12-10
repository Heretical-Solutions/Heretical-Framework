namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Pool for LogEntry instances to avoid GC pressure.
	/// Implementations can use the framework's existing IPool infrastructure
	/// or provide custom pooling strategies.
	/// </summary>
	public interface ILogEntryPool
	{
		ILogEntry Pop();

		void Push(
			ILogEntry entry);
	}
}
