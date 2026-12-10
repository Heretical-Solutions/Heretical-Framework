namespace HereticalSolutions.Logging
{
	/// <summary>
	/// The assembled logging pipeline: filters → enrichers → sinks.
	/// Created by ILoggerBuilder. Consumed by Logger at runtime.
	/// </summary>
	public interface ILogPipeline
	{
		ILogFilter[] Filters { get; }

		ILogEnricher[] Enrichers { get; }

		ILogSink[] Sinks { get; }
	}
}
