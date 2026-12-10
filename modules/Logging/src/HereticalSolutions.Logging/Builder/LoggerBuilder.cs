using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging.Builders
{
	/// <summary>
	/// Declarative builder for constructing a complete logging pipeline.
	///
	/// Usage:
	///   var resolver = new LoggerBuilder()
	///       .New()
	///       .WithSettings(settingsDTO)
	///       .WithEnricher(new TimestampEnricher(utc: true))
	///       .WithEnricher(new SourceTypeEnricher())
	///       .WithEnricher(new LogTypePrefixEnricher())
	///       .WithSink(new ConsoleSink(useColors: true))
	///       .Branch(branch => branch
	///           .WithEnricher(new UnityObjectEnricher())
	///           .WithSink(new UnityDebugLogSink()))
	///       .WithThreadSafety()
	///       .WithRecursionPrevention()
	///       .ToggleAllowedByDefault(true)
	///       .ToggleLogSource&lt;NoisyClass&gt;(false)
	///       .Build().
	/// </summary>
	public class LoggerBuilder
		: ILoggerBuilder
	{
		private LoggingSettingsDTO settings;

		private List<ILogFilter> filters;

		private List<ILogEnricher> enrichers;

		private List<ILogSink> sinks;

		private Dictionary<Type, bool> explicitLogSourceRules;

		private bool allowedByDefault;

		private bool threadSafe;

		private bool recursionPrevention;

		private ILogEntryPool customEntryPool;

		private ILogStatementPool customStatementPool;

		private int poolPrewarmCount;

		/// <summary>
		/// Initializes a new instance of the <see cref="LoggerBuilder"/> class.
		/// </summary>
		public LoggerBuilder()
		{
			poolPrewarmCount = 16;
		}

		#region ILoggerBuilder

		public ILoggerBuilder New()
		{
			settings = null;

			filters = new List<ILogFilter>();

			enrichers = new List<ILogEnricher>();

			sinks = new List<ILogSink>();

			explicitLogSourceRules = new Dictionary<Type, bool>();

			allowedByDefault = true;

			threadSafe = false;

			recursionPrevention = false;

			customEntryPool = null;

			customStatementPool = null;

			return this;
		}

		public ILoggerBuilder WithSettings(
			LoggingSettingsDTO settings)
		{
			this.settings = settings;

			return this;
		}

		public ILoggerBuilder WithFilter(
			ILogFilter filter)
		{
			if (filter != null)
			{
				filters.Add(filter);
			}

			return this;
		}

		public ILoggerBuilder WithEnricher(
			ILogEnricher enricher)
		{
			if (enricher != null)
			{
				enrichers.Add(enricher);
			}

			return this;
		}

		public ILoggerBuilder WithSink(
			ILogSink sink)
		{
			if (sink != null)
			{
				sinks.Add(sink);
			}

			return this;
		}

		public ILoggerBuilder Branch(
			Action<ILoggerBranchBuilder> configureBranch)
		{
			if (configureBranch == null)
			{
				return this;
			}

			var branchBuilder = new LoggerBranchBuilder();

			configureBranch(branchBuilder);

			var branchSink = branchBuilder.BuildBranchSink();

			if (branchSink != null)
			{
				sinks.Add(branchSink);
			}

			return this;
		}

		public ILoggerBuilder WithThreadSafety()
		{
			threadSafe = true;

			return this;
		}

		public ILoggerBuilder WithRecursionPrevention()
		{
			recursionPrevention = true;

			return this;
		}

		public ILoggerBuilder WithEntryPool(
			ILogEntryPool entryPool)
		{
			customEntryPool = entryPool;

			return this;
		}

		public ILoggerBuilder WithStatementPool(
			ILogStatementPool statementPool)
		{
			customStatementPool = statementPool;

			return this;
		}

		public ILoggerBuilder ToggleAllowedByDefault(
			bool allowed)
		{
			allowedByDefault = allowed;

			return this;
		}

		public ILoggerBuilder ToggleLogSource<TLogSource>(
			bool allowed)
		{
			explicitLogSourceRules[typeof(TLogSource)] = allowed;

			return this;
		}

		public ILoggerBuilder ToggleLogSource(
			Type logSourceType,
			bool allowed)
		{
			if (logSourceType != null)
			{
				explicitLogSourceRules[logSourceType] = allowed;
			}

			return this;
		}

		public ILoggerResolver Build()
		{
			// Build filters
			var allFilters = new List<ILogFilter>();

			// Settings-based filter first (handles global enable, per-source rules)
			if (settings != null)
			{
				allFilters.Add(new SettingsBasedFilter(settings));
			}

			// Recursion prevention
			if (recursionPrevention)
			{
				allFilters.Add(new RecursionPreventionFilter());
			}

			// User-specified filters
			allFilters.AddRange(filters);

			// Build sinks with thread safety if needed
			ILogSink[] finalSinks;

			if (threadSafe)
			{
				var wrappedSinks = new List<ILogSink>();

				for (int i = 0; i < sinks.Count; i++)
				{
					// Don't double-wrap sinks that are already thread-safe
					if (sinks[i] is SinkWithSemaphore)
					{
						wrappedSinks.Add(sinks[i]);
					}
					else
					{
						wrappedSinks.Add(
							new SinkWithSemaphore(sinks[i]));
					}
				}

				finalSinks = wrappedSinks.ToArray();
			}
			else
			{
				finalSinks = sinks.ToArray();
			}

			// Build pools
			ILogEntryPool entryPool = customEntryPool
				?? new LogEntryPool(poolPrewarmCount);

			ILogStatementPool statementPool = customStatementPool
				?? new LogStatementPool(poolPrewarmCount);

			// Determine default minimum severity
			ESeverity defaultMinimumSeverity = settings != null
				? settings.DefaultMinimumSeverity
				: ESeverity.DEBUG;

			// Build the logger
			var logger = new Logger(
				allFilters.ToArray(),
				enrichers.ToArray(),
				finalSinks,
				entryPool,
				statementPool,
				defaultMinimumSeverity);

			// Build the resolver
			// Merge settings source overrides into explicit rules
			var mergedRules = new Dictionary<Type, bool>(explicitLogSourceRules);

			return new LoggerResolver(
				logger,
				mergedRules,
				allowedByDefault);
		}

		#endregion
	}
}
