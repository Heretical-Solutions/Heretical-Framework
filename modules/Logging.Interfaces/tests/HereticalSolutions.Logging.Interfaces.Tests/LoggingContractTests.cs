using System;

using HereticalSolutions.Logging;

using NUnit.Framework;

namespace HereticalSolutions.Logging.Interfaces.Tests
{
	[TestFixture]
	public class LoggingContractTests
	{
		[Test]
		public void LoggingSettingsDTO_Defaults_PreserveSourceContract()
		{
			var settings = new LoggingSettingsDTO();

			Assert.IsTrue(settings.Enabled);
			Assert.IsTrue(settings.AllowedByDefault);
			Assert.AreEqual(ESeverity.DEBUG, settings.DefaultMinimumSeverity);
			Assert.IsTrue(settings.TimestampUtc);
			Assert.IsFalse(settings.AddStackTraceToErrors);
			Assert.IsNotNull(settings.SourceOverrides);
			Assert.IsEmpty(settings.SourceOverrides);

			var source = new SourceSettingsDTO();
			Assert.IsTrue(source.Enabled);
			Assert.AreEqual(ESeverity.DEBUG, source.MinimumSeverity);
		}

		[Test]
		public void LoggingEnums_PreserveNumericValues()
		{
			Assert.AreEqual(0, (int)ESeverity.VERBOSE);
			Assert.AreEqual(1, (int)ESeverity.DEBUG);
			Assert.AreEqual(2, (int)ESeverity.INFO);
			Assert.AreEqual(3, (int)ESeverity.WARNING);
			Assert.AreEqual(4, (int)ESeverity.ERROR);
			Assert.AreEqual(5, (int)ESeverity.FATAL);

			Assert.AreEqual(0, (int)ELogType.LOG);
			Assert.AreEqual(1, (int)ELogType.WARNING);
			Assert.AreEqual(2, (int)ELogType.ERROR);
			Assert.AreEqual(3, (int)ELogType.EXCEPTION_FORMAT);
		}

		[Test]
		public void LoggingConstants_PreserveMetadataContract()
		{
			Assert.AreEqual("[*]", LoggingConstants.DEFAULT_RECURSION_PREVENTION_PREFIX);
			Assert.AreEqual("STACK_TRACE", LoggingConstants.METADATA_KEY_STACK_TRACE);
			Assert.AreEqual("UNITY_CONTEXT_OBJECT", LoggingConstants.METADATA_KEY_UNITY_CONTEXT_OBJECT);
			Assert.AreEqual("RICH_TEXT", LoggingConstants.METADATA_KEY_RICH_TEXT);
			Assert.AreEqual("RECURSION_PREVENTION", LoggingConstants.METADATA_KEY_RECURSION_PREVENTION);
			Assert.AreEqual("FROM_UNITY", LoggingConstants.METADATA_KEY_FROM_UNITY);
		}

		[Test]
		public void PublicPipelineContracts_AreInterfaces()
		{
			Assert.IsTrue(typeof(ILogger).IsInterface);
			Assert.IsTrue(typeof(ILoggerResolver).IsInterface);
			Assert.IsTrue(typeof(ILogStatement).IsInterface);
			Assert.IsTrue(typeof(ILogEntry).IsInterface);
			Assert.IsTrue(typeof(ILogPipeline).IsInterface);
			Assert.IsTrue(typeof(Builders.ILoggerBuilder).IsInterface);
			Assert.IsTrue(typeof(Builders.ILoggerBranchBuilder).IsInterface);
		}
	}
}
