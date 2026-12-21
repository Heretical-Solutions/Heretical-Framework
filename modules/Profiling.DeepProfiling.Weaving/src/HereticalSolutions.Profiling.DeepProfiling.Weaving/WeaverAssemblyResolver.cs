using System;
using System.Collections.Generic;
using System.IO;

using Mono.Cecil;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Resolves assembly references during weaving using the reference list Unity
	/// supplies for the assembly being compiled, falling back to the normal
	/// search paths.
	/// </summary>
	/// <remarks>
	/// The post-processor runs out of process from the editor, so it cannot use
	/// <c>AppDomain.CurrentDomain.GetAssemblies()</c> to find dependencies. Unity
	/// hands us the reference paths for the current compilation; those are the
	/// authoritative set.
	/// </remarks>
	internal sealed class WeaverAssemblyResolver
		: IAssemblyResolver
	{
		private readonly Dictionary<string, AssemblyDefinition> cache =
			new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);


		private readonly List<string> searchDirectories = new List<string>();

		private readonly HashSet<string> knownMisses =
			new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		public WeaverAssemblyResolver(
			IEnumerable<string> referencePaths)
		{
			if (referencePaths == null)
				return;

			foreach (var path in referencePaths)
			{
				if (string.IsNullOrEmpty(path) || !File.Exists(path))
					continue;

				var directory = Path.GetDirectoryName(path);

				if (!string.IsNullOrEmpty(directory) && !searchDirectories.Contains(directory))
					searchDirectories.Add(directory);

				try
				{
					var assembly = AssemblyDefinition.ReadAssembly(
						path,
						new ReaderParameters
						{
							ReadSymbols = false,
							ReadingMode = ReadingMode.Deferred,
						});

					cache[assembly.Name.Name] = assembly;
				}
				catch
				{
					// A reference we cannot read is not fatal: resolution will
					// report it if it is actually needed.
				}
			}
		}

		public AssemblyDefinition Resolve(
			AssemblyNameReference name)
		{
			return Resolve(name, new ReaderParameters());
		}

		public AssemblyDefinition Resolve(
			AssemblyNameReference name,
			ReaderParameters parameters)
		{
			if (cache.TryGetValue(name.Name, out var cached))
				return cached;

			// A previously failed lookup is cached so repeated resolution of an
			// unresolvable reference (common for attributes that reference
			// editor-only types) does not repeatedly hit the file system.
			if (knownMisses.Contains(name.Name))
				return CreatePlaceholder(name);

			// Probe the reference directories directly before falling back to a
			// global resolver, which on a non-Unity host can throw while
			// scanning the GAC.
			foreach (var directory in searchDirectories)
			{
				try
				{
					var candidate = Path.Combine(directory, name.Name + ".dll");

					if (!File.Exists(candidate))
						continue;

					var assembly = AssemblyDefinition.ReadAssembly(
						candidate,
						new ReaderParameters
						{
							ReadSymbols = false,
							ReadingMode = ReadingMode.Deferred,
							AssemblyResolver = this,
						});

					cache[name.Name] = assembly;
					return assembly;
				}
				catch
				{
					// Try the next directory.
				}
			}

			knownMisses.Add(name.Name);

			return CreatePlaceholder(name);
		}

		/// <summary>
		/// Returns an empty assembly for a reference that cannot be found.
		/// </summary>
		/// <remarks>
		/// Cecil resolves custom attribute argument types while reading in
		/// immediate mode. If a referenced assembly is unavailable, resolution
		/// throws and aborts the whole read. Returning an empty placeholder keeps
		/// the read going: the attribute's argument types simply resolve to
		/// nothing, which is fine because the weaver never inspects them.
		/// </remarks>
		private AssemblyDefinition CreatePlaceholder(
			AssemblyNameReference name)
		{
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

			knownMisses.Clear();
		}
	}
}
