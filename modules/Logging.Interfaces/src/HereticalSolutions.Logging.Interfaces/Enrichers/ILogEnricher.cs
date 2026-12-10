namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Mutates a LogEntry before it reaches sinks.
	/// Can add metadata, modify message, attach objects (e.g. Unity Object refs), etc.
	/// Enrichers operate on structured log data (the whole
	/// <see cref="ILogEntry"/>), not on formatted strings.
	/// </summary>
	public interface ILogEnricher
	{
		void Enrich(
			ILogEntry entry);
	}
}
