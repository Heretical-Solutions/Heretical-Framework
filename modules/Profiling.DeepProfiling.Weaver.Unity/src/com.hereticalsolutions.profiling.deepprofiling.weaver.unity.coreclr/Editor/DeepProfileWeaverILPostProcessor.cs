using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Profiling.DeepProfiling.Weaving;

using Unity.CompilationPipeline.Common.Diagnostics;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver
{
	/// <summary>
	/// Unity host for the deep-profiling weave. All rewriting happens in
	/// <see cref="WeaverEngine"/>; this type only adapts Unity's
	/// <c>ILPostProcessor</c> contract to it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Keeping the host thin matters because the engine is also driven by an
	/// MSBuild task for non-Unity projects. Anything that understands IL belongs
	/// in the engine so both hosts behave identically.
	/// </para>
	/// <para>
	/// Configuration is read from
	/// <see cref="WeaverConfig.UnitySettingsRelativePath"/> because the
	/// post-processor runs out of process from the editor and cannot reference
	/// editor code. The settings page writes that file.
	/// </para>
	/// </remarks>
	public sealed class DeepProfileWeaverILPostProcessor
		: ILPostProcessor
	{
		/// <inheritdoc/>
		public override ILPostProcessor GetInstance()
		{
			return this;
		}

		/// <inheritdoc/>
		public override bool WillProcess(
			ICompiledAssembly compiledAssembly)
		{
			if (compiledAssembly == null || string.IsNullOrEmpty(compiledAssembly.Name))
				return false;

			// The engine applies the same exclusions; this early check avoids
			// reading the settings file for assemblies that are never woven.
			if (compiledAssembly.Name.StartsWith(
				"HereticalSolutions.Profiling.V2",
				StringComparison.Ordinal))
			{
				return false;
			}

			var config = WeaverConfig.Load();

			// Test builds define UNITY_INCLUDE_TESTS. Weaving test code wraps
			// every test method in a profiling range, which adds noise, slows
			// the run, and can interact with code that asserts on exact IL
			// shapes. The default is to skip weaving entirely during test runs
			// so the Test Runner sees the original, untouched code.
			if (config.SkipDuringTestRuns
				&& compiledAssembly.Defines != null
				&& compiledAssembly.Defines.Any(d => d == "UNITY_INCLUDE_TESTS"))
			{
				return false;
			}

			return config.ShouldProcessAssembly(compiledAssembly.Name);
		}

		/// <inheritdoc/>
		public override ILPostProcessResult Process(
			ICompiledAssembly compiledAssembly)
		{
			var config = WeaverConfig.Load();

			var diagnostics = new List<DiagnosticMessage>();

			var engine = new WeaverEngine(config);

			var engineDiagnostics = new List<WeaverDiagnostic>();

			var input = new AssemblyImage(
				compiledAssembly.InMemoryAssembly.PeData,
				compiledAssembly.InMemoryAssembly.PdbData);

			var result = engine.Weave(
				compiledAssembly.Name,
				input,
				compiledAssembly.References,
				engineDiagnostics);

			TranslateDiagnostics(engineDiagnostics, diagnostics);

			if (!result.Changed)
			{
				// Say why nothing happened, once per assembly, so a misconfigured
				// prefix or an unreadable settings file does not present as
				// "the weaver silently does nothing".
				diagnostics.Add(new DiagnosticMessage
				{
					DiagnosticType = DiagnosticType.Warning,
					MessageData =
						$"[DeepProfileWeaver] {compiledAssembly.Name}: no methods were woven. " +
						$"Settings file: {WeaverConfig.ResolveUnitySettingsPath() ?? "<project root not found>"}. " +
						$"Nothing matched the configured assembly prefixes, or every " +
						$"candidate was excluded.",
				});

				// Return the original image so nothing is rewritten needlessly.
				return new ILPostProcessResult(
					new InMemoryAssembly(input.PeData, input.PdbData),
					diagnostics);
			}

			diagnostics.Add(new DiagnosticMessage
			{
				DiagnosticType = DiagnosticType.Warning,
				MessageData =
					$"[DeepProfileWeaver] {compiledAssembly.Name}: " +
					$"{result.WovenRanges} method ranges woven.",
			});

			return new ILPostProcessResult(
				new InMemoryAssembly(
					result.Image.PeData,
					result.Image.PdbData),
				diagnostics);
		}

		private static void TranslateDiagnostics(
			List<WeaverDiagnostic> source,
			List<DiagnosticMessage> destination)
		{
			foreach (var diagnostic in source)
			{
				destination.Add(new DiagnosticMessage
				{
					DiagnosticType = Convert(diagnostic.Severity),
					MessageData = diagnostic.Message,
				});
			}
		}

		private static DiagnosticType Convert(
			WeaverDiagnosticSeverity severity)
		{
			// Unity's DiagnosticType only distinguishes Error from Warning, so
			// informational messages are reported as warnings. That is why the
			// engine keeps its own severity enum: other hosts can surface info
			// without it being escalated.
			switch (severity)
			{
				case WeaverDiagnosticSeverity.Error:
					return DiagnosticType.Error;

				default:
					return DiagnosticType.Warning;
			}
		}
	}
}
