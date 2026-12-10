using System;
using System.Collections.Generic;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Filter driven by LoggingSettingsDTO.
	/// Checks global Enabled flag, per-source Enabled, and per-source MinimumSeverity.
	/// Supports generic type names (e.g. "MyClass`1").
	/// This is the main filter for INI-based configuration.
	/// </summary>
	public class SettingsBasedFilter
		: ILogFilter
	{
		private readonly LoggingSettingsDTO settings;

		private readonly Dictionary<Type, SourceSettingsDTO> resolvedCache;

		/// <summary>
		/// Initializes a new instance of the <see cref="SettingsBasedFilter"/> class.
		/// </summary>
		/// <param name="settings"></param>
		public SettingsBasedFilter(
			LoggingSettingsDTO settings)
		{
			this.settings = settings ?? new LoggingSettingsDTO();

			resolvedCache = new Dictionary<Type, SourceSettingsDTO>();
		}

		#region ILogFilter

		public bool ShouldLog(
			Type sourceType,
			ESeverity severity)
		{
			if (!settings.Enabled)
			{
				return false;
			}

			if (sourceType == null)
			{
				// No source specified — use global defaults
				return severity >= settings.DefaultMinimumSeverity;
			}

			var sourceSettings = ResolveSourceSettings(sourceType);

			if (sourceSettings != null)
			{
				if (!sourceSettings.Enabled)
				{
					return false;
				}

				return severity >= sourceSettings.MinimumSeverity;
			}

			// No per-source override — use global defaults
			if (!settings.AllowedByDefault)
			{
				return false;
			}

			return severity >= settings.DefaultMinimumSeverity;
		}

		public bool ShouldEmit(
			ILogEntry entry)
		{
			return true;
		}

		#endregion

		private SourceSettingsDTO ResolveSourceSettings(
			Type sourceType)
		{
			if (resolvedCache.TryGetValue(
				sourceType,
				out var cached))
			{
				return cached;
			}

			SourceSettingsDTO result = null;

			// Try full name first (includes namespace and generic arity)
			string fullName = sourceType.FullName;

			if (fullName != null
				&& settings
					.SourceOverrides
					.TryGetValue(
						fullName,
						out var fullNameMatch))
			{
				result = fullNameMatch;
			}

			// Try short name (just class name with generic arity)
			if (result == null)
			{
				string name = sourceType.Name;

				if (settings
					.SourceOverrides
					.TryGetValue(
						name,
						out var nameMatch))
				{
					result = nameMatch;
				}
			}

			// Try base types
			if (result == null)
			{
				Type baseType = sourceType.BaseType;

				while (baseType != null
					&& baseType != typeof(object))
				{
					string baseName = baseType.FullName;

					if (baseName != null
						&& settings
							.SourceOverrides
							.TryGetValue(
								baseName,
								out var baseMatch))
					{
						result = baseMatch;

						break;
					}

					baseType = baseType.BaseType;
				}
			}

			resolvedCache[sourceType] = result;

			return result;
		}
	}
}
