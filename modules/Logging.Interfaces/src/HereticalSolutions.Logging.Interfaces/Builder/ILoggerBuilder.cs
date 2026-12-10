namespace HereticalSolutions.Logging.Builders
{
	/// <summary>
	/// Declarative builder for constructing a logging pipeline.
	///
	/// Usage:
	///   var resolver = builder
	///       .New()
	///       .WithSettings(settingsDTO)
	///       .WithFilter(new MinimumSeverityFilter())
	///       .WithEnricher(new TimestampEnricher(utc: true))
	///       .WithEnricher(new SourceTypeEnricher())
	///       .WithSink(new ConsoleSink())
	///       .Branch(branch => branch
	///           .WithEnricher(new UnityObjectEnricher())
	///           .WithSink(new UnityDebugLogSink()))
	///       .ToggleAllowedByDefault(true)
	///       .ToggleLogSource&lt;NoisyClass&gt;(false)
	///       .Build().
	/// </summary>
	public interface ILoggerBuilder
	{
		ILoggerBuilder New();

		ILoggerBuilder WithSettings(
			LoggingSettingsDTO settings);

		ILoggerBuilder WithFilter(
			ILogFilter filter);

		ILoggerBuilder WithEnricher(
			ILogEnricher enricher);

		ILoggerBuilder WithSink(
			ILogSink sink);

		/// <summary>
		/// Creates a branch in the pipeline.
		/// The branch receives its own enricher/sink chain
		/// but shares the parent's filters.
		/// This enables e.g. Unity sink with Unity-specific enrichers
		/// alongside a Console sink with plain-text enrichers.
		/// </summary>
		/// <returns></returns>
		ILoggerBuilder Branch(
			System.Action<ILoggerBranchBuilder> configureBranch);

		ILoggerBuilder WithThreadSafety();

		ILoggerBuilder WithRecursionPrevention();

		ILoggerBuilder WithEntryPool(
			ILogEntryPool entryPool);

		ILoggerBuilder WithStatementPool(
			ILogStatementPool statementPool);

		ILoggerBuilder ToggleAllowedByDefault(
			bool allowed);

		ILoggerBuilder ToggleLogSource<TLogSource>(
			bool allowed);

		ILoggerBuilder ToggleLogSource(
			System.Type logSourceType,
			bool allowed);

		ILoggerResolver Build();
	}

	/// <summary>
	/// Builder for a branch within the pipeline.
	/// Branches have their own enrichers and sinks
	/// but inherit the parent pipeline's filters.
	/// </summary>
	public interface ILoggerBranchBuilder
	{
		ILoggerBranchBuilder WithEnricher(
			ILogEnricher enricher);

		ILoggerBranchBuilder WithSink(
			ILogSink sink);

		ILoggerBranchBuilder WithThreadSafety();
	}
}
