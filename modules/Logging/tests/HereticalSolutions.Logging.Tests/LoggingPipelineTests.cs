using System;
using System.Threading.Tasks;

using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Logging.Tests
{
	[TestFixture]
	public class LoggingPipelineTests
	{
		[Test]
		public void NullLogStatement_IsSingletonAndNoOps()
		{
			var statement = NullLogStatement.Instance;

			Assert.AreSame(NullLogStatement.Instance, statement);
			Assert.IsFalse(statement.IsActive);
			Assert.DoesNotThrow(() =>
				statement
					.SetSeverity(ESeverity.FATAL)
					.SetSource<LoggingPipelineTests>()
					.AddMetadata("key", "value")
					.AddStackTrace()
					.Log("ignored"));
			Assert.AreEqual("unchanged", statement.FormatException("unchanged"));
		}

		[Test]
		public void Prepare_BelowMinimumSeverity_DoesNotPopPools()
		{
			var entries = new CountingEntryPool();
			var statements = new CountingStatementPool();
			var logger = LoggingTestHelpers.CreateLogger(
				new CaptureSink(),
				new ILogFilter[] { new MinimumSeverityFilter(ESeverity.ERROR) },
				entryPool: entries,
				statementPool: statements);

			var statement = logger.Prepare<LoggingPipelineTests>(ESeverity.DEBUG);

			Assert.AreSame(NullLogStatement.Instance, statement);
			Assert.AreEqual(0, entries.Pops);
			Assert.AreEqual(0, statements.Pops);
		}

		[Test]
		public void Log_EnrichesEmitsAndReturnsPools()
		{
			var sink = new CaptureSink();
			var entries = new CountingEntryPool();
			var statements = new CountingStatementPool();
			var logger = LoggingTestHelpers.CreateLogger(
				sink,
				enrichers: new ILogEnricher[] { new LogTypePrefixEnricher() },
				entryPool: entries,
				statementPool: statements);

			logger.Log("hello");

			var entry = LoggingTestHelpers.Single(sink);
			Assert.AreEqual("[DEBUG] hello", entry.Message);
			Assert.AreEqual(ELogType.LOG, entry.LogType);
			Assert.AreEqual(ESeverity.DEBUG, entry.Severity);
			Assert.AreEqual(1, entries.Pops);
			Assert.AreEqual(1, entries.Pushes);
			Assert.AreEqual(1, statements.Pops);
			Assert.AreEqual(1, statements.Pushes);
		}

		[Test]
		public void LogWarningAndError_PreserveTypesAndSeverities()
		{
			var sink = new CaptureSink();
			var logger = LoggingTestHelpers.CreateLogger(sink);

			logger.LogWarning("warning");
			logger.LogError("error");

			Assert.AreEqual(2, sink.Entries.Count);
			Assert.IsTrue(sink.Entries.TryDequeue(out var warning));
			Assert.IsTrue(sink.Entries.TryDequeue(out var error));
			Assert.AreEqual(ELogType.WARNING, warning.LogType);
			Assert.AreEqual(ESeverity.WARNING, warning.Severity);
			Assert.AreEqual(ELogType.ERROR, error.LogType);
			Assert.AreEqual(ESeverity.ERROR, error.Severity);
		}

		[Test]
		public void Statement_SourceMetadataAndStackTrace_AreCaptured()
		{
			var sink = new CaptureSink();
			var logger = LoggingTestHelpers.CreateLogger(
				sink,
				enrichers: new ILogEnricher[] { new SourceTypeEnricher() });

			logger
				.Prepare<LoggingPipelineTests>(ESeverity.INFO)
				.AddMetadata("answer", 42)
				.AddStackTrace()
				.Log("details");

			var entry = LoggingTestHelpers.Single(sink);
			StringAssert.StartsWith("[LoggingPipelineTests] ", entry.Message);
			Assert.AreEqual(nameof(LoggingPipelineTests), entry.SourceName);
			Assert.AreEqual(42, entry.Metadata["answer"]);
			Assert.IsTrue(entry.Metadata.ContainsKey(LoggingConstants.METADATA_KEY_STACK_TRACE));
		}

		[Test]
		public void FormatException_UsesPipelineWithoutEmitting()
		{
			var sink = new CaptureSink();
			var logger = LoggingTestHelpers.CreateLogger(
				sink,
				enrichers: new ILogEnricher[] { new LogTypePrefixEnricher() });

			string result = logger.FormatException("failure");

			Assert.AreEqual("[EXCEPTION] failure", result);
			Assert.IsTrue(sink.Entries.IsEmpty);
		}

		[Test]
		public void CompositeSink_ContinuesAfterThrowingSink()
		{
			var capture = new CaptureSink();
			var sink = new CompositeSink(new ILogSink[] { new ThrowingSink(), capture });
			var logger = LoggingTestHelpers.CreateLogger(sink);

			Assert.DoesNotThrow(() => logger.Log("survives"));
			Assert.AreEqual("survives", LoggingTestHelpers.Single(capture).Message);
		}

		[Test]
		public void Builder_ResolverHonorsSourceRules()
		{
			var resolver = new LoggerBuilder()
				.New()
				.ToggleAllowedByDefault(false)
				.ToggleLogSource<LoggingPipelineTests>(true)
				.Build();

			Assert.IsNotNull(resolver.GetDefaultLogger());
			Assert.IsNotNull(resolver.GetLogger<LoggingPipelineTests>());
			Assert.IsNull(resolver.GetLogger<LogEntry>());
		}

		[Test]
		public void Builder_BranchEnrichmentDoesNotPolluteOtherSinks()
		{
			var plain = new CaptureSink();
			var branch = new CaptureSink();
			var resolver = new LoggerBuilder()
				.New()
				.WithEnricher(new PrefixEnricher("[root] "))
				.WithSink(plain)
				.Branch(builder => builder
					.WithEnricher(new PrefixEnricher("[branch] "))
					.WithSink(branch))
				.Build();

			resolver.GetDefaultLogger().Log("message");

			Assert.AreEqual("[root] message", LoggingTestHelpers.Single(plain).Message);
			Assert.AreEqual("[root] message[branch] ", LoggingTestHelpers.Single(branch).Message);
		}

		[Test]
		public void Builder_WithThreadSafety_EmitsConcurrentLogs()
		{
			var sink = new CaptureSink();
			var resolver = new LoggerBuilder()
				.New()
				.WithSink(sink)
				.WithThreadSafety()
				.Build();

			Parallel.For(0, 32, index =>
				resolver.GetDefaultLogger().Log($"message-{index}"));

			Assert.AreEqual(32, sink.Entries.Count);
		}

		[Test]
		public void LogEntryPool_ReusesCleanEntries()
		{
			var pool = new LogEntryPool(1);
			var entry = pool.Pop();
			entry.Message = "old";
			entry.Severity = ESeverity.FATAL;
			entry.AddMetadata("old", true);

			pool.Push(entry);
			var reused = pool.Pop();

			Assert.AreSame(entry, reused);
			Assert.IsNull(reused.Message);
			Assert.AreEqual(ESeverity.INFO, reused.Severity);
			Assert.IsEmpty(reused.AllMetadata);
		}

		[Test]
		public void LoggingExtensions_NullLogger_IsSafe()
		{
			ILogger logger = null;

			Assert.DoesNotThrow(() => logger.Log<LoggingPipelineTests>("ignored"));
			Assert.DoesNotThrow(() => logger.LogWarning<LoggingPipelineTests>("ignored"));
			Assert.DoesNotThrow(() => logger.LogError<LoggingPipelineTests>("ignored"));
			Assert.AreEqual("message", logger.FormatException<LoggingPipelineTests>("message"));
		}

		[Test]
		public void LoggerFactory_BuildsEngineIndependentSurfaces()
		{
			var factory = new LoggerFactory();

			Assert.IsNotNull(factory.BuildLoggerBuilder());
			Assert.IsNotNull(factory.BuildConsoleSink());
			Assert.AreEqual("logging.ini", LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);
		}
	}
}
