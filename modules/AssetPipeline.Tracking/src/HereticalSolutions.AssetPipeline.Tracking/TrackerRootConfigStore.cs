using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Loads and saves the <c>.tracker-root</c> JSON config file that marks a
	/// scan root. When the marker file is missing or empty, a default config is
	/// created and written back.
	///
	/// <para>Serialization is <see cref="TrackingJson"/> (deterministic,
	/// strictly escaped); the schema carries a <c>version</c> field and
	/// loading rejects a schema newer than this build supports.</para>
	/// </summary>
	public sealed class TrackerRootConfigStore
	{
		/// <summary>Current on-disk schema version.</summary>
		public const int CurrentVersion = 1;

		/// <summary>Loads the config from the folder's marker file.</summary>
		/// <exception cref="TrackingMetadataFormatException">
		/// The marker file exists but is malformed.
		/// </exception>
		public bool TryLoad(string folderPath, out TrackerRootConfig config)
		{
			config = null;

			string markerPath = Path.Combine(folderPath, AssetTracker.MarkerFileName);

			if (!File.Exists(markerPath))
				return false;

			string json = File.ReadAllText(markerPath, Encoding.UTF8).Trim();

			if (json.Length == 0)
				return false;

			config = Parse(json, markerPath);

			return true;
		}

		/// <summary>Writes the config to the folder's marker file (deterministically).</summary>
		public void Save(string folderPath, TrackerRootConfig config)
		{
			string markerPath = Path.Combine(folderPath, AssetTracker.MarkerFileName);

			File.WriteAllText(markerPath, ToJson(config), Encoding.UTF8);
		}

		/// <summary>
		/// Creates a default config: name = folder name, VFS path = root-relative
		/// path when a project root is supplied (otherwise
		/// <see cref="AssetMetadata.DefaultVfsPath"/>), empty pattern lists,
		/// auto-track enabled.
		/// </summary>
		public TrackerRootConfig CreateDefault(string folderPath, string projectRootPath)
		{
			string normalizedFolder = AssetTracker.NormalizePath(folderPath);

			string vfsPath = AssetMetadata.DefaultVfsPath;

			if (!string.IsNullOrEmpty(projectRootPath))
			{
				string normalizedProject = AssetTracker.NormalizePath(projectRootPath);

				if (normalizedFolder.Length > normalizedProject.Length
					&& normalizedFolder.StartsWith(normalizedProject, StringComparison.OrdinalIgnoreCase)
					&& normalizedFolder[normalizedProject.Length] == '/')
				{
					vfsPath = normalizedFolder.Substring(normalizedProject.Length + 1);
				}
			}

			return new TrackerRootConfig(
				new DirectoryInfo(normalizedFolder).Name,
				vfsPath,
				new string[0],
				new string[0],
				true);
		}

		/// <summary>
		/// Loads the config, or creates a default and writes it back when the
		/// marker file is missing or empty.
		/// </summary>
		public TrackerRootConfig LoadOrCreate(string folderPath, string projectRootPath)
		{
			TrackerRootConfig config;

			if (TryLoad(folderPath, out config))
				return config;

			config = CreateDefault(folderPath, projectRootPath);

			Save(folderPath, config);

			return config;
		}

		// ------------------------------------------------------------------
		// Serialization
		// ------------------------------------------------------------------

		internal static string ToJson(TrackerRootConfig config)
		{
			var builder = new StringBuilder(160);

			builder.Append('{');

			TrackingJson.AppendEscaped(builder, "version");
			builder.Append(':');
			builder.Append(CurrentVersion);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "name");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, config.Name);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "vfsPath");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, config.VfsPath);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "ignorePatterns");
			builder.Append(':');
			AppendStringArray(builder, config.IgnorePatterns);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "includePatterns");
			builder.Append(':');
			AppendStringArray(builder, config.IncludePatterns);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "autoTrack");
			builder.Append(':');
			TrackingJson.AppendBool(builder, config.AutoTrack);

			builder.Append('}');

			return builder.ToString();
		}

		internal static TrackerRootConfig Parse(string json, string markerPath)
		{
			Dictionary<string, object> members;

			try
			{
				members = TrackingJson.ParseObject(json);
			}
			catch (FormatException exception)
			{
				throw new TrackingMetadataFormatException(markerPath, "invalid JSON: " + exception.Message, exception);
			}

			object versionValue;

			if (members.TryGetValue("version", out versionValue)
				&& versionValue is long
				&& (long)versionValue > CurrentVersion)
			{
				throw new TrackingMetadataFormatException(
					markerPath,
					"unsupported schema version " + versionValue + " (max supported: " + CurrentVersion + ")");
			}

			return new TrackerRootConfig(
				ReadString(members, "name", string.Empty, markerPath),
				ReadString(members, "vfsPath", AssetMetadata.DefaultVfsPath, markerPath),
				ReadStringArray(members, "ignorePatterns", markerPath),
				ReadStringArray(members, "includePatterns", markerPath),
				ReadBool(members, "autoTrack", true, markerPath));
		}

		private static void AppendStringArray(StringBuilder builder, IReadOnlyList<string> values)
		{
			builder.Append('[');

			for (int i = 0; i < values.Count; i++)
			{
				if (i > 0)
					builder.Append(',');

				TrackingJson.AppendEscaped(builder, values[i]);
			}

			builder.Append(']');
		}

		private static string ReadString(
			Dictionary<string, object> members,
			string name,
			string fallback,
			string markerPath)
		{
			object value;

			if (!members.TryGetValue(name, out value))
				return fallback;

			if (!(value is string))
				throw new TrackingMetadataFormatException(markerPath, "non-string member '" + name + "'");

			return (string)value;
		}

		private static bool ReadBool(
			Dictionary<string, object> members,
			string name,
			bool fallback,
			string markerPath)
		{
			object value;

			if (!members.TryGetValue(name, out value))
				return fallback;

			if (!(value is bool))
				throw new TrackingMetadataFormatException(markerPath, "non-boolean member '" + name + "'");

			return (bool)value;
		}

		private static string[] ReadStringArray(
			Dictionary<string, object> members,
			string name,
			string markerPath)
		{
			object value;

			if (!members.TryGetValue(name, out value))
				return new string[0];

			List<object> items = value as List<object>;

			if (items == null)
				throw new TrackingMetadataFormatException(markerPath, "non-array member '" + name + "'");

			string[] result = new string[items.Count];

			for (int i = 0; i < items.Count; i++)
			{
				if (!(items[i] is string))
					throw new TrackingMetadataFormatException(markerPath, "non-string element in '" + name + "'");

				result[i] = (string)items[i];
			}

			return result;
		}
	}
}
