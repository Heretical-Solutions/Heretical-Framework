using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Editor-persisted AssetPipeline project settings (spec `05_` Q7),
	/// stored as JSON at <c>ProjectSettings/AssetPipelineSettings.json</c>.
	///
	/// <para><b>Q7 invariant (build deduplication is strictly opt-in):</b>
	/// <see cref="ExcludeTrackedSourcesFromBuilds"/> defaults to
	/// <see langword="false"/>. A missing, unreadable or corrupt settings file
	/// also resolves to <see langword="false"/> — nothing is ever excluded from
	/// a build unless the user explicitly turned the setting on and it
	/// round-tripped to disk.</para>
	///
	/// <para>Serialization is the hand-rolled <see cref="EditorJson"/> seam —
	/// see its TODO(PersistenceV3) comment. The file is forward-compatible:
	/// unknown members are ignored by the reader.</para>
	/// </summary>
	public sealed class AssetPipelineSettings
	{
		/// <summary>Current on-disk schema version.</summary>
		public const int CurrentVersion = 1;

		/// <summary>Settings file name inside the ProjectSettings folder.</summary>
		public const string FileName = "AssetPipelineSettings.json";

		/// <summary>
		/// When true, the build-deduplication build hook strips tracked
		/// source assets from player builds (their archive products are the
		/// runtime source of truth). Default <see langword="false"/> — strictly
		/// opt-in (spec `05_` Q7): a project may bake a VFS and never use it, so
		/// silently excluding sources would corrupt the build.
		/// </summary>
		public bool ExcludeTrackedSourcesFromBuilds;

		/// <summary>
		/// Derived-cache directory override. Empty = the host default
		/// (<c>Library/AssetPipeline/DerivedCache</c>).
		/// </summary>
		public string DerivedCacheDirectory = string.Empty;

		/// <summary>
		/// Bake output directory override. Empty = the host default
		/// (<c>&lt;project&gt;/BakedAssets</c>, deliberately OUTSIDE
		/// <c>Assets/</c> so baked archives are not Unity-imported).
		/// </summary>
		public string BakeOutputDirectory = string.Empty;

		/// <summary>Returns the settings file path for a ProjectSettings folder.</summary>
		public static string GetFilePath(string projectSettingsDirectory)
		{
			return Path.Combine(projectSettingsDirectory, FileName);
		}

		/// <summary>
		/// Loads the settings from a ProjectSettings folder. A missing, empty,
		/// unreadable or corrupt file yields defaults (the Q7 default-false
		/// invariant is therefore fail-safe); <paramref name="error"/> carries a
		/// human-readable note in the non-default cases.
		/// </summary>
		public static AssetPipelineSettings Load(string projectSettingsDirectory, out string error)
		{
			error = null;

			string filePath = GetFilePath(projectSettingsDirectory);

			if (!File.Exists(filePath))
				return new AssetPipelineSettings();

			string json;

			try
			{
				json = File.ReadAllText(filePath, Encoding.UTF8).Trim();
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				error = "Could not read settings file: " + exception.Message;

				return new AssetPipelineSettings();
			}

			if (json.Length == 0)
				return new AssetPipelineSettings();

			return FromJson(json, out error);
		}

		/// <summary>Loads the settings; corrupt files resolve to defaults.</summary>
		public static AssetPipelineSettings Load(string projectSettingsDirectory)
		{
			string error;

			return Load(projectSettingsDirectory, out error);
		}

		/// <summary>
		/// Parses settings from a JSON document. Malformed JSON, wrong member
		/// types, or a newer schema version yield defaults plus an
		/// <paramref name="error"/> note — never an exception.
		/// </summary>
		public static AssetPipelineSettings FromJson(string json, out string error)
		{
			error = null;

			Dictionary<string, object> members;

			try
			{
				members = EditorJson.ParseObject(json);
			}
			catch (FormatException exception)
			{
				error = "Malformed settings JSON: " + exception.Message;

				return new AssetPipelineSettings();
			}

			object versionValue;

			if (members.TryGetValue("version", out versionValue))
			{
				if (!(versionValue is long))
				{
					error = "Settings member 'version' is not an integer.";

					return new AssetPipelineSettings();
				}

				if ((long)versionValue > CurrentVersion)
				{
					error = "Unsupported settings version " + versionValue
						+ " (max supported: " + CurrentVersion + ").";

					return new AssetPipelineSettings();
				}
			}

			var result = new AssetPipelineSettings();

			if (!TryReadBool(members, "excludeTrackedSourcesFromBuilds", ref result.ExcludeTrackedSourcesFromBuilds, ref error)
				|| !TryReadString(members, "derivedCacheDirectory", ref result.DerivedCacheDirectory, ref error)
				|| !TryReadString(members, "bakeOutputDirectory", ref result.BakeOutputDirectory, ref error))
			{
				return new AssetPipelineSettings();
			}

			return result;
		}

		/// <summary>Serializes the settings to a deterministic JSON document.</summary>
		public string ToJson()
		{
			var members = new Dictionary<string, object>(StringComparer.Ordinal)
			{
				{ "version", (long)CurrentVersion },
				{ "excludeTrackedSourcesFromBuilds", ExcludeTrackedSourcesFromBuilds },
				{ "derivedCacheDirectory", DerivedCacheDirectory ?? string.Empty },
				{ "bakeOutputDirectory", BakeOutputDirectory ?? string.Empty },
			};

			var builder = new StringBuilder(160);

			EditorJson.AppendValue(builder, members);

			return builder.ToString();
		}

		/// <summary>
		/// Saves the settings into a ProjectSettings folder (creating the folder
		/// when missing). Written deterministically.
		/// </summary>
		public void Save(string projectSettingsDirectory)
		{
			Directory.CreateDirectory(projectSettingsDirectory);

			File.WriteAllText(
				GetFilePath(projectSettingsDirectory),
				ToJson(),
				new UTF8Encoding(false));
		}

		/// <summary>
		/// Loads the settings of the project the current process runs in (the
		/// working directory is the project root in the Unity editor).
		/// </summary>
		public static AssetPipelineSettings LoadForCurrentProject(out string error)
		{
			return Load(
				Path.Combine(Directory.GetCurrentDirectory(), "ProjectSettings"),
				out error);
		}

		/// <summary>Saves the settings for the current project.</summary>
		public void SaveForCurrentProject()
		{
			Save(Path.Combine(Directory.GetCurrentDirectory(), "ProjectSettings"));
		}

		private static bool TryReadBool(
			Dictionary<string, object> members,
			string name,
			ref bool field,
			ref string error)
		{
			object value;

			if (!members.TryGetValue(name, out value))
				return true;

			if (!(value is bool))
			{
				error = "Settings member '" + name + "' is not a boolean.";

				return false;
			}

			field = (bool)value;

			return true;
		}

		private static bool TryReadString(
			Dictionary<string, object> members,
			string name,
			ref string field,
			ref string error)
		{
			object value;

			if (!members.TryGetValue(name, out value))
				return true;

			if (!(value is string))
			{
				error = "Settings member '" + name + "' is not a string.";

				return false;
			}

			field = (string)value;

			return true;
		}
	}
}
