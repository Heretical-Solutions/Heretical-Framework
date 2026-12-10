using System;
using System.IO;

using NUnit.Framework;

namespace HereticalSolutions.Logging.Tests
{
	[TestFixture]
	public class LoggingSettingsTests
	{
		[Test]
		public void IniParser_RoundTripsGlobalAndSourceSettings()
		{
			var settings = new LoggingSettingsDTO
			{
				Enabled = false,
				AllowedByDefault = false,
				DefaultMinimumSeverity = ESeverity.WARNING,
				TimestampUtc = false,
				AddStackTraceToErrors = true,
			};
			settings.SourceOverrides[typeof(LoggingSettingsTests).FullName] =
				new SourceSettingsDTO
				{
					Enabled = true,
					MinimumSeverity = ESeverity.ERROR,
				};

			string serialized = LoggingSettingsINIParser.SerializeToString(settings);
			var parsed = LoggingSettingsINIParser.ParseFromString(serialized);

			Assert.IsFalse(parsed.Enabled);
			Assert.IsFalse(parsed.AllowedByDefault);
			Assert.AreEqual(ESeverity.WARNING, parsed.DefaultMinimumSeverity);
			Assert.IsFalse(parsed.TimestampUtc);
			Assert.IsTrue(parsed.AddStackTraceToErrors);
			Assert.AreEqual(
				ESeverity.ERROR,
				parsed.SourceOverrides[typeof(LoggingSettingsTests).FullName].MinimumSeverity);
		}

		[Test]
		public void SettingsFilter_AppliesGlobalAndSourceRules()
		{
			var settings = new LoggingSettingsDTO
			{
				Enabled = true,
				AllowedByDefault = false,
				DefaultMinimumSeverity = ESeverity.INFO,
			};
			settings.SourceOverrides[typeof(LoggingSettingsTests).Name] =
				new SourceSettingsDTO { Enabled = true, MinimumSeverity = ESeverity.WARNING };
			settings.SourceOverrides[nameof(LogEntry)] =
				new SourceSettingsDTO { Enabled = false };
			var filter = new SettingsBasedFilter(settings);

			Assert.IsFalse(filter.ShouldLog(null, ESeverity.DEBUG));
			Assert.IsTrue(filter.ShouldLog(null, ESeverity.INFO));
			Assert.IsFalse(filter.ShouldLog(typeof(LoggingSettingsTests), ESeverity.INFO));
			Assert.IsTrue(filter.ShouldLog(typeof(LoggingSettingsTests), ESeverity.WARNING));
			Assert.IsFalse(filter.ShouldLog(typeof(LogEntry), ESeverity.FATAL));
			Assert.IsFalse(filter.ShouldLog(typeof(Logger), ESeverity.FATAL));
		}

		[Test]
		public void SettingsFilter_DisabledGlobally_RejectsEverything()
		{
			var filter = new SettingsBasedFilter(
				new LoggingSettingsDTO { Enabled = false });

			Assert.IsFalse(filter.ShouldLog(null, ESeverity.FATAL));
			Assert.IsFalse(filter.ShouldLog(typeof(LoggingSettingsTests), ESeverity.FATAL));
		}

		[Test]
		public void IniParser_MissingFileAndMalformedContent_UseDefaults()
		{
			string missing = Path.Combine(
				Path.GetTempPath(),
				$"heretical-logging-missing-{Guid.NewGuid():N}.ini");

			var missingSettings = LoggingSettingsINIParser.ParseFromFile(missing);
			var malformedSettings = LoggingSettingsINIParser.ParseFromString(
				"[Logging]\nDefaultMinimumSeverity=NOT_A_SEVERITY");

			Assert.IsTrue(missingSettings.Enabled);
			Assert.IsTrue(missingSettings.AllowedByDefault);
			Assert.AreEqual(ESeverity.DEBUG, malformedSettings.DefaultMinimumSeverity);
			Assert.IsEmpty(malformedSettings.SourceOverrides);
		}
	}
}
