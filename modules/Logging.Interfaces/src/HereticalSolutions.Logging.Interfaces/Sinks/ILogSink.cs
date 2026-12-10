namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Terminal consumer of structured log entries.
	/// Sinks receive the fully enriched LogEntry and write it to their destination.
	/// Each sink is responsible for its own formatting (plain text, rich text, etc.)
	/// and its own thread safety if needed.
	/// </summary>
	public interface ILogSink
	{
		void Emit(
			ILogEntry entry);

		/// <summary>
		/// Formats an exception message through this sink's formatting rules
		/// and returns it as a string without emitting to the sink's destination.
		/// </summary>
		/// <returns></returns>
		string FormatException(
			ILogEntry entry);
	}
}
