using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Logging.Tests
{
	internal sealed class CapturedEntry
	{
		public ESeverity Severity;

		public ELogType LogType;

		public string SourceName;

		public string Message;

		public IReadOnlyDictionary<string, object> Metadata;
	}

	internal sealed class CaptureSink : ILogSink
	{
		public readonly ConcurrentQueue<CapturedEntry> Entries = new ConcurrentQueue<CapturedEntry>();

		public void Emit(ILogEntry entry)
		{
			Entries.Enqueue(new CapturedEntry
			{
				Severity = entry.Severity,
				LogType = entry.LogType,
				SourceName = entry.SourceName,
				Message = entry.Message,
				Metadata = new Dictionary<string, object>(entry.AllMetadata),
			});
		}

		public string FormatException(ILogEntry entry)
		{
			return entry.Message ?? string.Empty;
		}
	}

	internal sealed class PrefixEnricher : ILogEnricher
	{
		private readonly string prefix;

		public PrefixEnricher(string prefix)
		{
			this.prefix = prefix;
		}

		public void Enrich(ILogEntry entry)
		{
			entry.Message = string.Concat(entry.Message ?? string.Empty, prefix);
		}
	}

	internal sealed class CountingEntryPool : ILogEntryPool
	{
		public int Pops;

		public int Pushes;

		public ILogEntry Pop()
		{
			Pops++;
			return new LogEntry();
		}

		public void Push(ILogEntry entry)
		{
			Pushes++;
		}
	}

	internal sealed class CountingStatementPool : ILogStatementPool
	{
		public int Pops;

		public int Pushes;

		public ILogStatement Pop()
		{
			Pops++;
			return new LogStatement();
		}

		public void Push(ILogStatement statement)
		{
			Pushes++;
		}
	}

	internal sealed class ThrowingSink : ILogSink
	{
		public void Emit(ILogEntry entry)
		{
			throw new InvalidOperationException("Expected test exception");
		}

		public string FormatException(ILogEntry entry)
		{
			throw new InvalidOperationException("Expected test exception");
		}
	}

	internal static class LoggingTestHelpers
	{
		public static Logger CreateLogger(
			ILogSink sink,
			ILogFilter[] filters = null,
			ILogEnricher[] enrichers = null,
			ILogEntryPool entryPool = null,
			ILogStatementPool statementPool = null)
		{
			return new Logger(
				filters ?? Array.Empty<ILogFilter>(),
				enrichers ?? Array.Empty<ILogEnricher>(),
				new[] { sink },
				entryPool,
				statementPool,
				ESeverity.DEBUG);
		}

		public static CapturedEntry Single(CaptureSink sink)
		{
			Assert.AreEqual(1, sink.Entries.Count);
			Assert.IsTrue(sink.Entries.TryDequeue(out var entry));
			return entry;
		}
	}
}
