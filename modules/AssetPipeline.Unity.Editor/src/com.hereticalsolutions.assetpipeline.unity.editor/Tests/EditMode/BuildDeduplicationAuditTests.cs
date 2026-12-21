using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;
using HereticalSolutions.AssetPipeline.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Unity.Editor.Tests
{
	/// <summary>
	/// Stage 9 EditMode tests: the build-deduplication audit (Q7) over a
	/// fixture project structure — which tracked sources Unity would ALSO
	/// pack into a player build — and the decision table (off/null → no
	/// exclusion; on → exclusion list matches the report).
	/// </summary>
	[TestFixture]
	public class BuildDeduplicationAuditTests
	{
		private string tempDir;

		private string projectRoot;

		private string assetsRoot;

		private string contentRoot;

		private string streamingAssetsRoot;

		private string outsideRoot;

		private AssetMetadataStore metadataStore;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3dedup-" + Guid.NewGuid().ToString("N"));

			projectRoot = Path.Combine(tempDir, "project");

			assetsRoot = Path.Combine(projectRoot, "Assets");

			contentRoot = Path.Combine(assetsRoot, "Content");

			streamingAssetsRoot = Path.Combine(assetsRoot, "StreamingAssets");

			outsideRoot = Path.Combine(tempDir, "outside");

			Directory.CreateDirectory(Path.Combine(contentRoot, "Resources"));
			Directory.CreateDirectory(Path.Combine(contentRoot, "Editor"));
			Directory.CreateDirectory(Path.Combine(contentRoot, "Plain"));
			Directory.CreateDirectory(streamingAssetsRoot);
			Directory.CreateDirectory(outsideRoot);

			// Tracker root markers (the audit discovers roots by them).
			File.WriteAllText(Path.Combine(contentRoot, AssetTracker.MarkerFileName), string.Empty);
			File.WriteAllText(Path.Combine(streamingAssetsRoot, AssetTracker.MarkerFileName), string.Empty);
			File.WriteAllText(Path.Combine(outsideRoot, AssetTracker.MarkerFileName), string.Empty);

			metadataStore = new AssetMetadataStore();
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		// --------------------------------------------------------------
		// Report content
		// --------------------------------------------------------------

		[Test]
		public void Tracked_InResourcesFolder_IsReported()
		{
			string file = WriteTracked(Path.Combine(contentRoot, "Resources", "config.txt"));

			BuildDeduplicationReport report = RunAudit();

			AssertEntryReported(report, file, "Resources folder");
		}

		[Test]
		public void Tracked_InStreamingAssets_IsReported()
		{
			string file = WriteTracked(Path.Combine(streamingAssetsRoot, "intro.txt"));

			BuildDeduplicationReport report = RunAudit();

			AssertEntryReported(report, file, "StreamingAssets");
		}

		[Test]
		public void Tracked_SceneReferenced_IsReported()
		{
			string file = WriteTracked(Path.Combine(contentRoot, "Plain", "used.txt"));

			string relative = ToProjectRelative(file);

			BuildDeduplicationReport report = RunAudit(sceneIncluded: new[] { relative });

			AssertEntryReported(report, file, "referenced by build scenes");
		}

		[Test]
		public void Tracked_Unreferenced_IsNotReported()
		{
			WriteTracked(Path.Combine(contentRoot, "Plain", "orphan.txt"));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"an unreferenced non-Resources asset is not packed by Unity — no duplication");
			Assert.AreEqual(1, report.TrackedFilesConsidered);
		}

		[Test]
		public void Tracked_UnderEditorFolder_IsNotReported()
		{
			WriteTracked(Path.Combine(contentRoot, "Editor", "tooldata.txt"));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"Editor folders never enter a player build");
		}

		[Test]
		public void Tracked_EditorInsideResources_IsNotReported()
		{
			Directory.CreateDirectory(Path.Combine(contentRoot, "Resources", "Editor"));

			WriteTracked(Path.Combine(contentRoot, "Resources", "Editor", "still-editor.txt"));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"editor-only wins over Resources inclusion");
		}

		[Test]
		public void Untracked_InResourcesFolder_IsNotReported()
		{
			string file = Path.Combine(contentRoot, "Resources", "not-tracked.txt");

			File.WriteAllText(file, "no metadata sibling");

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"only tracked sources (with .assetmeta) are audited");
		}

		[Test]
		public void Tracked_OutsideAssets_IsNotReported()
		{
			WriteTracked(Path.Combine(outsideRoot, "external.txt"));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"content outside Assets/ is never packed by Unity");
			Assert.AreEqual(0, report.TrackedFilesConsidered);
		}

		[Test]
		public void StaleMetadata_FileMissing_IsNotReported()
		{
			string file = Path.Combine(contentRoot, "Resources", "deleted.txt");

			// Metadata left behind, the source file itself is gone.
			metadataStore.Save(file, NewMetadata(file));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(0, report.Entries.Count,
				"a file that no longer exists cannot duplicate into a build");
		}

		// --------------------------------------------------------------
		// Decision table (Q7: strictly opt-in)
		// --------------------------------------------------------------

		[Test]
		public void Decision_SettingOff_NoExclusions()
		{
			WriteTracked(Path.Combine(contentRoot, "Resources", "config.txt"));
			WriteTracked(Path.Combine(streamingAssetsRoot, "intro.txt"));

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(2, report.Entries.Count, "report mode always lists the duplicates");

			var settings = new AssetPipelineSettings(); // default: false

			IReadOnlyList<string> exclusions = BuildDeduplicationAudit.ComputeExclusions(settings, report);

			Assert.AreEqual(0, exclusions.Count,
				"Q7: with the setting off, NOTHING is excluded — report-only");
		}

		[Test]
		public void Decision_SettingNull_NoExclusions()
		{
			WriteTracked(Path.Combine(contentRoot, "Resources", "config.txt"));

			BuildDeduplicationReport report = RunAudit();

			IReadOnlyList<string> exclusions = BuildDeduplicationAudit.ComputeExclusions(null, report);

			Assert.AreEqual(0, exclusions.Count, "null settings must fail safe: no exclusions");
		}

		[Test]
		public void Decision_SettingOn_ExclusionsMatchReport()
		{
			string resourcesFile = WriteTracked(Path.Combine(contentRoot, "Resources", "config.txt"));
			string streamingFile = WriteTracked(Path.Combine(streamingAssetsRoot, "intro.txt"));

			WriteTracked(Path.Combine(contentRoot, "Plain", "not-included.txt")); // tracked but not build-included

			BuildDeduplicationReport report = RunAudit();

			Assert.AreEqual(2, report.Entries.Count);

			var settings = new AssetPipelineSettings { ExcludeTrackedSourcesFromBuilds = true };

			IReadOnlyList<string> exclusions = BuildDeduplicationAudit.ComputeExclusions(settings, report);

			Assert.AreEqual(2, exclusions.Count);

			CollectionAssert.Contains(exclusions, ToProjectRelative(resourcesFile));
			CollectionAssert.Contains(exclusions, ToProjectRelative(streamingFile));

			StringAssert.StartsWith("Assets/", exclusions[0]);
		}

		[Test]
		public void Report_RecordsExclusionSettingSnapshot_AndByteTotals()
		{
			string file = WriteTracked(Path.Combine(contentRoot, "Resources", "config.txt"));

			long expectedBytes = new FileInfo(file).Length;

			BuildDeduplicationReport report = RunAudit(exclusionEnabled: true);

			Assert.IsTrue(report.ExclusionEnabled);
			Assert.AreEqual(expectedBytes, report.TotalDuplicateBytes);
			Assert.AreEqual(expectedBytes, report.Entries[0].SizeBytes);
			StringAssert.Contains("ENABLED", report.Format());
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private string WriteTracked(string filePath)
		{
			File.WriteAllText(filePath, "fixture content of " + Path.GetFileName(filePath));

			metadataStore.Save(filePath, NewMetadata(filePath));

			return AssetTracker.NormalizePath(filePath);
		}

		private AssetMetadata NewMetadata(string filePath)
		{
			return new AssetMetadata(
				ArchiveTestHelpers.DeterministicGuid(filePath.GetHashCode() & 0x7FFFFFFF),
				"hash",
				"default",
				"/" + Path.GetFileName(filePath),
				false);
		}

		private BuildDeduplicationReport RunAudit(
			IEnumerable<string> sceneIncluded = null,
			bool exclusionEnabled = false)
		{
			// Gather the tracked set the same way the editor glue does:
			// discover roots, enumerate source files, keep the ones with metadata.
			var roots = new List<string>();

			roots.AddRange(TrackerRootDiscovery.Discover(assetsRoot));
			roots.AddRange(TrackerRootDiscovery.Discover(outsideRoot));

			var tracked = new List<string>();

			for (int i = 0; i < roots.Count; i++)
			{
				List<string> files = TrackedFileEnumerator.EnumerateSourceFiles(roots[i], null);

				for (int f = 0; f < files.Count; f++)
				{
					if (TrackedFileEnumerator.HasMetadata(files[f]))
						tracked.Add(files[f]);
				}
			}

			HashSet<string> sceneSet = null;

			if (sceneIncluded != null)
				sceneSet = new HashSet<string>(sceneIncluded, StringComparer.OrdinalIgnoreCase);

			return BuildDeduplicationAudit.Run(
				projectRoot,
				tracked,
				sceneSet,
				exclusionEnabled);
		}

		private string ToProjectRelative(string absolutePath)
		{
			string normalized = AssetTracker.NormalizePath(absolutePath);

			string rootNormalized = AssetTracker.NormalizePath(projectRoot);

			Assert.IsTrue(normalized.StartsWith(rootNormalized + "/", StringComparison.OrdinalIgnoreCase));

			return normalized.Substring(rootNormalized.Length + 1);
		}

		private void AssertEntryReported(
			BuildDeduplicationReport report,
			string absolutePath,
			string expectedReason)
		{
			string relative = ToProjectRelative(absolutePath);

			for (int i = 0; i < report.Entries.Count; i++)
			{
				if (report.Entries[i].ProjectRelativePath == relative)
				{
					Assert.AreEqual(expectedReason, report.Entries[i].InclusionReason);
					Assert.AreNotEqual(Guid.Empty, report.Entries[i].Guid,
						"the audit must carry the tracker guid from the .assetmeta");

					return;
				}
			}

			Assert.Fail("expected audit entry for " + relative + " (" + expectedReason + ")");
		}
	}
}
