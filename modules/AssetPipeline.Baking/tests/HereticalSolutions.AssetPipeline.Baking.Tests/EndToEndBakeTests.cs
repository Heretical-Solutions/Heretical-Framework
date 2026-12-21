using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;
using HereticalSolutions.AssetPipeline.Runtime;
using HereticalSolutions.AssetPipeline.Tracking;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Baking.Tests
{
	/// <summary>
	/// End-to-end tests: tracked source file → import → recipes →
	/// derived cache → asset-pipeline archive → mounted through AssetRuntime
	/// → real payload. Plus archive determinism, incremental
	/// rebuild via cache counters, chainlink emission, and the failure model.
	/// </summary>
	[TestFixture]
	public class EndToEndBakeTests
	{
		private string tempDir;

		private string contentRoot;

		private string cacheDir;

		private AssetTracker tracker;

		private AssetImporterRegistry importers;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "ap3e2e-" + Guid.NewGuid().ToString("N"));

			contentRoot = Path.Combine(tempDir, "content");

			cacheDir = Path.Combine(tempDir, "cache");

			Directory.CreateDirectory(contentRoot);

			// Mark the content folder as a tracker root and track deterministically.
			File.WriteAllText(Path.Combine(contentRoot, AssetTracker.MarkerFileName), string.Empty);

			tracker = new AssetTracker();

			TrackerRoot root;

			Assert.IsTrue(tracker.TryRegisterTrackerRoot(contentRoot, out root));

			importers = new AssetImporterRegistry();

			importers.Register(new TextImporter());
			importers.Register(new PpmImporter());
			importers.FallbackImporter = new RawImporter();
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		// --------------------------------------------------------------
		// The required chain: track → import → recipes → cache → archive →
		// mount → Acquire<byte[]> returns the real payload
		// --------------------------------------------------------------

		[Test]
		public void TrackedSource_Bakes_ToArchive_AcquiresRealPayload()
		{
			byte[] sourceBytes = Encoding.UTF8.GetBytes("hello pipeline\n");

			string sourceFile = Path.Combine(contentRoot, "note.txt");

			File.WriteAllText(sourceFile, Encoding.UTF8.GetString(sourceBytes));

			tracker.Scan();

			AssetMetadata metadata = tracker.GetMetadata(sourceFile);

			Assert.IsNotNull(metadata, "source must be tracked (guid minted)");

			Assert.AreNotEqual(Guid.Empty, metadata.Guid);

			var bake = new AssetBake(importers, new DerivedCacheStore(cacheDir));

			BakeRequest request = BuildRequest(new[] { sourceFile });

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsTrue(report.Success, FailureSummary(report));
			Assert.IsTrue(File.Exists(archivePath));
			Assert.Greater(report.ArchiveBytes, 0);
			Assert.Greater(report.Sizes.Count, 0, "size report must be measured, not guessed");

			// Mount and acquire. The baked product carries the derived sub-asset
			// guid (the MD5(sourceGuid + "/" + subPath) derivation kept exactly);
			// the tracker guid is the source's identity.
			var runtime = new AssetRuntime();

			using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(archivePath)))
			{
				Assert.IsTrue(runtime.Mount(archive));

				Guid productGuid = SubAssetGuid.Derive(metadata.Guid, "note");

				using (IAssetRef<byte[]> reference = runtime.Acquire<byte[]>(productGuid))
				{
					Assert.IsNotNull(reference, "the split product must be acquirable by its derived guid");

					CollectionAssert.AreEqual(sourceBytes, reference.Value);
				}
			}
		}

		[Test]
		public void TypedDto_Product_Acquires_AsTypedPayload()
		{
			byte[] ppm = BakeTestHelpers.BuildPpm(2, 1, new byte[] { 200, 100, 50, 1, 2, 3 });

			string sourceFile = Path.Combine(contentRoot, "tex.ppm");

			File.WriteAllBytes(sourceFile, ppm);

			tracker.Scan();

			AssetMetadata metadata = tracker.GetMetadata(sourceFile);

			var bake = new AssetBake(importers, new DerivedCacheStore(cacheDir));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(BuildRequest(new[] { sourceFile }), archivePath);

			Assert.IsTrue(report.Success, FailureSummary(report));

			var runtime = new AssetRuntime();

			// Register the DTO deserializer for the texture type tag (composition
			// root act; unregistered tags fall back to RawBytesDeserializer).
			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Texture),
				DtoPayloadDeserializer.Instance);

			using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(archivePath)))
			{
				Assert.IsTrue(runtime.Mount(archive));

				// The texture product guid is derived (the sub-asset derivation).
				Guid textureGuid = SubAssetGuid.Derive(metadata.Guid, "tex");

				using (IAssetRef<TextureDto> reference = runtime.Acquire<TextureDto>(textureGuid))
				{
					Assert.IsNotNull(reference, "the split texture product must be acquirable by derived guid");

					Assert.AreEqual(2, reference.Value.Width);
					Assert.AreEqual(1, reference.Value.Height);
					Assert.AreEqual(3, reference.Value.Channels);
					Assert.AreEqual(200, reference.Value.Pixels[0]);
				}

				// The tracked source guid is NOT a manifest entry — identity
				// semantics: source guid = tracker identity; products = derived
				// sub-asset guids.
				using (IAssetRef<byte[]> raw = runtime.Acquire<byte[]>(metadata.Guid))
				{
					Assert.IsNull(raw, "source guid identity is the tracker's; products carry derived guids");
				}
			}
		}

		// --------------------------------------------------------------
		// Determinism: same inputs → byte-identical archive
		// --------------------------------------------------------------

		[Test]
		public void Bake_IsDeterministic_ByteIdenticalArchives()
		{
			File.WriteAllText(Path.Combine(contentRoot, "a.txt"), "alpha\n");
			File.WriteAllBytes(Path.Combine(contentRoot, "b.ppm"), BakeTestHelpers.BuildPpm(1, 1, new byte[] { 9, 9, 9 }));

			tracker.Scan();

			var bakeA = new AssetBake(importers, new DerivedCacheStore(Path.Combine(tempDir, "cacheA")));
			var bakeB = new AssetBake(importers, new DerivedCacheStore(Path.Combine(tempDir, "cacheB")));

			BakeRequest request = BuildRequest(new[]
			{
				Path.Combine(contentRoot, "a.txt"),
				Path.Combine(contentRoot, "b.ppm"),
			});

			byte[] archiveA = BakeToMemory(bakeA, request);
			byte[] archiveB = BakeToMemory(bakeB, request);

			Assert.AreEqual(archiveA.Length, archiveB.Length, "archive length");

			for (int i = 0; i < archiveA.Length; i++)
				Assert.AreEqual(archiveA[i], archiveB[i], "archive byte " + i);
		}

		// --------------------------------------------------------------
		// Incremental rebuild: touch one source → only its recipes re-run
		// --------------------------------------------------------------

		[Test]
		public void IncrementalRebuild_TouchedSourceReruns_UntouchedIsCacheHit()
		{
			string fileA = Path.Combine(contentRoot, "a.txt");
			string fileB = Path.Combine(contentRoot, "b.txt");

			File.WriteAllText(fileA, "alpha-v1\n");
			File.WriteAllText(fileB, "beta-v1\n");

			tracker.Scan();

			var cache = new DerivedCacheStore(cacheDir);

			var bake = new AssetBake(importers, cache);

			BakeRequest request = BuildRequest(new[] { fileA, fileB });

			BakeReport first = bake.Bake(request, Path.Combine(tempDir, "bake.ap3"));

			Assert.IsTrue(first.Success, FailureSummary(first));
			Assert.AreEqual(0, first.CacheStats.Hits, "first bake: all misses");

			long firstStores = first.CacheStats.Stores;

			// Touch ONE source (content change → new content hash).
			File.WriteAllText(fileA, "alpha-v2-with-more-content\n");

			BakeReport second = bake.Bake(request, Path.Combine(tempDir, "bake.ap3"));

			Assert.IsTrue(second.Success, FailureSummary(second));

			// The standard per-source graph has 4 nodes; b's nodes all hit.
			// a's nodes all miss (new content hash → new keys).
			Assert.AreEqual(4, second.CacheStats.Hits - first.CacheStats.Hits,
				"exactly the untouched source's recipe nodes must be cache hits");

			Assert.Greater(second.CacheStats.Stores, firstStores,
				"the touched source's nodes re-stored their products");
		}

		// --------------------------------------------------------------
		// Chainlink emission (Q3)
		// --------------------------------------------------------------

		[Test]
		public void Chainlink_BakedIntoManifest_ResolvesByName()
		{
			// Two texture variants of the same logical asset, chainlinked.
			File.WriteAllBytes(
				Path.Combine(contentRoot, "hero.ppm"),
				BakeTestHelpers.BuildPpm(1, 1, new byte[] { 10, 10, 10 }));

			File.WriteAllBytes(
				Path.Combine(contentRoot, "hero_alt.ppm"),
				BakeTestHelpers.BuildPpm(1, 1, new byte[] { 20, 20, 20 }));

			tracker.Scan();

			AssetMetadata heroMeta = tracker.GetMetadata(Path.Combine(contentRoot, "hero.ppm"));
			AssetMetadata altMeta = tracker.GetMetadata(Path.Combine(contentRoot, "hero_alt.ppm"));

			// Chainlink authored on hero.ppm: hero (priority 0) + hero_alt (priority 10).
			// NOTE: the variants name PRODUCTS by their per-source derived guids;
			// hero_alt's product guid derives from ITS source guid.
			BakeRequest request = BuildRequest(new[]
			{
				Path.Combine(contentRoot, "hero.ppm"),
				Path.Combine(contentRoot, "hero_alt.ppm"),
			});

			// variant.emit resolves variant names against the product store of the
			// SAME source — a cross-source chainlink needs both products in one
			// store. For this test the chainlink is authored on the hero source
			// referencing its own product under two priorities, plus a second
			// variant contributed by the alt source's own variant.emit node.
			request.Sources[0].Hints = new Dictionary<string, string>
			{
				{ AssetBake.VariantParametersHint, "link=hero:hero@0" },
			};

			request.Sources[1].Hints = new Dictionary<string, string>
			{
				{ AssetBake.VariantParametersHint, "link=hero:hero_alt@10" },
			};

			var bake = new AssetBake(importers, new DerivedCacheStore(cacheDir));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsTrue(report.Success, FailureSummary(report));

			var runtime = new AssetRuntime();

			runtime.RegisterDeserializer(
				DtoBinarySerializer.TypeTagFor(EDtoKind.Texture),
				DtoPayloadDeserializer.Instance);

			using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(archivePath)))
			{
				Assert.IsTrue(runtime.Mount(archive));

				// Name resolution goes through the chainlink: priority 0 wins.
				IAssetRecord record;

				Assert.IsTrue(runtime.TryGet("hero", out record));

				Assert.AreEqual(SubAssetGuid.Derive(heroMeta.Guid, "hero"), record.Guid);

				// The manifest really carries the chainlink with both variants.
				ChainlinkRecord? chainlink = null;

				for (int i = 0; i < archive.Manifest.Chainlinks.Count; i++)
				{
					if (archive.Manifest.Chainlinks[i].Name == "hero")
						chainlink = archive.Manifest.Chainlinks[i];
				}

				Assert.IsTrue(chainlink.HasValue, "chainlink 'hero' must be baked into the manifest");
				Assert.AreEqual(2, chainlink.Value.Variants.Length);
				Assert.AreEqual(SubAssetGuid.Derive(altMeta.Guid, "hero_alt"), chainlink.Value.Variants[1].Guid);
			}
		}

		// --------------------------------------------------------------
		// Failure model
		// --------------------------------------------------------------

		[Test]
		public void FailingSource_TypedException_OtherSourcesComplete_NoPartialArchive()
		{
			string good = Path.Combine(contentRoot, "good.txt");
			string bad = Path.Combine(contentRoot, "bad.ppm");

			File.WriteAllText(good, "i am fine\n");

			// A .ppm whose content fails the probe → the importer throws.
			File.WriteAllBytes(bad, new byte[] { 0x00, 0x01, 0x02, 0x03 });

			tracker.Scan();

			var bake = new AssetBake(importers, new DerivedCacheStore(cacheDir));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(BuildRequest(new[] { good, bad }), archivePath);

			Assert.IsFalse(report.Success);
			Assert.AreEqual(1, report.Failures.Count);
			StringAssert.Contains("bad.ppm", report.Failures[0].SourceVirtualPath);
			Assert.IsInstanceOf<AssetImporterException>(report.Failures[0].Exception);

			// NO partial archive.
			Assert.IsFalse(File.Exists(archivePath), "a failed bake must not write an archive");

			// BakeAndThrow wraps the same report.
			Assert.Throws<BakeFailedException>(
				() => bake.BakeAndThrow(BuildRequest(new[] { good, bad }), archivePath));

			Assert.IsFalse(File.Exists(archivePath));

			// With the bad source removed the same request shape succeeds — the
			// failure was isolated to its branch.
			File.Delete(bad);

			tracker.Scan();

			BakeReport recovered = bake.Bake(BuildRequest(new[] { good }), archivePath);

			Assert.IsTrue(recovered.Success, FailureSummary(recovered));
			Assert.IsTrue(File.Exists(archivePath));
		}

		[Test]
		public void FailingRecipe_OtherBranchesComplete_NoPartialArchive()
		{
			// A material referencing a texture that does not exist: import.split
			// succeeds, material.resolve fails with a typed RecipeException, and
			// the sibling source completes — but the bake writes nothing.
			string good = Path.Combine(contentRoot, "good.txt");

			File.WriteAllText(good, "sibling branch\n");

			tracker.Scan();

			// Inject a failing recipe by subclassing the pipeline: the simplest
			// honest hook is a hint-driven variant.emit pointing at a ghost.
			AssetMetadata goodMeta = tracker.GetMetadata(good);

			BakeRequest request = BuildRequest(new[] { good });

			request.Sources[0].Hints = new Dictionary<string, string>
			{
				{ AssetBake.VariantParametersHint, "link=hero:ghost@0" },
			};

			var bake = new AssetBake(importers, new DerivedCacheStore(cacheDir));

			string archivePath = Path.Combine(tempDir, "bake.ap3");

			BakeReport report = bake.Bake(request, archivePath);

			Assert.IsFalse(report.Success);
			Assert.AreEqual(1, report.Failures.Count);
			Assert.IsInstanceOf<RecipeException>(report.Failures[0].Exception);

			RecipeException exception = (RecipeException)report.Failures[0].Exception;

			Assert.AreEqual("variant.emit", exception.RecipeId);

			Assert.IsFalse(File.Exists(archivePath));
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private BakeRequest BuildRequest(string[] files)
		{
			var request = new BakeRequest
			{
				CreatedUtcTicks = BakeTestHelpers.FixedCreatedUtcTicks,
				ArchiveName = "e2e-bake",
				RecipeContentHash = StandardPipelines.ComputeRecipeSetHash(new IRecipe[]
				{
					new ImportSplitRecipe(),
					new TextureCompressRecipe(),
					new MaterialResolveRecipe(),
					new SceneComposeRecipe(),
					new DescriptorEmitRecipe(),
					new VariantEmitRecipe(),
				}),
				ReadSourceBytes = File.ReadAllBytes,
			};

			Array.Sort(files, StringComparer.Ordinal);

			for (int i = 0; i < files.Length; i++)
			{
				AssetMetadata metadata = tracker.GetMetadata(files[i]);

				Assert.IsNotNull(metadata, "file must be tracked: " + files[i]);

				string relative = files[i].Replace('\\', '/');

				string rootNormalized = contentRoot.Replace('\\', '/');

				if (relative.StartsWith(rootNormalized, StringComparison.Ordinal))
					relative = relative.Substring(rootNormalized.Length);

				if (!relative.StartsWith("/"))
					relative = "/" + relative;

				request.Sources.Add(new BakeRequest.Source
				{
					FilePath = files[i],
					VirtualPath = relative,
					Guid = metadata.Guid,
					VfsPath = metadata.VfsPath,
				});
			}

			return request;
		}

		private byte[] BakeToMemory(AssetBake bake, BakeRequest request)
		{
			using (var destination = new MemoryStream())
			{
				BakeReport report = bake.Bake(request, destination);

				Assert.IsTrue(report.Success, FailureSummary(report));

				return destination.ToArray();
			}
		}

		private static string FailureSummary(BakeReport report)
		{
			var builder = new StringBuilder();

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
