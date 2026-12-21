using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Tracking;
using HereticalSolutions.AssetPipeline.Unity.Editor;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Unity.Editor.Tests
{
	/// <summary>
	/// Stage 9 EditMode tests: the manifest-drift auditor — baked archive vs.
	/// current tracker state (missing / stale / orphaned products). Bakes real
	/// archives through the Stage 6 headless entry point over a fixture
	/// project structure in temp dirs.
	/// </summary>
	[TestFixture]
	public class ManifestDriftAuditorTests
	{
		private const string VfsPath = "default";

		private static readonly DateTime BakeTime = new DateTime(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);

		private string tempDir;

		private string contentRoot;

		private AssetTracker tracker;

		private AssetImporterRegistry importers;

		private string archivePath;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3drift-" + Guid.NewGuid().ToString("N"));

			contentRoot = Path.Combine(tempDir, "content");

			Directory.CreateDirectory(contentRoot);

			File.WriteAllText(Path.Combine(contentRoot, AssetTracker.MarkerFileName), string.Empty);

			tracker = new AssetTracker();

			TrackerRoot root;

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(contentRoot, out root));

			importers = EditorPipelineHost.CreateDefaultImporters();

			archivePath = Path.Combine(tempDir, "bake.ap3");
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		[Test]
		public void FreshBake_NoDrift()
		{
			WriteSource("a.txt", "alpha");
			WriteSource("b.txt", "beta");

			BakeAll(BakeTime);

			ManifestDriftReport report = RunAudit();

			Assert.IsTrue(report.IsClean, report.Format());
			Assert.AreEqual(2, report.SourcesInVfs);
			Assert.Greater(report.EntriesInArchive, 0);
		}

		[Test]
		public void NewSource_AfterBake_IsReportedMissing()
		{
			WriteSource("a.txt", "alpha");

			BakeAll(BakeTime);

			WriteSource("added.txt", "late addition");

			tracker.Scan();

			ManifestDriftReport report = RunAudit();

			Assert.AreEqual(1, report.Missing.Count);
			StringAssert.EndsWith("added.txt", report.Missing[0].SourcePath);
			Assert.AreEqual("/added/", report.Missing[0].ExpectedPathPrefix);
			Assert.AreEqual(0, report.Orphaned.Count);
			StringAssert.Contains("MISSING", report.Format());
		}

		[Test]
		public void DeletedSource_AfterBake_ProductsAreOrphaned()
		{
			WriteSource("a.txt", "alpha");
			WriteSource("gone.txt", "to be deleted");

			BakeAll(BakeTime);

			File.Delete(Path.Combine(contentRoot, "gone.txt"));

			tracker.Scan(); // classifies Deleted and cleans the orphan .assetmeta

			ManifestDriftReport report = RunAudit();

			Assert.AreEqual(0, report.Missing.Count);
			Assert.Greater(report.Orphaned.Count, 0, "the deleted source's products must read as orphaned");

			for (int i = 0; i < report.Orphaned.Count; i++)
				StringAssert.StartsWith("/gone/", report.Orphaned[i].EntryPath);
		}

		[Test]
		public void ModifiedSource_AfterBake_IsStale()
		{
			string file = WriteSource("a.txt", "alpha");

			BakeAll(BakeTime);

			// Content edit with a timestamp AFTER the bake.
			File.WriteAllText(file, "alpha v2 — edited after the bake");
			File.SetLastWriteTimeUtc(file, BakeTime.AddMinutes(5));

			tracker.Scan();

			ManifestDriftReport report = RunAudit();

			Assert.AreEqual(1, report.Stale.Count);
			Assert.AreEqual(AssetTracker.NormalizePath(file), report.Stale[0].SourcePath);
			StringAssert.Contains(">", report.Stale[0].Reason);
			Assert.AreEqual(0, report.Missing.Count);
		}

		[Test]
		public void UntouchedSource_AfterBake_IsNotStale()
		{
			string file = WriteSource("a.txt", "alpha");

			// Timestamp BEFORE the bake.
			File.SetLastWriteTimeUtc(file, BakeTime.AddMinutes(-5));

			BakeAll(BakeTime);

			ManifestDriftReport report = RunAudit();

			Assert.IsTrue(report.IsClean, report.Format());
		}

		[Test]
		public void SourceOfOtherVfs_IsIgnored()
		{
			// A second root baking to a different VFS identifier.
			string otherRoot = Path.Combine(tempDir, "other");

			Directory.CreateDirectory(otherRoot);

			new TrackerRootConfigStore().Save(
				otherRoot,
				new TrackerRootConfig("other", "other-vfs", null, null, true));

			File.WriteAllText(Path.Combine(otherRoot, "other.txt"), "other vfs content");

			WriteSource("a.txt", "alpha");

			tracker.Scan();

			TrackerRoot registered;

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(otherRoot, out registered));

			tracker.Scan();

			// Bake ONLY the default-vfs sources.
			Bake(BakeTime, Path.Combine(contentRoot, "a.txt"));

			ManifestDriftReport report = RunAudit(vfsPath: VfsPath);

			Assert.IsTrue(report.IsClean, report.Format());
			Assert.AreEqual(1, report.SourcesInVfs,
				"the other-vfs source must not count as missing from THIS archive");
		}

		[Test]
		public void AllSourcesDeleted_AllProductsOrphaned()
		{
			// (Two same-named sources cannot coexist in one archive — the bake
			// rejects the duplicate "/<rawName>/<product>" paths — so the
			// prefix-sharing heuristic of orphan detection is exercised here
			// from the empty-tracker side instead.)
			WriteSource("a.txt", "alpha");
			WriteSource("b.txt", "beta");

			BakeAll(BakeTime);

			File.Delete(Path.Combine(contentRoot, "a.txt"));
			File.Delete(Path.Combine(contentRoot, "b.txt"));

			tracker.Scan();

			ManifestDriftReport report = RunAudit();

			Assert.AreEqual(0, report.Missing.Count);
			Assert.AreEqual(0, report.SourcesInVfs);
			Assert.AreEqual(report.EntriesInArchive, report.Orphaned.Count,
				"with no current sources, every manifest entry is orphaned");
			Assert.Greater(report.Orphaned.Count, 0);
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private string WriteSource(string rootRelativePath, string content)
		{
			string file = Path.Combine(contentRoot, rootRelativePath);

			File.WriteAllText(file, content);

			File.SetLastWriteTimeUtc(file, BakeTime.AddMinutes(-5));

			return file;
		}

		private void BakeAll(DateTime bakeTime)
		{
			Bake(bakeTime,
				Path.Combine(contentRoot, "a.txt"),
				Path.Combine(contentRoot, "b.txt"),
				Path.Combine(contentRoot, "gone.txt"));
		}

		private void Bake(DateTime bakeTime, params string[] candidateFiles)
		{
			tracker.Scan();

			var request = new BakeRequest
			{
				ArchiveName = VfsPath,
				CreatedUtcTicks = bakeTime.Ticks,
				RecipeContentHash = EditorPipelineHost.ComputeStandardRecipeSetHash(),
				ReadSourceBytes = File.ReadAllBytes,
			};

			for (int i = 0; i < candidateFiles.Length; i++)
			{
				if (!File.Exists(candidateFiles[i]))
					continue;

				AssetMetadata metadata = tracker.GetMetadata(candidateFiles[i]);

				Assert.IsNotNull(metadata, "fixture file must be tracked: " + candidateFiles[i]);

				request.Sources.Add(new BakeRequest.Source
				{
					FilePath = candidateFiles[i],
					VirtualPath = metadata.PathInsideVFS,
					Guid = metadata.Guid,
					VfsPath = metadata.VfsPath,
				});
			}

			var bake = new AssetBake(importers, new DerivedCacheStore(Path.Combine(tempDir, "cache")));

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsTrue(report.Success, FailureSummary(report));
		}

		private ManifestDriftReport RunAudit(string vfsPath = VfsPath)
		{
			List<string> files = TrackedFileEnumerator.EnumerateSourceFiles(contentRoot, null);

			var otherRoot = Path.Combine(tempDir, "other");

			if (Directory.Exists(otherRoot))
				files.AddRange(TrackedFileEnumerator.EnumerateSourceFiles(otherRoot, null));

			var sources = new List<ManifestDriftAuditor.SourceInfo>();

			for (int i = 0; i < files.Count; i++)
			{
				AssetMetadata metadata = tracker.GetMetadata(files[i]);

				if (metadata == null)
					continue;

				sources.Add(new ManifestDriftAuditor.SourceInfo
				{
					FilePath = files[i],
					Guid = metadata.Guid,
					VfsPath = metadata.VfsPath,
					PathInsideVFS = metadata.PathInsideVFS,
					LastWriteUtcTicks = File.GetLastWriteTimeUtc(files[i]).Ticks,
				});
			}

			using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(archivePath)))
			{
				return ManifestDriftAuditor.Run(
					sources,
					vfsPath,
					archive.Manifest,
					archive.Info.Name,
					archive.Info.CreatedUtcTicks);
			}
		}

		private static string FailureSummary(BakeReport report)
		{
			var builder = new System.Text.StringBuilder();

			for (int i = 0; i < report.Failures.Count; i++)
			{
				builder.Append(report.Failures[i].SourceVirtualPath)
					.Append(": ")
					.Append(report.Failures[i].Exception.GetType().Name)
					.Append(": ")
					.Append(report.Failures[i].Exception.Message)
					.Append('\n');
			}

			return builder.ToString();
		}
	}
}
