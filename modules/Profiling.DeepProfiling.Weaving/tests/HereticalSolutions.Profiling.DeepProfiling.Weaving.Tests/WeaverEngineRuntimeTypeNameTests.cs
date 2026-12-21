using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Pins the D-3 owner-authorized edit to <see cref="WeaverEngine.RuntimeTypeName"/>:
	/// the constant must name the landed runtime type exactly, so the weaver's
	/// runtime-type guard resolves instead of silently skipping the module. The
	/// negative control proves the guard fires when the fixture genuinely lacks
	/// the reference, so the positive case is meaningful.
	/// </summary>
	[TestFixture]
	public class WeaverEngineRuntimeTypeNameTests
	{
		[Test]
		public void RuntimeTypeName_MatchesTheLandedRuntimeType()
		{
			Assert.That(
				WeaverEngine.RuntimeTypeName,
				Is.EqualTo("HereticalSolutions.Profiling.DeepProfiling.DeepProfileWeaverRuntime"));
			Assert.That(
				WeaverEngine.RuntimeTypeName,
				Is.EqualTo(typeof(DeepProfileWeaverRuntime).FullName));
		}

		[Test]
		public void Weave_ResolvesTheRuntimeType_WhenTheFixtureReferencesIt()
		{
			var (pe, _) = FixtureBuilder.BuildRoundTrip(
				FixtureBuilder.RoundTripAssemblyName, referenceRuntime: true);
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				FixtureBuilder.RoundTripAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			Assert.That(result.Changed, Is.True);
			Assert.That(result.WovenRanges, Is.EqualTo(14));
			Assert.That(
				diagnostics.Count(d => d.Severity != WeaverDiagnosticSeverity.Info),
				Is.EqualTo(0),
				"no skip warnings: " + string.Join("; ", diagnostics.Select(d => d.Message)));
		}

		[Test]
		public void Weave_SkipsWithADiagnostic_WhenTheFixtureDoesNotReferenceTheRuntimeType()
		{
			var (pe, _) = FixtureBuilder.BuildRoundTrip(
				FixtureBuilder.NoRefAssemblyName, referenceRuntime: false);
			var input = new AssemblyImage(pe);
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				FixtureBuilder.NoRefAssemblyName,
				input,
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			Assert.That(result.WovenRanges, Is.EqualTo(0));
			Assert.That(result.Changed, Is.False);
			Assert.That(result.Image, Is.SameAs(input));
			Assert.That(
				diagnostics.Any(d =>
					d.Severity == WeaverDiagnosticSeverity.Warning
					&& d.Message.Contains("does not reference")
					&& d.Message.Contains(WeaverEngine.RuntimeTypeName)),
				Is.True,
				"the skip warning must name the runtime type: " + string.Join("; ", diagnostics.Select(d => d.Message)));
		}
	}
}