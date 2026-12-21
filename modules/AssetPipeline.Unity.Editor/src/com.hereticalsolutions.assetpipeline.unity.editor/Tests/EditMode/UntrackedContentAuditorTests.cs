using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;
using HereticalSolutions.AssetPipeline.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Unity.Editor.Tests
{
	/// <summary>
	/// Stage 9 EditMode tests: the untracked-content auditor — files under
	/// tracker roots that carry no <c>.assetmeta</c> sibling.
	/// </summary>
	[TestFixture]
	public class UntrackedContentAuditorTests
	{
		private string tempDir;

		private string rootPath;

		private TrackerRootConfigStore configStore;

		private AssetMetadataStore metadataStore;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3untracked-" + Guid.NewGuid().ToString("N"));

			rootPath = Path.Combine(tempDir, "root");

			Directory.CreateDirectory(rootPath);

			configStore = new TrackerRootConfigStore();

			metadataStore = new AssetMetadataStore();
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void FileWithoutMetadata_IsReported()
		{
			WriteConfig(autoTrack: true);

			string file = Path.Combine(rootPath, "loose.txt");

			File.WriteAllText(file, "untracked");

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(1, report.RootsAudited);
			Assert.AreEqual(1, report.Entries.Count);
			Assert.AreEqual(AssetTracker.NormalizePath(file), report.Entries[0].FilePath);
			StringAssert.Contains("auto-track", report.Entries[0].Note);
		}

		[Test]
		public void FileWithMetadata_IsNotReported()
		{
			WriteConfig(autoTrack: true);

			string file = Path.Combine(rootPath, "tracked.txt");

			File.WriteAllText(file, "tracked");

			metadataStore.Save(file, NewMetadata());

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(0, report.Entries.Count);
			Assert.Greater(report.FilesConsidered, 0, "the file was examined — it just is tracked");
		}

		[Test]
		public void RuleExcludedFile_IsNotReported()
		{
			WriteConfig(autoTrack: true, ignorePatterns: new[] { "*.log" });

			string file = Path.Combine(rootPath, "debug.log");

			File.WriteAllText(file, "excluded by rules");

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(0, report.Entries.Count,
				"rule-excluded files are not pipeline candidates — no metadata expected of them");
		}

		[Test]
		public void RuleExcludedFile_ForceIncluded_IsReported()
		{
			WriteConfig(
				autoTrack: true,
				ignorePatterns: new[] { "*.log" },
				includePatterns: new[] { "keep.log" });

			string file = Path.Combine(rootPath, "keep.log");

			File.WriteAllText(file, "force-included wins over the ignore pattern");

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(1, report.Entries.Count);
		}

		[Test]
		public void AutoTrackOff_NoteSaysManualMetadata()
		{
			WriteConfig(autoTrack: false);

			string file = Path.Combine(rootPath, "manual.txt");

			File.WriteAllText(file, "auto-track disabled");

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(1, report.Entries.Count);
			StringAssert.Contains("auto-track OFF", report.Entries[0].Note);
		}

		[Test]
		public void NestedTrackerRoot_IsNotDescendedInto()
		{
			WriteConfig(autoTrack: true);

			string nestedRoot = Path.Combine(rootPath, "nested");

			Directory.CreateDirectory(nestedRoot);

			// The nested folder is its own tracker root.
			configStore.Save(nestedRoot, new TrackerRootConfig("nested", "default", null, null, true));

			string nestedFile = Path.Combine(nestedRoot, "inner.txt");

			File.WriteAllText(nestedFile, "belongs to the nested root");

			// Auditing only the OUTER root must not report the nested root's file.
			UntrackedContentReport outerOnly = UntrackedContentAuditor.Run(new[] { rootPath });

			for (int i = 0; i < outerOnly.Entries.Count; i++)
				Assert.IsFalse(outerOnly.Entries[i].FilePath.Contains("inner.txt"),
					"nested tracker roots own their subtree");

			// Auditing both reports it once, under the nested root.
			UntrackedContentReport both = UntrackedContentAuditor.Run(new[] { rootPath, nestedRoot });

			Assert.AreEqual(1, both.Entries.Count);
			Assert.AreEqual(AssetTracker.NormalizePath(nestedRoot), both.Entries[0].RootPath);
		}

		[Test]
		public void MetaFilesThemselves_AreNeverReported()
		{
			WriteConfig(autoTrack: true);

			string file = Path.Combine(rootPath, "tracked.txt");

			File.WriteAllText(file, "tracked");

			metadataStore.Save(file, NewMetadata());

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(0, report.Entries.Count,
				".assetmeta siblings are metadata, not source candidates");
		}

		[Test]
		public void CorruptRootConfig_IsReportedAsError_NotException()
		{
			File.WriteAllText(
				Path.Combine(rootPath, AssetTracker.MarkerFileName),
				"{ not json !!");

			UntrackedContentReport report = UntrackedContentAuditor.Run(new[] { rootPath });

			Assert.AreEqual(0, report.RootsAudited);
			Assert.AreEqual(1, report.Errors.Count);
			StringAssert.Contains("corrupt", report.Errors[0]);
			StringAssert.Contains("ERROR", report.Format());
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private void WriteConfig(
			bool autoTrack,
			string[] ignorePatterns = null,
			string[] includePatterns = null)
		{
			configStore.Save(
				rootPath,
				new TrackerRootConfig("root", "default", ignorePatterns, includePatterns, autoTrack));
		}

		private AssetMetadata NewMetadata()
		{
			return new AssetMetadata(
				ArchiveTestHelpers.DeterministicGuid(1),
				"hash",
				"default",
				"/tracked.txt",
				false);
		}
	}
}
