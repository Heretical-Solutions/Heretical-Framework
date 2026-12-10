namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Simple data holder for the assembled logging pipeline.
	/// Created by the builder, consumed by Logger at runtime.
	/// </summary>
	public class LogPipeline
		: ILogPipeline
	{
		public LogPipeline(
			ILogFilter[] filters,
			ILogEnricher[] enrichers,
			ILogSink[] sinks)
		{
			Filters = filters ?? System
				.Array
				.Empty<ILogFilter>();

			Enrichers = enrichers ?? System
				.Array
				.Empty<ILogEnricher>();

			Sinks = sinks ?? System
				.Array
				.Empty<ILogSink>();
		}

		#region ILogPipeline

		public ILogFilter[] Filters { get; }

		public ILogEnricher[] Enrichers { get; }

		public ILogSink[] Sinks { get; }

		#endregion
	}
}
