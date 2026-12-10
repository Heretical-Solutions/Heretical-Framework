using System;
using System.Diagnostics;
using System.Threading;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Active log statement that holds a LogEntry and emits it through the pipeline
	/// when a terminal operation (Log/LogWarning/LogError/FormatException) is called.
	/// Poolable — returned to its pool after the terminal operation.
	/// </summary>
	public class LogStatement
		: ILogStatement
	{
		private ILogEntry entry;

		private ILogEnricher[] enrichers;

		private ILogSink[] sinks;

		private ILogFilter[] filters;

		private ILogEntryPool entryPool;

		private ILogStatementPool statementPool;

		public LogStatement()
		{
		}

		public void Initialize(
			ILogEntry entry,
			ILogEnricher[] enrichers,
			ILogSink[] sinks,
			ILogFilter[] filters,
			ILogEntryPool entryPool,
			ILogStatementPool statementPool)
		{
			this.entry = entry;

			this.enrichers = enrichers;

			this.sinks = sinks;

			this.filters = filters;

			this.entryPool = entryPool;

			this.statementPool = statementPool;
		}

		#region ILogStatement

		public bool IsActive => true;

		public ILogStatement SetSeverity(
			ESeverity severity)
		{
			if (entry != null)
			{
				entry.Severity = severity;
			}

			return this;
		}

		public ILogStatement SetSource(
			Type sourceType)
		{
			if (entry != null)
			{
				entry.SourceType = sourceType;

				entry.SourceName = sourceType?.Name;
			}

			return this;
		}

		public ILogStatement SetSource<TSource>()
		{
			return SetSource(typeof(TSource));
		}

		public ILogStatement SetSource(
			string sourceName)
		{
			if (entry != null)
			{
				entry.SourceName = sourceName;
			}

			return this;
		}

		public ILogStatement AddStackTrace()
		{
			if (entry != null)
			{
				var stackTrace = new StackTrace(
					1,
					true);

				entry.AddMetadata(
					LoggingConstants.METADATA_KEY_STACK_TRACE,
					stackTrace.ToString());
			}

			return this;
		}

		public ILogStatement AddMetadata(
			string key,
			object value)
		{
			entry?.AddMetadata(
				key,
				value);

			return this;
		}

		#region Terminal operations

		public void Log(
			string message)
		{
			EmitAndReturn(
				ELogType.LOG,
				message,
				null);
		}

		public void Log(
			string message,
			object[] arguments)
		{
			EmitAndReturn(
				ELogType.LOG,
				message,
				arguments);
		}

		public void LogWarning(
			string message)
		{
			EmitAndReturn(
				ELogType.WARNING,
				message,
				null);
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
			EmitAndReturn(
				ELogType.WARNING,
				message,
				arguments);
		}

		public void LogError(
			string message)
		{
			EmitAndReturn(
				ELogType.ERROR,
				message,
				null);
		}

		public void LogError(
			string message,
			object[] arguments)
		{
			EmitAndReturn(
				ELogType.ERROR,
				message,
				arguments);
		}

		public string FormatException(
			string message)
		{
			if (entry == null)
			{
				return message;
			}

			entry.LogType = ELogType.EXCEPTION_FORMAT;

			entry.Timestamp = DateTime.UtcNow;

			entry.ThreadId = Thread
				.CurrentThread
				.ManagedThreadId;

			// Build prefix via enrichers (they append to entry.Message)
			// Start with empty Message so enrichers accumulate the prefix,
			// then prepend the prefix to the original message.
			string originalMessage = message;

			entry.Message = string.Empty;

			if (enrichers != null)
			{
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
			}

			entry.Message = string.Concat(
				entry.Message,
				originalMessage);

			// For FormatException, we ask the first sink to format
			// (typically the sink will just return an enriched message string)
			string result = message;

			if (sinks != null
				&& sinks.Length > 0)
			{
				try
				{
					result = sinks[0]
						.FormatException(entry);
				}
				catch
				{
					// Sinks must never throw
				}
			}

			ReturnToPool();

			return result;
		}

		#endregion

		#endregion

		private void EmitAndReturn(
			ELogType logType,
			string message,
			object[] arguments)
		{
			if (entry == null)
			{
				ReturnToPool();

				return;
			}

			entry.LogType = logType;

			entry.Timestamp = DateTime.UtcNow;

			entry.ThreadId = Thread
				.CurrentThread
				.ManagedThreadId;

			if (arguments != null)
			{
				entry.AddMetadata(
					"ARGUMENTS",
					arguments);
			}

			// Build prefix via enrichers (they append to entry.Message)
			// Start with empty Message so enrichers accumulate the prefix,
			// then prepend the prefix to the original message.
			string originalMessage = message;

			entry.Message = string.Empty;

			if (enrichers != null)
			{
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
			}

			entry.Message = string.Concat(
				entry.Message,
				originalMessage);

			// Post-enrichment filter check
			if (filters != null)
			{
				for (int i = 0; i < filters.Length; i++)
				{
					try
					{
						if (!filters[i]
							.ShouldEmit(entry))
						{
							ReturnToPool();

							return;
						}
					}
					catch
					{
						// Filters must never throw
					}
				}
			}

			// Emit to sinks
			if (sinks != null)
			{
				for (int i = 0; i < sinks.Length; i++)
				{
					try
					{
						sinks[i]
							.Emit(entry);
					}
					catch
					{
						// Sinks must never throw
					}
				}
			}

			ReturnToPool();
		}

		private void ReturnToPool()
		{
			if (entry != null
				&& entryPool != null)
			{
				entry.Cleanup();

				entryPool.Push(entry);
			}

			entry = null;

			enrichers = null;

			sinks = null;

			filters = null;

			entryPool = null;

			if (statementPool != null)
			{
				var pool = statementPool;

				statementPool = null;

				pool.Push(this);
			}
			else
			{
				statementPool = null;
			}
		}
	}
}
