using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Parses logging settings from an INI file format.
	///
	/// Expected format:
	///
	/// [Logging]
	/// Enabled=true
	/// AllowedByDefault=true
	/// DefaultMinimumSeverity=INFO
	/// TimestampUtc=true
	/// AddStackTraceToErrors=false
	///
	/// [Logging.Sources.MyNamespace.MyClass]
	/// Enabled=true
	/// MinimumSeverity=WARNING
	///
	/// [Logging.Sources.MyNamespace.NoisyClass]
	/// Enabled=false
	///
	/// [Logging.Sources.MyNamespace.GenericClass`1]
	/// Enabled=true
	/// MinimumSeverity=ERROR.
	/// </summary>
	public static class LoggingSettingsINIParser
	{
		private const string SECTION_LOGGING = "Logging";

		private const string SECTION_SOURCES_PREFIX = "Logging.Sources.";

		private const string KEY_ENABLED = "Enabled";

		private const string KEY_ALLOWED_BY_DEFAULT = "AllowedByDefault";

		private const string KEY_DEFAULT_MINIMUM_SEVERITY = "DefaultMinimumSeverity";

		private const string KEY_TIMESTAMP_UTC = "TimestampUtc";

		private const string KEY_ADD_STACK_TRACE_TO_ERRORS = "AddStackTraceToErrors";

		private const string KEY_MINIMUM_SEVERITY = "MinimumSeverity";

		/// <summary>
		/// Parses a LoggingSettingsDTO from an INI file at the given path.
		/// Returns a default DTO if the file doesn't exist or can't be parsed.
		/// Never throws.
		/// </summary>
		/// <returns></returns>
		public static LoggingSettingsDTO ParseFromFile(
			string filePath)
		{
			var dto = new LoggingSettingsDTO();

			try
			{
				if (!File.Exists(filePath))
				{
					return dto;
				}

				string content = File.ReadAllText(filePath);

				return ParseFromString(content);
			}
			catch
			{
				return dto;
			}
		}

		/// <summary>
		/// Parses a LoggingSettingsDTO from an INI-formatted string.
		/// Never throws.
		/// </summary>
		/// <returns></returns>
		public static LoggingSettingsDTO ParseFromString(
			string iniContent)
		{
			var dto = new LoggingSettingsDTO();

			if (string.IsNullOrEmpty(iniContent))
			{
				return dto;
			}

			try
			{
				var sections = ParseINISections(iniContent);

				// Parse [Logging] section
				if (sections.TryGetValue(
					SECTION_LOGGING,
					out var loggingSection))
				{
					if (TryGetBool(
						loggingSection,
						KEY_ENABLED,
						out var enabled))
					{
						dto.Enabled = enabled;
					}

					if (TryGetBool(
						loggingSection,
						KEY_ALLOWED_BY_DEFAULT,
						out var allowedByDefault))
					{
						dto.AllowedByDefault = allowedByDefault;
					}

					if (TryGetSeverity(
						loggingSection,
						KEY_DEFAULT_MINIMUM_SEVERITY,
						out var severity))
					{
						dto.DefaultMinimumSeverity = severity;
					}

					if (TryGetBool(
						loggingSection,
						KEY_TIMESTAMP_UTC,
						out var utc))
					{
						dto.TimestampUtc = utc;
					}

					if (TryGetBool(
						loggingSection,
						KEY_ADD_STACK_TRACE_TO_ERRORS,
						out var stackTrace))
					{
						dto.AddStackTraceToErrors = stackTrace;
					}
				}

				// Parse [Logging.Sources.*] sections
				foreach (var kvp in sections)
				{
					if (!kvp
						.Key
						.StartsWith(SECTION_SOURCES_PREFIX))
					{
						continue;
					}

					string sourceName = kvp.Key[
						SECTION_SOURCES_PREFIX.Length..];

					if (string.IsNullOrEmpty(sourceName))
					{
						continue;
					}

					var sourceSettings = new SourceSettingsDTO();

					if (TryGetBool(
						kvp.Value,
						KEY_ENABLED,
						out var sourceEnabled))
					{
						sourceSettings.Enabled = sourceEnabled;
					}

					if (TryGetSeverity(
						kvp.Value,
						KEY_MINIMUM_SEVERITY,
						out var sourceSeverity))
					{
						sourceSettings.MinimumSeverity = sourceSeverity;
					}

					dto.SourceOverrides[sourceName] = sourceSettings;
				}
			}
			catch
			{
				// Never throw — return what we have
			}

			return dto;
		}

		/// <summary>
		/// Serializes a LoggingSettingsDTO to INI format string.
		/// </summary>
		/// <returns></returns>
		public static string SerializeToString(
			LoggingSettingsDTO dto)
		{
			if (dto == null)
			{
				return string.Empty;
			}

			var writer = new StringWriter();

			writer.WriteLine(
				"[{0}]",
				SECTION_LOGGING);

			writer.WriteLine(
				"{0}={1}",
				KEY_ENABLED,
				dto
					.Enabled
					.ToString()
					.ToLower());

			writer.WriteLine(
				"{0}={1}",
				KEY_ALLOWED_BY_DEFAULT,
				dto
					.AllowedByDefault
					.ToString()
					.ToLower());

			writer.WriteLine(
				"{0}={1}",
				KEY_DEFAULT_MINIMUM_SEVERITY,
				dto
					.DefaultMinimumSeverity
					.ToString());

			writer.WriteLine(
				"{0}={1}",
				KEY_TIMESTAMP_UTC,
				dto
					.TimestampUtc
					.ToString()
					.ToLower());

			writer.WriteLine(
				"{0}={1}",
				KEY_ADD_STACK_TRACE_TO_ERRORS,
				dto
					.AddStackTraceToErrors
					.ToString()
					.ToLower());

			if (dto.SourceOverrides != null)
			{
				foreach (var kvp in dto.SourceOverrides)
				{
					writer.WriteLine();

					writer.WriteLine(
						"[{0}{1}]",
						SECTION_SOURCES_PREFIX,
						kvp.Key);

					writer.WriteLine(
						"{0}={1}",
						KEY_ENABLED,
						kvp
							.Value
							.Enabled
							.ToString()
							.ToLower());

					writer.WriteLine(
						"{0}={1}",
						KEY_MINIMUM_SEVERITY,
						kvp
							.Value
							.MinimumSeverity
							.ToString());
				}
			}

			return writer.ToString();
		}

		#region INI parsing helpers

		private static Dictionary<string, Dictionary<string, string>> ParseINISections(
			string content)
		{
			var sections = new Dictionary<string, Dictionary<string, string>>(
				StringComparer.OrdinalIgnoreCase);

			string currentSection = null;

			using (var reader = new StringReader(content))
			{
				string line;

				while ((line = reader.ReadLine()) != null)
				{
					line = line.Trim();

					// Skip empty lines and comments
					if (string.IsNullOrEmpty(line)
						|| line.StartsWith(";")
						|| line.StartsWith("#"))
					{
						continue;
					}

					// Section header
					if (line.StartsWith("[")
						&& line.EndsWith("]"))
					{
						currentSection = line[1..^1]
							.Trim();

						if (!sections.ContainsKey(currentSection))
						{
							sections[currentSection] = new Dictionary<string, string>(
								StringComparer.OrdinalIgnoreCase);
						}

						continue;
					}

					// Key=Value pair
					if (currentSection != null)
					{
						int equalsIndex = line.IndexOf('=');

						if (equalsIndex > 0)
						{
							string key = line[..equalsIndex]
								.Trim();

							string value = line[(equalsIndex + 1)..]
								.Trim();

							sections[currentSection][key] = value;
						}
					}
				}
			}

			return sections;
		}

		private static bool TryGetBool(
			Dictionary<string, string> section,
			string key,
			out bool value)
		{
			value = false;

			if (!section.TryGetValue(
				key,
				out var str))
			{
				return false;
			}

			return bool.TryParse(
				str,
				out value);
		}

		private static bool TryGetSeverity(
			Dictionary<string, string> section,
			string key,
			out ESeverity value)
		{
			value = ESeverity.DEBUG;

			if (!section.TryGetValue(
				key,
				out var str))
			{
				return false;
			}

			return Enum.TryParse(
				str,
				true,
				out value);
		}

		#endregion
	}
}
