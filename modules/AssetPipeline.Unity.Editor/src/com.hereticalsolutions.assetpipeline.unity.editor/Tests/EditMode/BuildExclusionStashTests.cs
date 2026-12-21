using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Unity.Editor.Tests
{
	/// <summary>
	/// Stage 9 EditMode tests: the build-exclusion stash (the enforcing half of
	/// Q7) — move out, persist the move list, restore. Idempotency and the
	/// never-half-stashed failure model are the invariants.
	/// </summary>
	[TestFixture]
	public class BuildExclusionStashTests
	{
		private string tempDir;

		private string projectRoot;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3stash-" + Guid.NewGuid().ToString("N"));

			projectRoot = Path.Combine(tempDir, "project");

			Directory.CreateDirectory(Path.Combine(projectRoot, "Assets", "Content", "Resources"));
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void Apply_MovesFileMetaAndAssetmeta_WritesManifest()
		{
			string source = WriteAsset("Assets/Content/Resources/config.txt", "data");

			BuildExclusionStash.Apply(projectRoot, new[] { "Assets/Content/Resources/config.txt" });

			Assert.IsFalse(File.Exists(source), "the source must leave Assets/");
			Assert.IsFalse(File.Exists(source + ".meta"));
			Assert.IsFalse(File.Exists(source + ".assetmeta"));
			Assert.IsTrue(BuildExclusionStash.HasPendingExclusions(projectRoot),
				"the move list must be persisted for restore / crash recovery");
		}

		[Test]
		public void Restore_ReturnsEverything_RemovesManifest()
		{
			string source = WriteAsset("Assets/Content/Resources/config.txt", "data");

			BuildExclusionStash.Apply(projectRoot, new[] { "Assets/Content/Resources/config.txt" });

			int restored = BuildExclusionStash.Restore(projectRoot);

			Assert.AreEqual(3, restored, "file + .meta + .assetmeta");
			Assert.IsTrue(File.Exists(source));
			Assert.IsTrue(File.Exists(source + ".meta"));
			Assert.IsTrue(File.Exists(source + ".assetmeta"));
			Assert.AreEqual("data", File.ReadAllText(source));
			Assert.IsFalse(BuildExclusionStash.HasPendingExclusions(projectRoot));
		}

		[Test]
		public void Restore_WithoutManifest_IsNoOp()
		{
			int restored = BuildExclusionStash.Restore(projectRoot);

			Assert.AreEqual(0, restored);
		}

		[Test]
		public void Apply_TwiceWithoutRestore_Throws()
		{
			WriteAsset("Assets/Content/Resources/config.txt", "data");

			BuildExclusionStash.Apply(projectRoot, new[] { "Assets/Content/Resources/config.txt" });

			Assert.Throws<InvalidOperationException>(
				() => BuildExclusionStash.Apply(projectRoot, new[] { "Assets/Content/Resources/config.txt" }),
				"a stale stash means a crashed build — refuse to stack exclusions");

			BuildExclusionStash.Restore(projectRoot);
		}

		[Test]
		public void Apply_PartialFailure_RestoresAndThrows()
		{
			string good = WriteAsset("Assets/Content/Resources/good.txt", "good");

			// The second path does not exist — the move must fail mid-apply.
			Assert.Throws<FileNotFoundException>(
				() => BuildExclusionStash.Apply(
					projectRoot,
					new[] { "Assets/Content/Resources/good.txt", "Assets/Content/Resources/missing.txt" }));

			Assert.IsTrue(File.Exists(good),
				"the already-moved file must be restored — never a half-stashed state");
			Assert.IsFalse(BuildExclusionStash.HasPendingExclusions(projectRoot),
				"no manifest may survive a failed apply");
		}

		[Test]
		public void Restore_ToleratesFileRecreatedInPlace()
		{
			string source = WriteAsset("Assets/Content/Resources/config.txt", "data");

			BuildExclusionStash.Apply(projectRoot, new[] { "Assets/Content/Resources/config.txt" });

			// A build step recreated the file in place; restore must win.
			File.WriteAllText(source, "recreated during build");

			BuildExclusionStash.Restore(projectRoot);

			Assert.AreEqual("data", File.ReadAllText(source));
		}

		private string WriteAsset(string projectRelative, string content)
		{
			string absolute = Path.Combine(projectRoot, projectRelative.Replace('/', Path.DirectorySeparatorChar));

			Directory.CreateDirectory(Path.GetDirectoryName(absolute));

			File.WriteAllText(absolute, content);
			File.WriteAllText(absolute + ".meta", "guid: 00000000000000000000000000000000");
			File.WriteAllText(absolute + ".assetmeta", "{}");

			return absolute;
		}
	}
}
