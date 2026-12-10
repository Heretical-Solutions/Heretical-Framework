namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Appends stack trace to the message if the LogEntry has stack trace metadata.
	/// The stack trace is added to metadata by LogStatement.AddStackTrace().
	/// </summary>
	public class StackTraceEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			if (!entry.HasMetadata(
				LoggingConstants.METADATA_KEY_STACK_TRACE))
			{
				return;
			}

			var stackTrace = entry.GetMetadata<string>(
				LoggingConstants.METADATA_KEY_STACK_TRACE);

			if (!string.IsNullOrEmpty(stackTrace))
			{
				entry.Message = string.Concat(
					entry.Message,
					"\nStack trace:\n",
					stackTrace);
			}
		}

		#endregion
	}
}
