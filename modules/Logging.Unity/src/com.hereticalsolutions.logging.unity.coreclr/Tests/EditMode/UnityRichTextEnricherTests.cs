using NUnit.Framework;

namespace HereticalSolutions.Logging.Unity.Tests
{
	[TestFixture]
	public sealed class UnityRichTextEnricherTests
	{
		[Test]
		public void Enrich_ErrorEntry_AddsRedRichText()
		{
			var entry = new LogEntry
			{
				Severity = ESeverity.ERROR,
				LogType = ELogType.ERROR,
				Message = "enricher-probe-ALPHA"
			};

			new UnityRichTextEnricher().Enrich(entry);

			Assert.IsTrue(entry.HasMetadata(LoggingConstants.METADATA_KEY_RICH_TEXT));
			Assert.AreEqual(
				"<color=#FF4444>enricher-probe-ALPHA</color>",
				entry.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
		}

		[Test]
		public void Enrich_ExceptionFormatEntry_AddsRedRichText()
		{
			var entry = new LogEntry
			{
				Severity = ESeverity.FATAL,
				LogType = ELogType.EXCEPTION_FORMAT,
				Message = "enricher-probe-BRAVO"
			};

			new UnityRichTextEnricher().Enrich(entry);

			Assert.AreEqual(
				"<color=#FF4444>enricher-probe-BRAVO</color>",
				entry.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
		}

		[Test]
		public void Enrich_WarningEntry_AddsAmberRichText()
		{
			var entry = new LogEntry
			{
				Severity = ESeverity.WARNING,
				LogType = ELogType.WARNING,
				Message = "enricher-probe-CHARLIE"
			};

			new UnityRichTextEnricher().Enrich(entry);

			Assert.AreEqual(
				"<color=#FFAA00>enricher-probe-CHARLIE</color>",
				entry.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
		}

		[Test]
		public void Enrich_InfoSeverityInfoEntry_AddsNoRichText()
		{
			var entry = new LogEntry
			{
				Severity = ESeverity.INFO,
				LogType = ELogType.LOG,
				Message = "enricher-probe-DELTA"
			};

			new UnityRichTextEnricher().Enrich(entry);

			Assert.IsFalse(entry.HasMetadata(LoggingConstants.METADATA_KEY_RICH_TEXT));
		}

		[Test]
		public void Enrich_LowSeverities_AddSeverityColors()
		{
			var verbose = new LogEntry
			{
				Severity = ESeverity.VERBOSE,
				LogType = ELogType.LOG,
				Message = "verbose-probe"
			};

			var debug = new LogEntry
			{
				Severity = ESeverity.DEBUG,
				LogType = ELogType.LOG,
				Message = "debug-probe"
			};

			var fatal = new LogEntry
			{
				Severity = ESeverity.FATAL,
				LogType = ELogType.LOG,
				Message = "fatal-probe"
			};

			var enricher = new UnityRichTextEnricher();

			enricher.Enrich(verbose);
			enricher.Enrich(debug);
			enricher.Enrich(fatal);

			Assert.AreEqual(
				"<color=#888888>verbose-probe</color>",
				verbose.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
			Assert.AreEqual(
				"<color=#AAAAAA>debug-probe</color>",
				debug.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
			Assert.AreEqual(
				"<color=#FF0000>fatal-probe</color>",
				fatal.GetMetadata<string>(LoggingConstants.METADATA_KEY_RICH_TEXT));
		}

		[Test]
		public void Enrich_LeavesPlainMessageUntouched()
		{
			var entry = new LogEntry
			{
				Severity = ESeverity.ERROR,
				LogType = ELogType.ERROR,
				Message = "enricher-probe-ECHO"
			};

			new UnityRichTextEnricher().Enrich(entry);

			Assert.AreEqual("enricher-probe-ECHO", entry.Message);
		}
	}
}
