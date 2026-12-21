using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.Profiling.DeepProfiling.Weaving;

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild
{
	/// <summary>
	/// MSBuild task that weaves profiling ranges into an already compiled
	/// assembly.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Unlike Unity, which rewrites the assembly in memory before it is written,
	/// a plain .NET build has already produced a file by the time a task can run.
	/// This task therefore reads the assembly, rewrites it, and writes it back to
	/// the same path. Running it from <c>AfterCompile</c>-style targets keeps the
	/// output valid for the rest of the build.
	/// </para>
	/// <para>
	/// The companion targets file ships in the package's buildTransitive/
	/// folder and is imported automatically by a PackageReference; set
	/// <c>DeepProfileWeaverEnabled</c> to true in the consuming project to
	/// weave its output assembly.
	/// </para>
	/// </remarks>
	public sealed class DeepProfileWeaverTask
		: Task
	{
		/// <summary>
		/// The assembly to weave.
		/// </summary>
		[Required]
		public ITaskItem Assembly { get; set; }

		/// <summary>
		/// Path to the PDB alongside the assembly, when symbols were emitted.
		/// </summary>
		public ITaskItem Symbols { get; set; }

		/// <summary>
		/// Paths of the assemblies the target references. Used to resolve types
		/// while reading.
		/// </summary>
		public ITaskItem[] References { get; set; }

		/// <summary>
		/// Path to the weaver configuration file.
		/// </summary>
		/// <remarks>
		/// When omitted the task probes, in order: the directory containing
		/// <see cref="Assembly"/>, then <see cref="ProjectDirectory"/>. Searching
		/// the project directory as well matters because a developer naturally
		/// puts <c>weaver.json</c> next to the project file, while the assembly
		/// lives under <c>bin/</c>.
		/// </remarks>
		public string ConfigPath { get; set; }

		/// <summary>
		/// The project directory, used as a fallback location for
		/// <c>weaver.json</c>. The targets file passes <c>$(MSBuildProjectDirectory)</c>.
		/// </summary>
		public string ProjectDirectory { get; set; }

		/// <summary>
		/// Overrides <see cref="WeaverConfig.Enabled"/> when set, so a build can
		/// turn weaving on for a configuration without editing the JSON.
		/// </summary>
		/// <remarks>
		/// MSBuild cannot bind <c>bool?</c> parameters, so presence is tracked
		/// with a companion flag rather than a nullable.
		/// </remarks>
		public bool Enabled { get; set; }

		/// <summary>
		/// Whether <see cref="Enabled"/> should be applied to the configuration.
		/// </summary>
		public bool OverrideEnabled { get; set; }

		/// <summary>
		/// Overrides <see cref="WeaverConfig.VerboseDiagnostics"/> when
		/// <see cref="OverrideVerbose"/> is set.
		/// </summary>
		public bool Verbose { get; set; }

		/// <summary>
		/// Whether <see cref="Verbose"/> should be applied to the configuration.
		/// </summary>
		public bool OverrideVerbose { get; set; }

		/// <summary>
		/// When true, the woven assembly replaces the input in place.
		/// </summary>
		public bool InPlace { get; set; } = true;

		/// <summary>
		/// Output path used when <see cref="InPlace"/> is false.
		/// </summary>
		public string OutputPath { get; set; }

		/// <summary>
		/// How many method ranges were woven. Available as an output so a build
		/// can report it.
		/// </summary>
		[Output]
		public int WovenRanges { get; private set; }

		public override bool Execute()
		{
			if (Assembly == null || string.IsNullOrEmpty(Assembly.ItemSpec))
			{
				Log.LogError("[DeepProfileWeaver] No assembly was provided.");

				return false;
			}

			string assemblyPath = Path.GetFullPath(Assembly.ItemSpec);

			if (!File.Exists(assemblyPath))
			{
				Log.LogError($"[DeepProfileWeaver] Assembly not found: {assemblyPath}");

				return false;
			}

			var config = ResolveConfig(assemblyPath);

			var engine = new WeaverEngine(config);

			string assemblyName = Path.GetFileNameWithoutExtension(assemblyPath);

			if (!engine.ShouldProcess(assemblyName))
			{
				Log.LogMessage(
					MessageImportance.Low,
					$"[DeepProfileWeaver] {assemblyName} is not selected for weaving.");

				return true;
			}

			try
			{
				var input = new AssemblyImage(
					File.ReadAllBytes(assemblyPath),
					ReadSymbols());

				var diagnostics = new List<WeaverDiagnostic>();

				var result = engine.Weave(
					assemblyName,
					input,
					CollectReferences(),
					diagnostics);

				ReportDiagnostics(diagnostics);

				if (!result.Changed)
				{
					Log.LogMessage(
						MessageImportance.Low,
						$"[DeepProfileWeaver] {assemblyName}: no methods matched.");

					WovenRanges = 0;

					return !Log.HasLoggedErrors;
				}

				WriteResult(assemblyPath, result);

				WovenRanges = result.WovenRanges;

				Log.LogMessage(
					MessageImportance.Normal,
					$"[DeepProfileWeaver] {assemblyName}: {WovenRanges} method ranges woven.");

				return !Log.HasLoggedErrors;
			}
			catch (Exception ex)
			{
				Log.LogError($"[DeepProfileWeaver] Failed on {assemblyPath}: {ex}");

				return false;
			}
		}

		private WeaverConfig ResolveConfig(
			string assemblyPath)
		{
			WeaverConfig config;

			string usedPath = null;

			if (!string.IsNullOrEmpty(ConfigPath) && File.Exists(ConfigPath))
			{
				config = WeaverConfig.LoadFrom(ConfigPath);
				usedPath = ConfigPath;
			}
			else
			{
				// Probe the assembly directory first, then the project directory,
				// so a co-located weaver.json works either way.
				var candidates = new List<string>();

				string assemblyDirectory = Path.GetDirectoryName(
					Path.GetFullPath(assemblyPath));

				if (!string.IsNullOrEmpty(assemblyDirectory))
					candidates.Add(Path.Combine(assemblyDirectory, "weaver.json"));

				if (!string.IsNullOrEmpty(ProjectDirectory))
					candidates.Add(Path.Combine(ProjectDirectory, "weaver.json"));

				config = null;

				foreach (var candidate in candidates)
				{
					if (!File.Exists(candidate))
						continue;

					config = WeaverConfig.LoadFrom(candidate);
					usedPath = candidate;

					break;
				}

				if (config == null)
				{
					config = new WeaverConfig();

					Log.LogMessage(
						MessageImportance.Low,
						"[DeepProfileWeaver] No weaver.json found; using default settings.");
				}
			}

			if (usedPath != null)
			{
				Log.LogMessage(
					MessageImportance.Low,
					$"[DeepProfileWeaver] Configuration: {usedPath}");
			}

			// Explicit task parameters win over the file, so a build can enable
			// weaving per configuration.
			if (OverrideEnabled)
				config.Enabled = Enabled;

			if (OverrideVerbose)
				config.VerboseDiagnostics = Verbose;

			// A non-Unity project has no reason to default to Assembly-CSharp.
			if (config.AssemblyPrefixes == null
				|| config.AssemblyPrefixes.Count == 0
				|| (config.AssemblyPrefixes.Count == 1
					&& config.AssemblyPrefixes[0] == "Assembly-CSharp"))
			{
				string name = Path.GetFileNameWithoutExtension(
					Assembly?.ItemSpec ?? string.Empty);

				if (!string.IsNullOrEmpty(name))
					config.AssemblyPrefixes = new List<string> { name };
			}

			return config;
		}

		private byte[] ReadSymbols()
		{
			string symbolsPath = null;

			if (Symbols != null && !string.IsNullOrEmpty(Symbols.ItemSpec))
				symbolsPath = Path.GetFullPath(Symbols.ItemSpec);
			else if (!string.IsNullOrEmpty(Assembly?.ItemSpec))
			{
				// Look for a sibling PDB when none was passed explicitly.
				string candidate = Path.ChangeExtension(
					Path.GetFullPath(Assembly.ItemSpec),
					".pdb");

				if (File.Exists(candidate))
					symbolsPath = candidate;
			}

			if (symbolsPath == null || !File.Exists(symbolsPath))
				return null;

			try
			{
				return File.ReadAllBytes(symbolsPath);
			}
			catch
			{
				return null;
			}
		}

		private IReadOnlyList<string> CollectReferences()
		{
			var paths = new List<string>();

			if (References != null)
			{
				foreach (var reference in References)
				{
					if (reference != null && !string.IsNullOrEmpty(reference.ItemSpec))
						paths.Add(reference.ItemSpec);
				}
			}

			return paths;
		}

		private void WriteResult(
			string assemblyPath,
			WeaverResult result)
		{
			if (InPlace)
			{
				// Write through a temporary file so a failed write cannot leave a
				// half-written assembly behind.
				string temporary = assemblyPath + ".woven";

				File.WriteAllBytes(temporary, result.Image.PeData);

				if (result.Image.HasSymbols)
				{
					string pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");

					File.WriteAllBytes(pdbPath, result.Image.PdbData);
				}

				File.Copy(temporary, assemblyPath, overwrite: true);
				File.Delete(temporary);

				return;
			}

			if (string.IsNullOrEmpty(OutputPath))
			{
				Log.LogError(
					"[DeepProfileWeaver] InPlace is false but no OutputPath was provided.");

				return;
			}

			string destination = Path.GetFullPath(OutputPath);

			Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? ".");

			File.WriteAllBytes(destination, result.Image.PeData);

			if (result.Image.HasSymbols)
			{
				File.WriteAllBytes(
					Path.ChangeExtension(destination, ".pdb"),
					result.Image.PdbData);
			}
		}

		private void ReportDiagnostics(
			List<WeaverDiagnostic> diagnostics)
		{
			foreach (var diagnostic in diagnostics)
			{
				switch (diagnostic.Severity)
				{
					case WeaverDiagnosticSeverity.Error:
						Log.LogError(diagnostic.Message);
						break;

					case WeaverDiagnosticSeverity.Warning:
						Log.LogWarning(diagnostic.Message);
						break;

					default:
						Log.LogMessage(
							MessageImportance.Low,
							diagnostic.Message);
						break;
				}
			}
		}
	}
}
