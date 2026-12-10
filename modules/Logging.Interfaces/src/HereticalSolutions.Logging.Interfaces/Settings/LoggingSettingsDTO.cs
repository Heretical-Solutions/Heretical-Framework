using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Settings DTO that can be deserialized from an INI file or other config source.
	///
	/// INI format example:
	/// [Logging]
	/// Enabled=true
	/// AllowedByDefault=true
	/// DefaultMinimumSeverity=INFO
	/// TimestampUtc=true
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
	[Serializable]
	public class LoggingSettingsDTO
	{
		public bool Enabled = true;

		public bool AllowedByDefault = true;

		public ESeverity DefaultMinimumSeverity = ESeverity.DEBUG;

		public bool TimestampUtc = true;

		public bool AddStackTraceToErrors = false;

		/// <summary>
		/// Per-source-type overrides.
		/// Key is the full type name (including generic arity, e.g. "MyClass`1").
		/// </summary>
		public Dictionary<string, SourceSettingsDTO> SourceOverrides =
			new Dictionary<string, SourceSettingsDTO>();
	}

	[Serializable]
	public class SourceSettingsDTO
	{
		public bool Enabled = true;

		public ESeverity MinimumSeverity = ESeverity.DEBUG;
	}
}
