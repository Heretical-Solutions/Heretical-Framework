using System.Collections.Generic;

using HereticalSolutions.Logging.Factories;

using NUnit.Framework;

using UnityEngine;

namespace HereticalSolutions.Logging.Unity.Tests
{
	[TestFixture]
	public sealed class LoggerFactoryUnityTests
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
		public void BuildStaticLogger_ReturnsLoggerFromVendoredCoreAssembly()
		{
			ILogger logger = LoggerFactoryUnity.BuildStaticLogger();

			Assert.IsNotNull(logger);
			Assert.AreEqual(
				"HereticalSolutions.Logging",
				logger.GetType().Assembly.GetName().Name);
		}

		[Test]
		public void BuildStaticLogger_LogMessage_RoutesThroughUnityDebugLogSink()
		{
			ILogger logger = LoggerFactoryUnity.BuildStaticLogger();

			logger.Log("factory-probe-ECHO");

			CapturedLog match = captured.Find(
				c => c.Message != null && c.Message.Contains("factory-probe-ECHO"));

			Assert.IsNotNull(match);
			Assert.AreEqual(LogType.Log, match.LogType);
		}

		[Test]
		public void BuildDefaultUnityLoggerGeneric_ReturnsLogger()
		{
			ILogger logger = LoggerFactoryUnity.BuildDefaultUnityLogger<LoggerFactoryUnityTests>();

			Assert.IsNotNull(logger);
			Assert.AreEqual(
				"HereticalSolutions.Logging",
				logger.GetType().Assembly.GetName().Name);
		}
	}
}
