using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Configuration for the deep-profiling IL weave. Shared by every host.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This type is deliberately free of engine-specific types so the same
	/// configuration drives the Unity <c>ILPostProcessor</c> and the MSBuild
	/// task. Persistence is a small hand-rolled JSON reader/writer, which keeps
	/// the portable assembly free of a JSON dependency.
	/// </para>
	/// </remarks>
	[Serializable]
	public sealed class WeaverConfig
	{
		/// <summary>
		/// Relative path of the settings file inside a Unity project. Non-Unity
		/// hosts point <c>weaver.json</c> at whatever path they prefer.
		/// </summary>
		public const string UnitySettingsRelativePath =
			"ProjectSettings/HereticalProfilingV2.Weaver.json";

		/// <summary>
		/// Master switch. When false no assembly is modified.
		/// </summary>
		public bool Enabled = false;

		/// <summary>
		/// When true (default), weaving is skipped while Unity is running tests.
		/// The weaver rewrites method bodies; wrapping test code in profiling
		/// scopes adds noise, slows the run, and can interact badly with code
		/// that asserts on exact IL shapes. Enable weaving for play/standalone
		/// builds and editor use, but leave this on so the Test Runner sees the
		/// original code.
		/// </summary>
		public bool SkipDuringTestRuns = true;

		/// <summary>
		/// Only assemblies whose name starts with one of these prefixes are
		/// considered. A single entry <c>"*"</c> means "all assemblies".
		/// </summary>
		public List<string> AssemblyPrefixes = new List<string> { "Assembly-CSharp" };

		/// <summary>
		/// Type name prefixes to skip, applied after the assembly filter.
		/// </summary>
		public List<string> ExcludedTypePrefixes = new List<string>
		{
			"Unity.",
			"System.",
			"Microsoft.",
			"JetBrains.",
			"nunit.",
		};

		/// <summary>
		/// Namespace prefixes to skip.
		/// </summary>
		public List<string> ExcludedNamespacePrefixes = new List<string>
		{
			"Unity.",
			"System.",
			"Microsoft.",
		};

		/// <summary>
		/// When true, methods smaller than <see cref="MinimumInstructionCount"/>
		/// are left alone.
		/// </summary>
		public bool SkipTinyMethods = true;

		/// <summary>
		/// Methods whose body has fewer IL instructions than this are skipped
		/// when <see cref="SkipTinyMethods"/> is enabled.
		/// </summary>
		public int MinimumInstructionCount = 8;

		/// <summary>
		/// Maximum method size, in IL instructions, the weaver will process.
		/// </summary>
		public int MaximumInstructionCount = 8000;

		/// <summary>
		/// When true, skipped methods are reported as diagnostics.
		/// </summary>
		public bool VerboseDiagnostics = false;

		/// <summary>
		/// When true, constructor bodies are woven.
		/// </summary>
		public bool IncludeConstructors = false;

		/// <summary>
		/// When true, property getters and setters are woven.
		/// </summary>
		public bool IncludePropertyAccessors = false;

		/// <summary>
		/// Whether an assembly with the given name should be processed.
		/// </summary>
		public bool ShouldProcessAssembly(
			string assemblyName)
		{
			if (!Enabled || string.IsNullOrEmpty(assemblyName))
				return false;

			if (AssemblyPrefixes == null || AssemblyPrefixes.Count == 0)
				return false;

			foreach (var prefix in AssemblyPrefixes)
			{
				if (prefix == "*")
					return true;

				if (assemblyName.StartsWith(prefix, StringComparison.Ordinal))
					return true;
			}

			return false;
		}

		/// <summary>
		/// Whether a type should be skipped based on its namespace and full name.
		/// </summary>
		public bool ShouldSkipType(
			string fullTypeName,
			string namespaceName)
		{
			if (!string.IsNullOrEmpty(fullTypeName)
				&& StartsWithAny(fullTypeName, ExcludedTypePrefixes))
			{
				return true;
			}

			if (!string.IsNullOrEmpty(namespaceName)
				&& StartsWithAny(namespaceName, ExcludedNamespacePrefixes))
			{
				return true;
			}

			return false;
		}

		private static bool StartsWithAny(
			string value,
			List<string> prefixes)
		{
			if (prefixes == null)
				return false;

			foreach (var prefix in prefixes)
			{
				if (!string.IsNullOrEmpty(prefix)
					&& value.StartsWith(prefix, StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		// -------------------------------------------------------------------
		// Minimal JSON persistence
		// -------------------------------------------------------------------

		/// <summary>
		/// Serializes to the shape Unity's JsonUtility produces, so the Unity
		/// settings page and this type stay interchangeable.
		/// </summary>
		public string Serialize()
		{
			var sb = new StringBuilder();

			sb.Append("{\n");
			sb.Append($"  \"Enabled\": {(Enabled ? "true" : "false")},\n");
			sb.Append($"  \"SkipDuringTestRuns\": {(SkipDuringTestRuns ? "true" : "false")},\n");
			sb.Append($"  \"AssemblyPrefixes\": {SerializeList(AssemblyPrefixes)},\n");
			sb.Append($"  \"ExcludedTypePrefixes\": {SerializeList(ExcludedTypePrefixes)},\n");
			sb.Append($"  \"ExcludedNamespacePrefixes\": {SerializeList(ExcludedNamespacePrefixes)},\n");
			sb.Append($"  \"SkipTinyMethods\": {(SkipTinyMethods ? "true" : "false")},\n");
			sb.Append($"  \"MinimumInstructionCount\": {MinimumInstructionCount},\n");
			sb.Append($"  \"MaximumInstructionCount\": {MaximumInstructionCount},\n");
			sb.Append($"  \"VerboseDiagnostics\": {(VerboseDiagnostics ? "true" : "false")},\n");
			sb.Append($"  \"IncludeConstructors\": {(IncludeConstructors ? "true" : "false")},\n");
			sb.Append($"  \"IncludePropertyAccessors\": {(IncludePropertyAccessors ? "true" : "false")}\n");
			sb.Append("}");

			return sb.ToString();
		}

		/// <summary>
		/// Writes the configuration to <see cref="UnitySettingsRelativePath"/>,
		/// resolved against the project root.
		/// </summary>
		public void Save()
		{
			string path = ResolveUnitySettingsPath();

			if (path == null)
			{
				throw new InvalidOperationException(
					"Could not locate the Unity project root. Save to an explicit path with SaveTo.");
			}

			SaveTo(path);
		}

		/// <summary>
		/// Writes the configuration to an explicit path.
		/// </summary>
		public void SaveTo(
			string path)
		{
			string fullPath = Path.GetFullPath(path);

			string directory = Path.GetDirectoryName(fullPath);

			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				Directory.CreateDirectory(directory);

			File.WriteAllText(fullPath, Serialize());
		}

		/// <summary>
		/// Reads the configuration from
		/// <see cref="UnitySettingsRelativePath"/>, returning defaults when it is
		/// missing or unreadable.
		/// </summary>
		/// <remarks>
		/// The path is resolved against the project root rather than the process
		/// working directory. Unity's IL post-processors run in a separate
		/// runner process whose working directory is not the project, so a plain
		/// <c>GetFullPath</c> would look in the wrong place and silently fall
		/// back to defaults, making the weaver appear to do nothing.
		/// </remarks>
		public static WeaverConfig Load()
		{
			string path = ResolveUnitySettingsPath();

			return path == null
				? new WeaverConfig()
				: LoadFrom(path);
		}

		/// <summary>
		/// Resolves <see cref="UnitySettingsRelativePath"/> against the project
		/// root, or returns <c>null</c> when the project root cannot be found.
		/// </summary>
		public static string ResolveUnitySettingsPath()
		{
			string root = FindProjectRoot();

			return root == null
				? null
				: Path.Combine(root, UnitySettingsRelativePath);
		}

		/// <summary>
		/// Walks up from the current directory and from the assembly location
		/// looking for a Unity project root, identified by an <c>Assets</c>
		/// folder beside a <c>ProjectSettings</c> folder.
		/// </summary>
		/// <remarks>
		/// Both starting points are tried because the two hosts run in different
		/// contexts: the Unity editor process starts somewhere inside the
		/// project, while the ILPP runner starts somewhere inside the editor
		/// installation.
		/// </remarks>
		public static string FindProjectRoot()
		{
			string fromCurrent = WalkUpForProjectRoot(
				Directory.GetCurrentDirectory());

			if (fromCurrent != null)
				return fromCurrent;

			try
			{
				string assemblyDirectory = Path.GetDirectoryName(
					typeof(WeaverConfig).Assembly.Location);

				if (!string.IsNullOrEmpty(assemblyDirectory))
					return WalkUpForProjectRoot(assemblyDirectory);
			}
			catch
			{
				// Assembly location can be unavailable in some hosting modes.
			}

			return null;
		}

		private static string WalkUpForProjectRoot(
			string start)
		{
			if (string.IsNullOrEmpty(start))
				return null;

			try
			{
				var directory = new DirectoryInfo(start);

				while (directory != null)
				{
					if (Directory.Exists(Path.Combine(directory.FullName, "Assets"))
						&& Directory.Exists(Path.Combine(directory.FullName, "ProjectSettings")))
					{
						return directory.FullName;
					}

					directory = directory.Parent;
				}
			}
			catch
			{
				// Fall through to null; the caller then uses defaults.
			}

			return null;
		}

		/// <summary>
		/// Reads the configuration from an explicit path, returning defaults when
		/// it is missing or unreadable.
		/// </summary>
		public static WeaverConfig LoadFrom(
			string path)
		{
			try
			{
				string fullPath = Path.GetFullPath(path);

				if (!File.Exists(fullPath))
					return new WeaverConfig();

				return Parse(File.ReadAllText(fullPath));
			}
			catch
			{
				return new WeaverConfig();
			}
		}

		/// <summary>
		/// Parses the configuration shape without a JSON dependency. Unknown keys
		/// are ignored and missing keys keep their defaults.
		/// </summary>
		public static WeaverConfig Parse(
			string json)
		{
			var config = new WeaverConfig();

			if (string.IsNullOrEmpty(json))
				return config;

			config.Enabled = ParseBool(json, "Enabled", config.Enabled);
			config.SkipDuringTestRuns = ParseBool(json, "SkipDuringTestRuns", config.SkipDuringTestRuns);
			config.SkipTinyMethods = ParseBool(json, "SkipTinyMethods", config.SkipTinyMethods);
			config.VerboseDiagnostics = ParseBool(json, "VerboseDiagnostics", config.VerboseDiagnostics);
			config.IncludeConstructors = ParseBool(json, "IncludeConstructors", config.IncludeConstructors);
			config.IncludePropertyAccessors = ParseBool(json, "IncludePropertyAccessors", config.IncludePropertyAccessors);

			config.MinimumInstructionCount = ParseInt(json, "MinimumInstructionCount", config.MinimumInstructionCount);
			config.MaximumInstructionCount = ParseInt(json, "MaximumInstructionCount", config.MaximumInstructionCount);

			config.AssemblyPrefixes = ParseList(json, "AssemblyPrefixes", config.AssemblyPrefixes);
			config.ExcludedTypePrefixes = ParseList(json, "ExcludedTypePrefixes", config.ExcludedTypePrefixes);
			config.ExcludedNamespacePrefixes = ParseList(json, "ExcludedNamespacePrefixes", config.ExcludedNamespacePrefixes);

			return config;
		}

		private static string SerializeList(
			List<string> values)
		{
			if (values == null || values.Count == 0)
				return "[]";

			var escaped = new List<string>(values.Count);

			foreach (var value in values)
				escaped.Add("\"" + Escape(value) + "\"");

			return "[ " + string.Join(", ", escaped) + " ]";
		}

		private static string Escape(
			string value)
		{
			if (string.IsNullOrEmpty(value))
				return string.Empty;

			return value
				.Replace("\\", "\\\\")
				.Replace("\"", "\\\"");
		}

		private static bool ParseBool(
			string json,
			string key,
			bool fallback)
		{
			string value = ExtractValue(json, key);

			if (value == null)
				return fallback;

			return value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
		}

		private static int ParseInt(
			string json,
			string key,
			int fallback)
		{
			string value = ExtractValue(json, key);

			if (value == null)
				return fallback;

			return int.TryParse(value.Trim(), out int parsed) ? parsed : fallback;
		}

		private static List<string> ParseList(
			string json,
			string key,
			List<string> fallback)
		{
			string value = ExtractValue(json, key);

			if (value == null)
				return fallback;

			value = value.Trim();

			int open = value.IndexOf('[');
			int close = value.LastIndexOf(']');

			if (open < 0 || close <= open)
				return fallback;

			string inner = value.Substring(open + 1, close - open - 1);

			var result = new List<string>();

			int index = 0;

			while (index < inner.Length)
			{
				int quoteStart = inner.IndexOf('"', index);

				if (quoteStart < 0)
					break;

				int quoteEnd = quoteStart + 1;

				while (quoteEnd < inner.Length)
				{
					if (inner[quoteEnd] == '\\')
					{
						quoteEnd += 2;
						continue;
					}

					if (inner[quoteEnd] == '"')
						break;

					quoteEnd++;
				}

				if (quoteEnd >= inner.Length)
					break;

				string raw = inner.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);

				result.Add(raw.Replace("\\\"", "\"").Replace("\\\\", "\\"));

				index = quoteEnd + 1;
			}

			// An explicitly empty array means "no entries", which is meaningful
			// for the exclusion lists.
			return result;
		}

		/// <summary>
		/// Returns the raw text of a top-level value for the given key.
		/// </summary>
		private static string ExtractValue(
			string json,
			string key)
		{
			string needle = "\"" + key + "\"";

			int keyIndex = json.IndexOf(needle, StringComparison.Ordinal);

			if (keyIndex < 0)
				return null;

			int colon = json.IndexOf(':', keyIndex + needle.Length);

			if (colon < 0)
				return null;

			int start = colon + 1;

			while (start < json.Length && char.IsWhiteSpace(json[start]))
				start++;

			if (start >= json.Length)
				return null;

			char open = json[start];

			if (open == '[')
			{
				int depth = 0;
				int i = start;

				while (i < json.Length)
				{
					if (json[i] == '[')
						depth++;
					else if (json[i] == ']')
					{
						depth--;

						if (depth == 0)
							return json.Substring(start, i - start + 1);
					}

					i++;
				}

				return null;
			}

			if (open == '"')
			{
				int i = start + 1;

				while (i < json.Length && json[i] != '"')
					i++;

				return json.Substring(start, i - start + 1);
			}

			// Number or boolean: read to the next delimiter.
			int end = start;

			while (end < json.Length
				&& json[end] != ','
				&& json[end] != '}'
				&& json[end] != '\n')
			{
				end++;
			}

			return json.Substring(start, end - start);
		}
	}
}
