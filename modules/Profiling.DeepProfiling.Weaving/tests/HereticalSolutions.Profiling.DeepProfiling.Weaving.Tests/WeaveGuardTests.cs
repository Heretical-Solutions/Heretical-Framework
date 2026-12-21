using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Profiling.DeepProfiling;

using Mono.Cecil;
using Mono.Cecil.Cil;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Pins the weaver's guards: the already-woven detection that keeps
	/// incremental rebuilds from nesting ranges, independent handling of
	/// byte-identical method bodies (Cecil may deduplicate them to a shared RVA),
	/// the size gates with their verbose skip reasons, and the opt-in
	/// constructor/accessor inclusion (a static constructor is never weavable).
	/// </summary>
	[TestFixture]
	public class WeaveGuardTests
	{
		private static int CountBeginCalls(ModuleDefinition module, string typeName, string methodName)
		{
			var type = module.GetType(typeName);
			var method = type.Methods.Single(m => m.Name == methodName);
			return method.Body.Instructions.Count(i =>
				i.OpCode == OpCodes.Call
				&& i.Operand is MethodReference reference
				&& reference.Name == "Begin"
				&& reference.DeclaringType?.FullName == WeaverEngine.RuntimeTypeName);
		}

		private static AssemblyDefinition ReadWoven(byte[] pe)
		{
			// The stream and resolver must outlive lazy immediate-mode body reads
			// (the engine's Weave carries the same constraint); test-process
			// lifetime makes disposal unnecessary.
			var directory = Path.GetDirectoryName(
				typeof(DeepProfileWeaverRuntime).Assembly.Location);
			var resolver = new PlaceholderAssemblyResolver(directory);
			var stream = new MemoryStream(pe);
			return AssemblyDefinition.ReadAssembly(stream, new ReaderParameters
			{
				ReadingMode = ReadingMode.Immediate,
				AssemblyResolver = resolver,
			});
		}

		[Test]
		public void AlreadyWovenAssemblyIsNotRewoven()
		{
			var (pe, _) = FixtureBuilder.BuildRoundTrip(
				FixtureBuilder.RoundTripAssemblyName, referenceRuntime: true);
			var engine = new WeaverEngine(WeaveTestSupport.RoundTripConfig());

			var pass1 = engine.Weave(
				FixtureBuilder.RoundTripAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());
			Assert.That(pass1.WovenRanges, Is.EqualTo(14));

			var pass2Input = new AssemblyImage(pass1.Image.PeData);
			var pass2 = engine.Weave(
				FixtureBuilder.RoundTripAssemblyName,
				pass2Input,
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());

			// The IsAlreadyWoven guard (which keys off the D-3-edited
			// RuntimeTypeName) rejects every method on the second pass, so the
			// original image comes back untouched.
			Assert.That(pass2.WovenRanges, Is.EqualTo(0));
			Assert.That(pass2.Changed, Is.False);
			Assert.That(pass2.Image, Is.SameAs(pass2Input));

			// The woven image carries exactly one Begin call per method — no
			// nesting from the first pass.
			var wovenAssembly = ReadWoven(pass1.Image.PeData);
			var module = wovenAssembly.MainModule;
			foreach (var method in module.GetType(FixtureBuilder.RoundTripAssemblyName + "." + FixtureBuilder.TargetTypeName).Methods)
			{
				Assert.That(
					CountBeginCalls(module, FixtureBuilder.RoundTripAssemblyName + "." + FixtureBuilder.TargetTypeName, method.Name),
					Is.EqualTo(1),
					"method " + method.Name);
			}
		}

		[Test]
		public void IdenticalMethodBodies_AreWovenIndependentlyAndGuardedOnReweave()
		{
			var pe = FixtureBuilder.BuildDedup();
			var engine = new WeaverEngine(WeaveTestSupport.RoundTripConfig());

			var pass1 = engine.Weave(
				FixtureBuilder.DedupAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());
			Assert.That(pass1.WovenRanges, Is.EqualTo(3));

			// Both twins woven, each with its own marker name baked in — the
			// shared-RVA deduplication does not cross-contaminate them.
			var wovenAssembly = ReadWoven(pass1.Image.PeData);
			var module = wovenAssembly.MainModule;
			var type = module.GetType(FixtureBuilder.DedupAssemblyName + "." + FixtureBuilder.TargetTypeName);
			foreach (var twin in new[] { "IdenticalTwinA", "IdenticalTwinB" })
			{
				var method = type.Methods.Single(m => m.Name == twin);
				var names = method.Body.Instructions
					.Where(i => i.OpCode == OpCodes.Ldstr)
					.Select(i => (string)i.Operand)
					.ToList();
				Assert.That(names, Has.Some.EqualTo(FixtureBuilder.DedupAssemblyName + ".Targets." + twin));
				Assert.That(CountBeginCalls(module, FixtureBuilder.DedupAssemblyName + "." + FixtureBuilder.TargetTypeName, twin), Is.EqualTo(1));
			}

			// Execution: both twins run and report through their own markers.
			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
			try
			{
				var woven = Assembly.Load(pass1.Image.PeData);
				var targets = woven.GetType(FixtureBuilder.DedupAssemblyName + "." + FixtureBuilder.TargetTypeName);
				Assert.That(targets.GetMethod("IdenticalTwinA").Invoke(null, null), Is.EqualTo(3));
				Assert.That(targets.GetMethod("IdenticalTwinB").Invoke(null, null), Is.EqualTo(3));
				Assert.That(session.CreatedMarkers.Count, Is.EqualTo(2));
				Assert.That(session.CreatedMarkers["WeaveDedupFixture.Targets.IdenticalTwinA"].Scopes[0].DisposeCount, Is.EqualTo(1));
				Assert.That(session.CreatedMarkers["WeaveDedupFixture.Targets.IdenticalTwinB"].Scopes[0].DisposeCount, Is.EqualTo(1));
			}
			finally
			{
				DeepProfileWeaverRuntime.Shutdown();
			}

			var pass2 = engine.Weave(
				FixtureBuilder.DedupAssemblyName,
				new AssemblyImage(pass1.Image.PeData),
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());
			Assert.That(pass2.WovenRanges, Is.EqualTo(0));
			Assert.That(pass2.Changed, Is.False);
		}

		[Test]
		public void TinyMethods_AreSkippedByDefault_AndReportedWhenVerbose()
		{
			var pe = FixtureBuilder.BuildAccessors();
			var config = new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "*" },
				VerboseDiagnostics = true,
			};
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(config).Weave(
				FixtureBuilder.AccessorsAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			// Default gates: Tiny and TouchRuntime (2 instructions each) too
			// small, constructor and accessors excluded, .cctor never — only
			// Normal (10 instructions) weaves.
			Assert.That(result.WovenRanges, Is.EqualTo(1));
			Assert.That(
				diagnostics.Any(d => d.Severity == WeaverDiagnosticSeverity.Info && d.Message.Contains("too small")),
				Is.True);
			Assert.That(
				diagnostics.Any(d => d.Severity == WeaverDiagnosticSeverity.Info && d.Message.Contains("constructor excluded")),
				Is.True);
			Assert.That(
				diagnostics.Any(d => d.Severity == WeaverDiagnosticSeverity.Info && d.Message.Contains("accessor excluded")),
				Is.True);
		}

		[Test]
		public void SizeGate_MaximumInstructionCountSkipsLargerBodies()
		{
			var pe = FixtureBuilder.BuildAccessors();
			var config = new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "*" },
				SkipTinyMethods = false,
				MaximumInstructionCount = 5,
				VerboseDiagnostics = true,
			};
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(config).Weave(
				FixtureBuilder.AccessorsAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			// Normal (10 instructions) exceeds the gate; Tiny and TouchRuntime
			// (2 instructions each) weave with the tiny gate off; constructor
			// and accessor members stay excluded; .cctor never.
			Assert.That(result.WovenRanges, Is.EqualTo(2));
			Assert.That(
				diagnostics.Any(d => d.Severity == WeaverDiagnosticSeverity.Info && d.Message.Contains("too large")),
				Is.True);
		}

		[Test]
		public void ConstructorsAndAccessors_AreOptIn_AndStaticConstructorNeverWeaves()
		{
			var pe = FixtureBuilder.BuildAccessors();
			var engine = new WeaverEngine(new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "*" },
				SkipTinyMethods = false,
				IncludeConstructors = true,
				IncludePropertyAccessors = true,
				VerboseDiagnostics = true,
			});

			var result = engine.Weave(
				FixtureBuilder.AccessorsAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());

			// .ctor + get_Value + set_Value + Tiny + Normal + TouchRuntime weave;
			// .cctor never, even with constructors included.
			Assert.That(result.WovenRanges, Is.EqualTo(6));

			var wovenAssembly = ReadWoven(result.Image.PeData);
			var module = wovenAssembly.MainModule;
			var type = module.GetType(FixtureBuilder.AccessorsAssemblyName + "." + FixtureBuilder.TargetTypeName);
			var staticConstructor = type.Methods.Single(m => m.Name == ".cctor");
			Assert.That(
				staticConstructor.Body.Instructions.Any(i =>
					i.OpCode == OpCodes.Call
					&& i.Operand is MethodReference reference
					&& reference.Name == "Begin"),
				Is.False,
				"the static constructor must never be woven");
		}
	}
}