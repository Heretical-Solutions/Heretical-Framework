namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Decorator that applies branch-specific enrichers before forwarding to the inner sink.
	/// Used by the builder to give each branch its own enricher chain.
	///
	/// The main pipeline enrichers run first (shared across all branches),
	/// then this decorator applies the branch-specific enrichers on a
	/// per-entry basis before forwarding to the actual sink.
	///
	/// IMPORTANT: Branch enrichers receive the SAME LogEntry instance as the main pipeline.
	/// If a branch enricher modifies entry.Message, subsequent branches will see the modification.
	/// For message-modifying enrichers in branches, consider cloning the message
	/// or using metadata keys instead.
	/// </summary>
	public class SinkWithEnrichers
		: ILogSink
	{
		private readonly ILogSink innerSink;

		private readonly ILogEnricher[] enrichers;

		/// <summary>
		/// Initializes a new instance of the <see cref="SinkWithEnrichers"/> class.
		/// </summary>
		/// <param name="innerSink"></param>
		/// <param name="enrichers"></param>
		public SinkWithEnrichers(
			ILogSink innerSink,
			ILogEnricher[] enrichers)
		{
			this.innerSink = innerSink;

			this.enrichers = enrichers ?? System
				.Array
				.Empty<ILogEnricher>();
		}

		#region ILogSink

		public void Emit(
			ILogEntry entry)
		{
			// Save original message so branch enrichers don't pollute other branches
			string originalMessage = entry.Message;

			for (int i = 0; i < enrichers.Length; i++)
			{
				try
				{
					enrichers[i]
						.Enrich(entry);
				}
				catch
				{
					// Enrichers must never throw
				}
			}

			try
			{
				innerSink.Emit(entry);
			}
			catch
			{
				// Sinks must never throw
			}

			// Restore original message for subsequent branches
			entry.Message = originalMessage;
		}

		public string FormatException(
			ILogEntry entry)
		{
			string originalMessage = entry.Message;

			for (int i = 0; i < enrichers.Length; i++)
			{
				try
				{
					enrichers[i]
						.Enrich(entry);
				}
				catch
				{
				}
			}

			string result;

			try
			{
				result = innerSink.FormatException(entry);
			}
			catch
			{
				result = entry.Message ?? string.Empty;
			}

			entry.Message = originalMessage;

			return result;
		}

		#endregion
	}
}
