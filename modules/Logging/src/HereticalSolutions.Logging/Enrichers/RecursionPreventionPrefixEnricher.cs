namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Prepends the recursion prevention prefix to the message.
	/// Used when a log needs to pass through a system that might re-log it
	/// (e.g. Unity log callback → our logger → Unity sink).
	/// The RecursionPreventionFilter checks for this prefix and drops the log.
	/// </summary>
	public class RecursionPreventionPrefixEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			entry.Message = string.Concat(
				LoggingConstants.RecursionPreventionPrefix,
				entry.Message);
		}

		#endregion
	}
}
