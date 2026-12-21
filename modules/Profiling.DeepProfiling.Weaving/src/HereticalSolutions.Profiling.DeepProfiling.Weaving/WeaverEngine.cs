using System;
using System.Collections.Generic;
using System.IO;

using Mono.Cecil;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Host-independent implementation of the deep-profiling IL weave.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This type contains all the rewriting logic and depends only on Mono.Cecil
	/// and the BCL. It is deliberately free of Unity types so the same engine can
	/// be driven by Unity's <c>ILPostProcessor</c> pipeline and by an MSBuild
	/// task in a plain .NET project.
	/// </para>
	/// <para>
	/// The hosts differ only in how they obtain the assembly image, how they
	/// receive diagnostics, and how they write the result back. Everything that
	/// understands IL lives here.
	/// </para>
	/// </remarks>
	public sealed class WeaverEngine
	{
		/// <summary>
		/// Full name of the runtime type the woven code calls into.
		/// </summary>
		public const string RuntimeTypeName =
			"HereticalSolutions.Profiling.DeepProfiling.DeepProfileWeaverRuntime";

		private readonly WeaverConfig config;

		/// <summary>
		/// Creates an engine with the given configuration.
		/// </summary>
		public WeaverEngine(
			WeaverConfig config)
		{
			this.config = config ?? throw new ArgumentNullException(nameof(config));
		}

		/// <summary>
		/// Whether the given assembly name should be processed under the current
		/// configuration. Hosts call this before doing any expensive work.
		/// </summary>
		public bool ShouldProcess(
			string assemblyName)
		{
			if (string.IsNullOrEmpty(assemblyName))
				return false;

			// The weaver's own assemblies must never be processed. The runtime
			// type usually lives in an application assembly, so it is excluded by
			// type in WeaveModule rather than here.
			if (assemblyName.StartsWith(
				"HereticalSolutions.Profiling",
				StringComparison.Ordinal))
			{
				return false;
			}

			return config.ShouldProcessAssembly(assemblyName);
		}

		/// <summary>
		/// Weaves the assembly image in <paramref name="input"/> and returns the
		/// rewritten image.
		/// </summary>
		/// <param name="assemblyName">Assembly name, used for filtering and logs.</param>
		/// <param name="input">The compiled assembly image.</param>
		/// <param name="referencePaths">
		/// Paths of the assemblies this one references. Used to resolve types
		/// while reading; unknown references are tolerated.
		/// </param>
		/// <param name="diagnostics">Receives warnings and errors.</param>
		/// <returns>The weaving result, including the rewritten image.</returns>
		public WeaverResult Weave(
			string assemblyName,
			AssemblyImage input,
			IReadOnlyList<string> referencePaths,
			ICollection<WeaverDiagnostic> diagnostics)
		{
			if (input == null)
				throw new ArgumentNullException(nameof(input));
			var localDiagnostics = diagnostics
				?? new List<WeaverDiagnostic>();

			var resolver = new WeaverAssemblyResolver(referencePaths);

			AssemblyDefinition assemblyDefinition = null;

			// The streams must stay open for the whole operation. Cecil does not
			// take ownership of the input stream, and parts of the module are
			// still read on demand even in immediate mode, so closing these early
			// faults with ObjectDisposedException while a body is being read.
			MemoryStream assemblyStream = null;
			MemoryStream symbolsStream = null;

			try
			{
				assemblyStream = new MemoryStream(input.PeData);

				if (input.HasSymbols)
					symbolsStream = new MemoryStream(input.PdbData);

				assemblyDefinition = AssemblyDefinition.ReadAssembly(
					assemblyStream,
					new ReaderParameters
					{
						ReadSymbols = symbolsStream != null,
						SymbolStream = symbolsStream,
						SymbolReaderProvider = symbolsStream != null
							? new Mono.Cecil.Pdb.PdbReaderProvider()
							: null,
						AssemblyResolver = resolver,
						ReadingMode = ReadingMode.Immediate,
						ReadWrite = false,
					});

				int wovenRanges = 0;

				foreach (var module in assemblyDefinition.Modules)
					wovenRanges += WeaveModule(module, localDiagnostics);

				if (wovenRanges == 0)
				{
					// Nothing changed, so the original image can be returned
					// untouched. This keeps the host's incremental build fast
					// and avoids rewriting an assembly for no reason.
					return new WeaverResult(input, 0);
				}

				using (var outputStream = new MemoryStream())
				{
					using (var outputSymbols = input.HasSymbols
						? new MemoryStream()
						: null)
					{
						assemblyDefinition.Write(
							outputStream,
							new WriterParameters
							{
								WriteSymbols = outputSymbols != null,
								SymbolStream = outputSymbols,
								SymbolWriterProvider = outputSymbols != null
									? new Mono.Cecil.Pdb.PdbWriterProvider()
									: null,
							});

						var result = new AssemblyImage(
							outputStream.ToArray(),
							outputSymbols?.ToArray());

						return new WeaverResult(result, wovenRanges);
					}
				}
			}
			catch (Exception ex)
			{
				localDiagnostics.Add(new WeaverDiagnostic(
					WeaverDiagnosticSeverity.Error,
					$"[DeepProfileWeaver] Failed to weave {assemblyName}: {ex}"));

				// A weaving failure must not break the build: hand back the
				// original image and let the caller decide what to do with the
			// diagnostic.
			return new WeaverResult(input, 0);
		}
		finally
		{
			assemblyDefinition?.Dispose();

			assemblyStream?.Dispose();
			symbolsStream?.Dispose();

			resolver.Dispose();
		}
	}

	private int WeaveModule(
			ModuleDefinition module,
			ICollection<WeaverDiagnostic> diagnostics)
		{
			var runtimeType = FindRuntimeType(module);

			if (runtimeType == null)
			{
				diagnostics.Add(new WeaverDiagnostic(
					WeaverDiagnosticSeverity.Warning,
					$"[DeepProfileWeaver] {module.Assembly.Name.Name} does not reference " +
					$"{RuntimeTypeName}; skipping."));

				return 0;
			}

			// Resolve the single-string Begin overload.
			var beginMethod = FindMethod(
				runtimeType,
				"Begin",
				m => m.IsStatic
					&& m.Parameters.Count == 1
					&& m.Parameters[0].ParameterType.FullName == "System.String");

			if (beginMethod == null)
			{
				diagnostics.Add(new WeaverDiagnostic(
					WeaverDiagnosticSeverity.Warning,
					$"[DeepProfileWeaver] Could not resolve Begin(string) on " +
					$"{RuntimeTypeName}; skipping {module.Assembly.Name.Name}."));

				return 0;
			}

			var scopeType = beginMethod.ReturnType;

			var scopeTypeDefinition = SafeResolve(scopeType);

			if (scopeTypeDefinition == null)
			{
				diagnostics.Add(new WeaverDiagnostic(
					WeaverDiagnosticSeverity.Warning,
					"[DeepProfileWeaver] Could not resolve the scope type; skipping."));

				return 0;
			}

			// Prefer DisposeScope(ref Scope) on the runtime: disposing by
			// reference keeps the scope struct off the evaluation stack, which
			// avoids an IL-level hazard described on TryWeaveMethod.
			var staticDispose = FindMethod(
				runtimeType,
				"DisposeScope",
				m => m.IsStatic
					&& m.Parameters.Count == 1
					&& m.Parameters[0].ParameterType is ByReferenceType);

			MethodReference disposeReference;

			if (staticDispose != null)
			{
				disposeReference = module.ImportReference(staticDispose);
			}
			else
			{
				var instanceDispose = FindMethod(
					scopeTypeDefinition,
					"Dispose",
					m => !m.IsStatic && m.Parameters.Count == 0);

				if (instanceDispose == null)
				{
					diagnostics.Add(new WeaverDiagnostic(
						WeaverDiagnosticSeverity.Warning,
						"[DeepProfileWeaver] Could not resolve a scope disposal method; skipping."));

					return 0;
				}

				disposeReference = module.ImportReference(instanceDispose);
			}

			bool disposeByReference = staticDispose != null;

			var scopeTypeReference = module.ImportReference(scopeTypeDefinition);
			var beginReference = module.ImportReference(beginMethod);

			int woven = 0;

			foreach (var type in TypeWalker.GetAllTypes(module))
			{
				// Never weave the profiling framework. Its own types call one
				// another on the instrumentation hot path, so instrumenting them
				// recurses until the stack overflows.
				if (IsFrameworkType(type.FullName, type.Namespace))
					continue;

				if (config.ShouldSkipType(type.FullName, type.Namespace))
					continue;

				foreach (var method in type.Methods)
				{
					if (!MethodFilter.IsWeavable(method, config))
					{
						if (config.VerboseDiagnostics)
						{
							string reason = MethodFilter.DescribeRejection(method, config);

							if (reason != null)
							{
								diagnostics.Add(new WeaverDiagnostic(
									WeaverDiagnosticSeverity.Info,
									$"[DeepProfileWeaver] Skipped {type.FullName}.{method.Name}: {reason}"));
							}
						}

						continue;
					}

					if (MethodWeaver.TryWeave(
						module,
						method,
						scopeTypeReference,
						beginReference,
						disposeReference,
						disposeByReference,
						config,
						diagnostics))
					{
						woven++;
					}
				}
			}

			return woven;
		}

		/// <summary>
		/// Whether a type belongs to the profiling framework itself and must
		/// never be instrumented.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Instrumenting the framework is catastrophic rather than merely
		/// wasteful. The runtime's own <c>Begin</c> would call itself until the
		/// stack overflows, and the session's <c>GetOrCreateMarker</c> would call
		/// <c>Begin</c> which calls <c>GetOrCreateMarker</c> again. Both paths are
		/// reached during normal operation, so the recursion is not an edge case.
		/// </para>
		/// <para>
		/// The whole <c>HereticalSolutions.Profiling</c> namespace is excluded
		/// rather than only the runtime type, because the framework spans several
		/// types that call one another on the same hot path.
		/// </para>
		/// </remarks>
		private static bool IsFrameworkType(
			string fullName,
			string namespaceName)
		{
			const string FrameworkNamespace = "HereticalSolutions.Profiling";

			if (!string.IsNullOrEmpty(namespaceName)
				&& (namespaceName == FrameworkNamespace
					|| namespaceName.StartsWith(FrameworkNamespace + ".", StringComparison.Ordinal)))
			{
				return true;
			}

			return !string.IsNullOrEmpty(fullName)
				&& fullName.StartsWith(FrameworkNamespace + ".", StringComparison.Ordinal);
		}

		private static MethodDefinition FindMethod(
			TypeDefinition type,
			string name,
			Func<MethodDefinition, bool> predicate)
		{
			foreach (var method in type.Methods)
			{
				if (method.Name != name)
					continue;

				if (predicate(method))
					return method;
			}

			return null;
		}

		private static TypeDefinition FindRuntimeType(
			ModuleDefinition module)
		{
			foreach (var typeReference in module.GetTypeReferences())
			{
				if (typeReference.FullName != RuntimeTypeName)
					continue;

				var resolved = SafeResolve(typeReference);

				if (resolved != null)
					return resolved;
			}

			// The runtime may be defined in the same module.
			return module.GetType(RuntimeTypeName);
		}

		private static TypeDefinition SafeResolve(
			TypeReference reference)
		{
			try
			{
				return reference.Resolve();
			}
			catch
			{
				return null;
			}
		}
	}
}
