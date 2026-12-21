using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Pins the D-3 owner-authorized broadening of the weaver's self-exclusion
	/// prefix: every <c>HereticalSolutions.Profiling*</c> assembly is never
	/// processed (the engine and its runtime are excluded by name), while any
	/// other assembly defers to the host configuration. The earlier,
	/// version-suffixed exclusion is subsumed by the broadened one.
	/// </summary>
	[TestFixture]
	public class WeaverEngineSelfExclusionTests
	{
		private static WeaverEngine WildcardEngine()
		{
			return new WeaverEngine(new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "*" },
			});
		}

		[Test]
		public void ExcludesEveryProfilingAssembly_EvenWithWildcardPrefixes()
		{
			var engine = WildcardEngine();

			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling"), Is.False);
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.Interfaces"), Is.False);
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.DeepProfiling"), Is.False);
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.DeepProfiling.Weaving"), Is.False);

			// The broadened prefix also covers assemblies the earlier,
			// version-suffixed exclusion would have processed — any name under
			// HereticalSolutions.Profiling is excluded, so that retired prefix
			// shape is subsumed rather than special-cased.
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.Backends.Tracy"), Is.False);
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.Benchmarks"), Is.False);
			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.SomeRetired.Satellite"), Is.False);
		}

		[Test]
		public void ProcessesNonProfilingAssembliesThroughTheConfig()
		{
			var engine = WildcardEngine();

			Assert.That(engine.ShouldProcess("Assembly-CSharp"), Is.True);
			Assert.That(engine.ShouldProcess("MyGame"), Is.True);

			var prefixEngine = new WeaverEngine(new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "MyGame" },
			});
			Assert.That(prefixEngine.ShouldProcess("MyGame"), Is.True);
			Assert.That(prefixEngine.ShouldProcess("Other"), Is.False);
		}

		[Test]
		public void SelfExclusionWinsOverAPrefixThatWouldIncludeIt()
		{
			var engine = new WeaverEngine(new WeaverConfig
			{
				Enabled = true,
				AssemblyPrefixes = new List<string> { "HereticalSolutions.Profiling" },
			});

			Assert.That(engine.ShouldProcess("HereticalSolutions.Profiling.DeepProfiling"), Is.False);
		}

		[Test]
		public void DisabledOrEmptyAssemblyNamesAreRejected()
		{
			var disabled = new WeaverEngine(new WeaverConfig { Enabled = false });
			Assert.That(disabled.ShouldProcess("Assembly-CSharp"), Is.False);

			var engine = WildcardEngine();
			Assert.That(engine.ShouldProcess(""), Is.False);
			Assert.That(engine.ShouldProcess(null), Is.False);
		}
	}
}