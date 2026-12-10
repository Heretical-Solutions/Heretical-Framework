namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Prepends the thread ID to the log message.
	/// Format: [T:id] message.
	/// </summary>
	public class ThreadIndexEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			entry.Message = string.Concat(
				entry.Message ?? string.Empty,
				"[THREAD:",
				entry
					.ThreadId
					.ToString(),
				"] ");
		}

		#endregion
	}
}
