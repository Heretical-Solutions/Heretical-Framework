using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Baking.Tests
{
	/// <summary>
	/// Argument guards, source-reader failure recording, and the
	/// no-partial-archive promise of the file-target bake (authored; the
	/// re-hosted source fixtures cover the happy chain, determinism, the
	/// incremental rebuild, chainlink emission, and the importer/recipe
	/// failure isolation).
	/// </summary>
	[TestFixture]
	public class AssetBakeGuardTests
	{
		private string tempDir;

		private AssetImporterRegistry importers;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "apbake-guard-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDir);

			importers = new AssetImporterRegistry();

			importers.Register(new TextImporter());

			importers.FallbackImporter = new RawImporter();
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		private static BakeRequest Request(Func<string, byte[]> reader)
		{
			return new BakeRequest
			{
				CreatedUtcTicks = BakeTestHelpers.FixedCreatedUtcTicks,
				ArchiveName = "guard-bake",
				ReadSourceBytes = reader,
			};
		}

		private static BakeRequest.Source Source(string virtualPath, Guid guid)
		{
			return new BakeRequest.Source
			{
				FilePath = virtualPath,
				VirtualPath = virtualPath,
				Guid = guid,
			};
		}

		[Test]
		public void Bake_NullRequest_Throws()
		{
			var bake = new AssetBake(importers);

			Assert.Throws<ArgumentNullException>(
				() => bake.Bake(null, Path.Combine(tempDir, "a.ap3")));
		}

		[Test]
		public void Bake_NullOrEmptyDestinationPath_Throws()
		{
			var bake = new AssetBake(importers);

			BakeRequest request = Request(File.ReadAllBytes);

			Assert.Throws<ArgumentException>(() => bake.Bake(request, (string)null));
			Assert.Throws<ArgumentException>(() => bake.Bake(request, string.Empty));
		}

		[Test]
		public void Bake_NullStreamDestination_Throws()
		{
			var bake = new AssetBake(importers);

			BakeRequest request = Request(File.ReadAllBytes);

			Assert.Throws<ArgumentNullException>(() => bake.Bake(request, (Stream)null));
		}

		[Test]
		public void Bake_MissingSourceBytesReader_Throws()
		{
			var bake = new AssetBake(importers);

			var request = new BakeRequest
			{
				CreatedUtcTicks = BakeTestHelpers.FixedCreatedUtcTicks,
			};

			Assert.Throws<ArgumentException>(() => bake.Bake(request, new MemoryStream()));
		}

		[Test]
		public void ThrowingSourceBytesReader_RecordedAsFailure_NoArchiveWritten()
		{
			var bake = new AssetBake(importers);

			var request = Request(_ => throw new IOException("reader exploded"));

			request.Sources.Add(Source("/boom.txt", BakeTestHelpers.DeterministicGuid(1)));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsFalse(report.Success);

			Assert.AreEqual(1, report.Failures.Count);

			Assert.AreEqual("/boom.txt", report.Failures[0].SourceVirtualPath);

			Assert.IsInstanceOf<IOException>(report.Failures[0].Exception);

			Assert.IsFalse(File.Exists(archivePath), "a failed bake must not write an archive");
		}

		[Test]
		public void NullSourceBytes_RecordedAsFailure_NoArchiveWritten()
		{
			var bake = new AssetBake(importers);

			var request = Request(_ => null);

			request.Sources.Add(Source("/null.txt", BakeTestHelpers.DeterministicGuid(2)));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsFalse(report.Success);

			Assert.AreEqual(1, report.Failures.Count);

			Assert.IsInstanceOf<InvalidOperationException>(report.Failures[0].Exception);

			StringAssert.Contains("returned null", report.Failures[0].Exception.Message);

			Assert.IsFalse(File.Exists(archivePath));
		}

		[Test]
		public void FailedBake_LeavesPreviousArchiveUntouched_NoTempFilesLeft()
		{
			string good = Path.Combine(tempDir, "good.txt");

			File.WriteAllText(good, "i am fine\n");

			var bake = new AssetBake(importers);

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeRequest okRequest = Request(File.ReadAllBytes);

			okRequest.Sources.Add(Source(good, BakeTestHelpers.DeterministicGuid(3)));

			BakeReport first = bake.Bake(okRequest, archivePath);

			Assert.IsTrue(first.Success);

			byte[] before = File.ReadAllBytes(archivePath);

			var failingRequest = Request(path =>
			{
				if (path == good)
					return Encoding.UTF8.GetBytes("i am fine\n");

				throw new IOException("second source unavailable");
			});

			failingRequest.Sources.Add(Source(good, BakeTestHelpers.DeterministicGuid(3)));
			failingRequest.Sources.Add(Source(Path.Combine(tempDir, "missing.txt"), BakeTestHelpers.DeterministicGuid(4)));

			BakeReport second = bake.Bake(failingRequest, archivePath);

			Assert.IsFalse(second.Success);

			CollectionAssert.AreEqual(before, File.ReadAllBytes(archivePath),
				"a failed bake must leave the previous archive untouched");

			foreach (string file in Directory.GetFiles(tempDir))
				StringAssert.DoesNotContain(".tmp-", Path.GetFileName(file),
					"no temp sibling may be left behind");
		}

		[Test]
		public void BakeAndThrow_SuccessfulBake_ReturnsReport()
		{
			string good = Path.Combine(tempDir, "good.txt");

			File.WriteAllText(good, "i am fine\n");

			var bake = new AssetBake(importers);

			BakeRequest request = Request(File.ReadAllBytes);

			request.Sources.Add(Source(good, BakeTestHelpers.DeterministicGuid(5)));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.BakeAndThrow(request, archivePath);

			Assert.IsTrue(report.Success);

			Assert.IsTrue(File.Exists(archivePath));
		}

		[Test]
		public void TextureCodecHint_Enabled_PpmBakesThroughCompressionGraph()
		{
			string texture = Path.Combine(tempDir, "tex.ppm");

			File.WriteAllBytes(texture, BakeTestHelpers.BuildPpm(1, 1, new byte[] { 5, 5, 5 }));

			importers.Register(new PpmImporter());

			var bake = new AssetBake(importers);

			BakeRequest request = Request(File.ReadAllBytes);

			BakeRequest.Source source = Source(texture, BakeTestHelpers.DeterministicGuid(6));

			source.Hints = new Dictionary<string, string>
			{
				{ ProcessingHintKeys.TextureCompress, "true" },
			};

			request.Sources.Add(source);

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsTrue(report.Success);

			Assert.Greater(report.Sizes.Count, 0);
		}

		[Test]
		public void SingleSource_OrphanEntries_ReportedAsWarnings()
		{
			string good = Path.Combine(tempDir, "note.txt");

			File.WriteAllText(good, "an orphan-heavy source\n");

			var bake = new AssetBake(importers);

			BakeRequest request = Request(File.ReadAllBytes);

			request.Sources.Add(Source(good, BakeTestHelpers.DeterministicGuid(7)));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsTrue(report.Success);

			Assert.Greater(report.Warnings.Count, 0,
				"the split product carries no dependency edges and must be reported as an orphan");

			foreach (string warning in report.Warnings)
				StringAssert.StartsWith("Orphan: entry '", warning);
		}
	}
}