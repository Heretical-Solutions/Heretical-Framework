using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;

using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Pdb;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Pins the Portable PDB handling: the engine's hardcoded
	/// <c>Mono.Cecil.Pdb.{PdbReader,Writer}Provider</c> pair reads and rewrites
	/// portable symbols (the .NET SDK default and what Unity 7 emits), and the
	/// original sequence points survive the weave at valid instruction offsets,
	/// so stepping and stack traces for the real body stay correct. The
	/// synthetic prologue anchor leads the sequence-point list in offset order
	/// and carries the original first line at the woven prologue's own offset:
	/// Cecil's portable-PDB writer encodes offsets as ascending deltas in list
	/// order, so an out-of-order point would encode a negative delta and
	/// re-read corrupt. A corrupt image proves the fail-safe: the original
	/// image is handed back with an Error diagnostic instead of breaking the
	/// host build.
	/// </summary>
	[TestFixture]
	public class WeaveSymbolsTests
	{
		[Test]
		public void PortablePdb_RoundTripsThroughTheEngine_WithSequencePointsPreserved()
		{
			var (pe, pdb) = FixtureBuilder.BuildSymbols();
			Assert.That(pdb, Is.Not.Null.And.Not.Empty);

			var diagnostics = new List<WeaverDiagnostic>();
			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				FixtureBuilder.SymbolsAssemblyName,
				new AssemblyImage(pe, pdb),
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			Assert.That(result.Changed, Is.True);
			Assert.That(result.WovenRanges, Is.EqualTo(3));
			Assert.That(result.Image.HasSymbols, Is.True);
			Assert.That(
				diagnostics.Count(d => d.Severity == WeaverDiagnosticSeverity.Error),
				Is.EqualTo(0),
				"the provider pair must not fail-safe: " + string.Join("; ", diagnostics.Select(d => d.Message)));

			// Re-read the woven image with symbols and verify the sequence points:
			// the originals survive and the woven prologue carries the first
			// original line (InjectDebugInformation).
			var directory = Path.GetDirectoryName(
				typeof(DeepProfileWeaverRuntime).Assembly.Location);
			using var resolver = new PlaceholderAssemblyResolver(directory);
			using var peStream = new MemoryStream(result.Image.PeData);
			using var pdbStream = new MemoryStream(result.Image.PdbData);
			using var woven = AssemblyDefinition.ReadAssembly(peStream, new ReaderParameters
			{
				ReadingMode = ReadingMode.Immediate,
				SymbolReaderProvider = new PdbReaderProvider(),
				SymbolStream = pdbStream,
				AssemblyResolver = resolver,
			});

			var type = woven.MainModule.GetType(
				FixtureBuilder.SymbolsAssemblyName + "." + FixtureBuilder.TargetTypeName);
			var returnInt = type.Methods.Single(m => m.Name == "ReturnInt");
			Assert.That(returnInt.DebugInformation.HasSequencePoints, Is.True);

			var prologue = returnInt.Body.Instructions[0];
			Assert.That(prologue.OpCode, Is.EqualTo(OpCodes.Ldstr));

			// Every sequence point — the originals and the synthetic prologue
			// anchor alike — maps to a real instruction offset, and the points
			// come back in ascending offset order: the writer's delta encoding
			// is only lossless for an offset-ordered list.
			Assert.That(
				returnInt.DebugInformation.SequencePoints.All(p => IsValidIlOffset(returnInt, p.Offset)),
				Is.True,
				"every sequence point must map to a real instruction offset, got: " +
				string.Join(", ", returnInt.DebugInformation.SequencePoints.Select(p => p.Offset.ToString())));
			Assert.That(
				returnInt.DebugInformation.SequencePoints.Select(p => p.Offset),
				Is.Ordered.Ascending);

			// The synthetic prologue anchor sits at the woven prologue's first
			// instruction and carries the original first line.
			var prologuePoint = returnInt.DebugInformation.SequencePoints
				.Single(p => p.Offset == prologue.Offset);
			Assert.That(prologuePoint.StartLine, Is.EqualTo(10));

			// The original body's line mapping (lines 10/11) survives the weave
			// at its real offsets — stepping/source mapping is intact.
			Assert.That(
				returnInt.DebugInformation.SequencePoints
					.Where(p => p.Offset != prologue.Offset)
					.Select(p => p.StartLine).OrderBy(l => l),
				Is.EquivalentTo(new[] { 10, 11 }));

			var voidSimple = type.Methods.Single(m => m.Name == "VoidSimple");
			Assert.That(voidSimple.DebugInformation.HasSequencePoints, Is.True);
			Assert.That(
				voidSimple.DebugInformation.SequencePoints.All(p => IsValidIlOffset(voidSimple, p.Offset)),
				Is.True,
				"every sequence point must map to a real instruction offset, got: " +
				string.Join(", ", voidSimple.DebugInformation.SequencePoints.Select(p => p.Offset.ToString())));
			Assert.That(
				voidSimple.DebugInformation.SequencePoints
					.Where(p => p.Offset != voidSimple.Body.Instructions[0].Offset)
					.Select(p => p.StartLine).OrderBy(l => l),
				Is.EquivalentTo(new[] { 20, 21 }));
		}

		private static bool IsValidIlOffset(MethodDefinition method, int offset)
		{
			return method.Body.Instructions.Any(i => i.Offset == offset);
		}

		[Test]
		public void SymbolBearingWovenAssembly_StillExecutes()
		{
			var (pe, pdb) = FixtureBuilder.BuildSymbols();
			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				FixtureBuilder.SymbolsAssemblyName,
				new AssemblyImage(pe, pdb),
				WeaveTestSupport.ReferencePaths(),
				new List<WeaverDiagnostic>());
			Assert.That(result.Changed, Is.True);

			var session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
			try
			{
				var woven = Assembly.Load(result.Image.PeData);
				var targets = woven.GetType(
					FixtureBuilder.SymbolsAssemblyName + "." + FixtureBuilder.TargetTypeName);
				Assert.That(targets.GetMethod("ReturnInt").Invoke(null, new object[] { 5 }), Is.EqualTo(11));
				Assert.That(session.CreatedMarkers.Count, Is.EqualTo(1));
				Assert.That(
					session.CreatedMarkers["WeaveSymbolsFixture.Targets.ReturnInt"].Scopes[0].DisposeCount,
					Is.EqualTo(1));
			}
			finally
			{
				DeepProfileWeaverRuntime.Shutdown();
			}
		}

		[Test]
		public void GarbageImage_FailsSafeWithAnErrorDiagnostic()
		{
			var input = new AssemblyImage(new byte[] { 1, 2, 3, 4 });
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				"WeaveGarbage",
				input,
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			Assert.That(result.WovenRanges, Is.EqualTo(0));
			Assert.That(result.Changed, Is.False);
			Assert.That(result.Image, Is.SameAs(input));
			Assert.That(
				diagnostics.Any(d =>
					d.Severity == WeaverDiagnosticSeverity.Error
					&& d.Message.Contains("[DeepProfileWeaver] Failed to weave WeaveGarbage")),
				Is.True,
				"the fail-safe must report an Error diagnostic: " + string.Join("; ", diagnostics.Select(d => d.Message)));
		}
	}
}