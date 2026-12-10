using System;
using System.Collections.Generic;

using HereticalSolutions.Logging.Factories;

using NUnit.Framework;

using UnityEngine;
using UnityEngine.TestTools;

namespace HereticalSolutions.Logging.Unity.Tests
{
	[TestFixture]
	public sealed class UnityDebugLogSinkTests
	{
		private sealed class CapturedLog
		{
			public string Message;

			public LogType LogType;
		}

		private List<CapturedLog> captured;

		private Application.LogCallback onLogReceived;

		[SetUp]
		public void SetUp()
		{
			captured = new List<CapturedLog>();

			onLogReceived = (message, stackTrace, logType) =>
			{
				captured.Add(new CapturedLog
				{
					Message = message,
					LogType = logType
				});
			};

			Application.logMessageReceived += onLogReceived;
		}

		[TearDown]
		public void TearDown()
		{
			Application.logMessageReceived -= onLogReceived;
		}

		[Test]
		public void BuildUnityDebugLogSink_ReturnsSinkFromAdapterAssembly()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			Assert.IsNotNull(sink);
			Assert.AreEqual(
				"Heretical.Logging.Unity.CoreCLR",
				sink.GetType().Assembly.GetName().Name);
		}

		[Test]
		public void Sink_ImplementsILogSinkFromVendoredInterfacesAssembly()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			Assert.IsInstanceOf<ILogSink>(sink);
			Assert.AreEqual(
				"HereticalSolutions.Logging.Interfaces",
				typeof(ILogSink).Assembly.GetName().Name);
		}

		[Test]
		public void Emit_LogEntry_WritesPlainMessageToUnityConsole()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			var entry = new LogEntry
			{
				Severity = ESeverity.INFO,
				LogType = ELogType.LOG,
				Message = "sink-probe-ALPHA"
			};

			sink.Emit(entry);

			CapturedLog match = captured.Find(
				c => c.Message != null && c.Message.Contains("sink-probe-ALPHA"));

			Assert.IsNotNull(match);
			Assert.AreEqual(LogType.Log, match.LogType);
		}

		[Test]
		public void Emit_WarningEntry_RoutesToUnityLogWarning()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			var entry = new LogEntry
			{
				Severity = ESeverity.WARNING,
				LogType = ELogType.WARNING,
				Message = "sink-probe-BRAVO"
			};

			sink.Emit(entry);

			CapturedLog match = captured.Find(
				c => c.Message != null && c.Message.Contains("sink-probe-BRAVO"));

			Assert.IsNotNull(match);
			Assert.AreEqual(LogType.Warning, match.LogType);
		}

		[Test]
		public void Emit_ErrorEntry_RoutesToUnityLogError()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			var entry = new LogEntry
			{
				Severity = ESeverity.ERROR,
				LogType = ELogType.ERROR,
				Message = "sink-probe-CHARLIE"
			};

			LogAssert.Expect(LogType.Error, "sink-probe-CHARLIE");

			sink.Emit(entry);

			CapturedLog match = captured.Find(
				c => c.Message != null && c.Message.Contains("sink-probe-CHARLIE"));

			Assert.IsNotNull(match);
			Assert.AreEqual(LogType.Error, match.LogType);
		}

		[Test]
		public void Emit_EntryOriginatingFromUnity_IsSkippedToPreventLoops()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			var entry = new LogEntry
			{
				Severity = ESeverity.INFO,
				LogType = ELogType.LOG,
				Message = "sink-probe-DELTA"
			};

			entry.AddMetadata(LoggingConstants.METADATA_KEY_FROM_UNITY, true);

			sink.Emit(entry);

			bool capturedProbe = captured.Exists(
				c => c.Message != null && c.Message.Contains("sink-probe-DELTA"));

			Assert.IsFalse(capturedProbe);
		}

		[Test]
		public void Emit_EntryWithRichTextMetadata_PrefersRichTextVariant()
		{
			UnityDebugLogSink sink = LoggerFactoryUnity.BuildUnityDebugLogSink();

			var entry = new LogEntry
			{
				Severity = ESeverity.ERROR,
				LogType = ELogType.ERROR,
				Message = "sink-probe-plain-ECHO"
			};

			entry.AddMetadata(
				LoggingConstants.METADATA_KEY_RICH_TEXT,
				"<color=#FF4444>sink-probe-rich-ECHO</color>");

			LogAssert.Expect(
				LogType.Error,
				"<color=#FF4444>sink-probe-rich-ECHO</color>");

			sink.Emit(entry);

			CapturedLog match = captured.Find(
				c => c.Message != null && c.Message.Contains("sink-probe-rich-ECHO"));

			Assert.IsNotNull(match);
			Assert.IsFalse(match.Message.Contains("sink-probe-plain-ECHO"));
		}
	}
}
