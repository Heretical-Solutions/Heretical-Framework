namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Forwards log entries to multiple child sinks.
	/// Used by the builder to create branching pipelines where each branch
	/// has its own enrichers but shares a common filter set.
	/// </summary>
	public class CompositeSink
		: ILogSink
	{
		private readonly ILogSink[] childSinks;

		/// <summary>
		/// Initializes a new instance of the <see cref="CompositeSink"/> class.
		/// </summary>
		/// <param name="childSinks"></param>
		public CompositeSink(
			ILogSink[] childSinks)
		{
			this.childSinks = childSinks ?? System
				.Array
				.Empty<ILogSink>();
		}

		#region ILogSink

		public void Emit(
			ILogEntry entry)
		{
			for (int i = 0; i < childSinks.Length; i++)
			{
				try
				{
					childSinks[i]
						.Emit(entry);
				}
				catch
				{
					// Child sinks must never throw
				}
			}
		}

		public string FormatException(
			ILogEntry entry)
		{
			// Use first child for formatting
			if (childSinks.Length > 0)
			{
				try
				{
					return childSinks[0]
						.FormatException(entry);
				}
				catch
				{
				}
			}

			return entry.Message ?? string.Empty;
		}

		#endregion
	}
}
