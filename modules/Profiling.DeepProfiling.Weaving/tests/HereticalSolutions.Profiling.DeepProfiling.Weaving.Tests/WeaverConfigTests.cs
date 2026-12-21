using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Pins the weaving configuration contract: the defaults, the JsonUtility-shaped
	/// serialize/parse round-trip (including escaping and unknown keys), the
	/// assembly/type filters, and the documented D-015 exemption — the versioned
	/// Unity settings path kept verbatim so existing settings files resolve.
	/// </summary>
	[TestFixture]
	public class WeaverConfigTests
	{
		[Test]
		public void Defaults_MatchTheSourceContract()
		{
			var config = new WeaverConfig();

			Assert.That(config.Enabled, Is.False);
			Assert.That(config.SkipDuringTestRuns, Is.True);
			Assert.That(config.AssemblyPrefixes, Is.EquivalentTo(new[] { "Assembly-CSharp" }));
			Assert.That(config.ExcludedTypePrefixes, Is.EquivalentTo(new[] { "Unity.", "System.", "Microsoft.", "JetBrains.", "nunit." }));
			Assert.That(config.ExcludedNamespacePrefixes, Is.EquivalentTo(new[] { "Unity.", "System.", "Microsoft." }));
			Assert.That(config.SkipTinyMethods, Is.True);
			Assert.That(config.MinimumInstructionCount, Is.EqualTo(8));
			Assert.That(config.MaximumInstructionCount, Is.EqualTo(8000));
			Assert.That(config.VerboseDiagnostics, Is.False);
			Assert.That(config.IncludeConstructors, Is.False);
			Assert.That(config.IncludePropertyAccessors, Is.False);
		}

		[Test]
		public void UnitySettingsRelativePath_KeepsTheVersionedPathVerbatim()
		{
			// Documented D-015 exemption: this is a settings-file path, not a
			// namespace — the versioned name stays so existing Unity settings
			// files keep resolving. The worker-contract residue pattern does not
			// flag the embedded token (no word boundary before it), and the
			// exemption is recorded here regardless.
			Assert.That(
				WeaverConfig.UnitySettingsRelativePath,
				Is.EqualTo("ProjectSettings/HereticalProfilingV2.Weaver.json"));
		}

		[Test]
		public void SerializeParse_RoundTripsEveryField()
		{
			var config = new WeaverConfig
			{
				Enabled = true,
				SkipDuringTestRuns = false,
				AssemblyPrefixes = new List<string> { "Assembly-CSharp", "MyGame" },
				ExcludedTypePrefixes = new List<string> { "System." },
				ExcludedNamespacePrefixes = new List<string> { "Unity.", "Microsoft." },
				SkipTinyMethods = false,
				MinimumInstructionCount = 12,
				MaximumInstructionCount = 4000,
				VerboseDiagnostics = true,
				IncludeConstructors = true,
				IncludePropertyAccessors = true,
			};

			var parsed = WeaverConfig.Parse(config.Serialize());

			Assert.That(parsed.Enabled, Is.True);
			Assert.That(parsed.SkipDuringTestRuns, Is.False);
			Assert.That(parsed.AssemblyPrefixes, Is.EquivalentTo(new[] { "Assembly-CSharp", "MyGame" }));
			Assert.That(parsed.ExcludedTypePrefixes, Is.EquivalentTo(new[] { "System." }));
			Assert.That(parsed.ExcludedNamespacePrefixes, Is.EquivalentTo(new[] { "Unity.", "Microsoft." }));
			Assert.That(parsed.SkipTinyMethods, Is.False);
			Assert.That(parsed.MinimumInstructionCount, Is.EqualTo(12));
			Assert.That(parsed.MaximumInstructionCount, Is.EqualTo(4000));
			Assert.That(parsed.VerboseDiagnostics, Is.True);
			Assert.That(parsed.IncludeConstructors, Is.True);
			Assert.That(parsed.IncludePropertyAccessors, Is.True);
		}

		[Test]
		public void Parse_EmptyListsStayEmpty()
		{
			var config = new WeaverConfig
			{
				AssemblyPrefixes = new List<string>(),
				ExcludedTypePrefixes = new List<string>(),
				ExcludedNamespacePrefixes = new List<string>(),
			};

			var parsed = WeaverConfig.Parse(config.Serialize());

			Assert.That(parsed.AssemblyPrefixes, Is.Empty);
			Assert.That(parsed.ExcludedTypePrefixes, Is.Empty);
			Assert.That(parsed.ExcludedNamespacePrefixes, Is.Empty);
		}

		[Test]
		public void Parse_EscapesQuotesAndBackslashes()
		{
			var config = new WeaverConfig
			{
				AssemblyPrefixes = new List<string> { "with\"quote", "with\\backslash" },
			};

			var parsed = WeaverConfig.Parse(config.Serialize());

			Assert.That(parsed.AssemblyPrefixes, Is.EquivalentTo(new[] { "with\"quote", "with\\backslash" }));
		}

		[Test]
		public void Parse_KeepsDefaultsForMissingKeysAndIgnoresUnknownOnes()
		{
			var parsed = WeaverConfig.Parse("{ \"UnknownKey\": 42, \"Enabled\": true }");

			Assert.That(parsed.Enabled, Is.True);
			Assert.That(parsed.SkipDuringTestRuns, Is.True);
			Assert.That(parsed.SkipTinyMethods, Is.True);
			Assert.That(parsed.MinimumInstructionCount, Is.EqualTo(8));
			Assert.That(parsed.AssemblyPrefixes, Is.EquivalentTo(new[] { "Assembly-CSharp" }));

			Assert.That(WeaverConfig.Parse(null).Enabled, Is.False);
			Assert.That(WeaverConfig.Parse("").Enabled, Is.False);
		}

		[Test]
		public void SaveToLoadFrom_RoundTripsThroughAFile()
		{
			var path = Path.Combine(Path.GetTempPath(), "weaver-config-" + Guid.NewGuid().ToString("N") + ".json");
			try
			{
				var config = new WeaverConfig
				{
					Enabled = true,
					AssemblyPrefixes = new List<string> { "MyGame" },
					MinimumInstructionCount = 16,
				};
				config.SaveTo(path);

				var loaded = WeaverConfig.LoadFrom(path);
				Assert.That(loaded.Enabled, Is.True);
				Assert.That(loaded.AssemblyPrefixes, Is.EquivalentTo(new[] { "MyGame" }));
				Assert.That(loaded.MinimumInstructionCount, Is.EqualTo(16));

				Assert.That(WeaverConfig.LoadFrom(path + ".missing").Enabled, Is.False);
			}
			finally
			{
				if (File.Exists(path))
					File.Delete(path);
			}
		}

		[Test]
		public void ShouldProcessAssembly_FiltersByEnabledAndPrefixes()
		{
			var disabled = new WeaverConfig { Enabled = false };
			Assert.That(disabled.ShouldProcessAssembly("Assembly-CSharp"), Is.False);

			var config = new WeaverConfig { Enabled = true };
			Assert.That(config.ShouldProcessAssembly("Assembly-CSharp"), Is.True);
			Assert.That(config.ShouldProcessAssembly("MyGame"), Is.False);
			Assert.That(config.ShouldProcessAssembly(""), Is.False);
			Assert.That(config.ShouldProcessAssembly(null), Is.False);

			config.AssemblyPrefixes = new List<string> { "*" };
			Assert.That(config.ShouldProcessAssembly("Anything"), Is.True);

			config.AssemblyPrefixes = new List<string>();
			Assert.That(config.ShouldProcessAssembly("Anything"), Is.False);
		}

		[Test]
		public void ShouldSkipType_MatchesTypeAndNamespacePrefixes()
		{
			var config = new WeaverConfig();

			Assert.That(config.ShouldSkipType("System.Text.StringBuilder", "System.Text"), Is.True);
			Assert.That(config.ShouldSkipType("Unity.SceneManagement.SceneManager", "Unity.SceneManagement"), Is.True);
			Assert.That(config.ShouldSkipType("nunit.framework.Assert", "nunit.framework"), Is.True);
			Assert.That(config.ShouldSkipType("MyGame.Player", "MyGame"), Is.False);
			Assert.That(config.ShouldSkipType("", ""), Is.False);
			Assert.That(config.ShouldSkipType(null, null), Is.False);

			config.ExcludedTypePrefixes = new List<string>();
			config.ExcludedNamespacePrefixes = new List<string>();
			Assert.That(config.ShouldSkipType("System.Text.StringBuilder", "System.Text"), Is.False);

			config.ExcludedTypePrefixes = null;
			config.ExcludedNamespacePrefixes = null;
			Assert.That(config.ShouldSkipType("Anything", "Namespace"), Is.False);
		}

	}
}