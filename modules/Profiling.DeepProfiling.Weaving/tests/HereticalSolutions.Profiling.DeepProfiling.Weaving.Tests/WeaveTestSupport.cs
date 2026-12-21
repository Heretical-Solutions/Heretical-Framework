using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;

using Mono.Cecil;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Shared weave-test support: the fixture reference paths and the weave
	/// configuration the round-trip harness uses.
	/// </summary>
	internal static class WeaveTestSupport
	{
		/// <summary>
		/// The runtime and contracts assemblies the fixtures reference, resolved
		/// from the test host's output directory.
		/// </summary>
		public static IReadOnlyList<string> ReferencePaths()
		{
			var directory = Path.GetDirectoryName(
				typeof(DeepProfileWeaverRuntime).Assembly.Location);

			return new List<string>
			{
				Path.Combine(directory, "HereticalSolutions.Profiling.DeepProfiling.dll"),
				Path.Combine(directory, "HereticalSolutions.Profiling.Interfaces.dll"),
			};
		}

		/// <summary>
		/// Weaves every fixture method regardless of size, with verbose skip
		/// diagnostics on.
		/// </summary>
		public static WeaverConfig RoundTripConfig()
		{
			return new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "*" },
				SkipTinyMethods = false,
				VerboseDiagnostics = true,
			};
		}
	}

	/// <summary>
	/// A resolver mirroring the engine's: real assemblies for the known fixture
	/// references, empty placeholders for anything else so immediate-mode reads
	/// of woven images never abort.
	/// </summary>
	internal sealed class PlaceholderAssemblyResolver : IAssemblyResolver
	{
		private readonly Dictionary<string, AssemblyDefinition> cache =
			new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);

		private readonly string searchDirectory;

		public PlaceholderAssemblyResolver(string searchDirectory)
		{
			this.searchDirectory = searchDirectory;
		}

		public AssemblyDefinition Resolve(AssemblyNameReference name)
		{
			return Resolve(name, new ReaderParameters());
		}

		public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
		{
			if (cache.TryGetValue(name.Name, out var cached))
				return cached;

			var candidate = Path.Combine(searchDirectory, name.Name + ".dll");
			if (File.Exists(candidate))
			{
				var assembly = AssemblyDefinition.ReadAssembly(candidate);
				cache[name.Name] = assembly;
				return assembly;
			}

			var placeholder = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(name.Name, name.Version ?? new Version(0, 0, 0, 0)),
				name.Name,
				ModuleKind.Dll);
			cache[name.Name] = placeholder;
			return placeholder;
		}

		public void Dispose()
		{
			foreach (var assembly in cache.Values)
			{
				try
				{
					assembly.Dispose();
				}
				catch
				{
					// Ignore disposal failures during teardown.
				}
			}

			cache.Clear();
		}
	}
}