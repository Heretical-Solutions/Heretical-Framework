using System;
using System.Threading;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Core logger implementation.
	/// Owns the pipeline (filters, enrichers, sinks) and pools.
	/// Prepare() checks filters immediately — if filtered, returns NullLogStatement (zero alloc).
	/// Simple API (Log/LogWarning/LogError) delegates to Prepare() with default severity.
	/// </summary>
	public class Logger
		: ILogger
	{
		private readonly ILogFilter[] filters;

		private readonly ILogEnricher[] enrichers;

		private readonly ILogSink[] sinks;

		private readonly ILogEntryPool entryPool;

		private readonly ILogStatementPool statementPool;

		private readonly ESeverity defaultMinimumSeverity;

		public Logger(
			ILogFilter[] filters,
			ILogEnricher[] enrichers,
			ILogSink[] sinks,
			ILogEntryPool entryPool,
			ILogStatementPool statementPool,
			ESeverity defaultMinimumSeverity)
		{
			this.filters = filters ?? Array.Empty<ILogFilter>();

			this.enrichers = enrichers ?? Array.Empty<ILogEnricher>();

			this.sinks = sinks ?? Array.Empty<ILogSink>();

			this.entryPool = entryPool;

			this.statementPool = statementPool;

			this.defaultMinimumSeverity = defaultMinimumSeverity;
		}

		#region ILogger — Simple API

		public void Log(
			string message)
		{
			Prepare()
				.Log(message);
		}

		public void LogWarning(
			string message)
		{
			Prepare()
				.SetSeverity(ESeverity.WARNING)
				.LogWarning(message);
		}

		public void LogError(
			string message)
		{
			Prepare()
				.SetSeverity(ESeverity.ERROR)
				.LogError(message);
		}

		public string FormatException(
			string message)
		{
			return Prepare()
				.SetSeverity(ESeverity.ERROR)
				.FormatException(message);
		}

		#endregion

		#region ILogger — Prepare API

		public ILogStatement Prepare()
		{
			return PrepareInternal(
				null,
				defaultMinimumSeverity);
		}

		public ILogStatement Prepare(
			Type sourceType)
		{
			return PrepareInternal(
				sourceType,
				defaultMinimumSeverity);
		}

		public ILogStatement Prepare<TSource>()
		{
			return PrepareInternal(
				typeof(TSource),
				defaultMinimumSeverity);
		}

		public ILogStatement Prepare(
			Type sourceType,
			ESeverity severity)
		{
			return PrepareInternal(
				sourceType,
				severity);
		}

		public ILogStatement Prepare<TSource>(
			ESeverity severity)
		{
			return PrepareInternal(
				typeof(TSource),
				severity);
		}

		#endregion

		private ILogStatement PrepareInternal(
			Type sourceType,
			ESeverity severity)
		{
			// Early return: check all filters BEFORE allocating anything
			for (int i = 0; i < filters.Length; i++)
			{
				try
				{
					if (!filters[i]
						.ShouldLog(
							sourceType,
							severity))
					{
						return NullLogStatement.Instance;
					}
				}
				catch
				{
					// Filters must never throw
				}
			}

			// All filters passed — allocate entry and statement
			ILogEntry entry = entryPool != null
				? entryPool.Pop()
				: new LogEntry();

			entry.Severity = severity;

			entry.SourceType = sourceType;

			entry.SourceName = sourceType?.Name;

			entry.Timestamp = DateTime.UtcNow;

			entry.ThreadId = Thread
				.CurrentThread
				.ManagedThreadId;

			LogStatement statement;

			if (statementPool != null)
			{
				var pooled = statementPool.Pop();

				statement = pooled as LogStatement;

				// Pool returned something unexpected, create fresh
				statement ??= new LogStatement();
			}
			else
			{
				statement = new LogStatement();
			}

			statement.Initialize(
				entry,
				enrichers,
				sinks,
				filters,
				entryPool,
				statementPool);

			return statement;
		}
	}
}
