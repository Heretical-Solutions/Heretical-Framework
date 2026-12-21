using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Derived-cache tests: content-addressed keys (source | recipe | version |
	/// params | upstreams), product persistence, LRU eviction, and
	/// corrupt-entries-are-misses.
	/// </summary>
	[TestFixture]
	public class DerivedCacheTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(
				Path.GetTempPath(),
				"ap3cache-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		private static Product MakeProduct(string name, string typeTag, int size, byte seed)
		{
			byte[] data = new byte[size];

			for (int i = 0; i < size; i++)
				data[i] = (byte)(seed + i);

			return new Product(name, typeTag, data, null, null);
		}

		[Test]
		public void Key_ChangesWithEveryComponent()
		{
			ulong base1 = DerivedCacheKeys.Compute(1UL, "recipe", 1, "", new ulong[0]);

			Assert.AreNotEqual(base1, DerivedCacheKeys.Compute(2UL, "recipe", 1, "", new ulong[0]),
				"source hash component");
			Assert.AreNotEqual(base1, DerivedCacheKeys.Compute(1UL, "other", 1, "", new ulong[0]),
				"recipe id component");
			Assert.AreNotEqual(base1, DerivedCacheKeys.Compute(1UL, "recipe", 2, "", new ulong[0]),
				"recipe version component (bumping invalidates)");
			Assert.AreNotEqual(base1, DerivedCacheKeys.Compute(1UL, "recipe", 1, "p=1", new ulong[0]),
				"params component");
			Assert.AreNotEqual(base1, DerivedCacheKeys.Compute(1UL, "recipe", 1, "", new ulong[] { 7 }),
				"upstream key component");

			// Deterministic.
			Assert.AreEqual(base1, DerivedCacheKeys.Compute(1UL, "recipe", 1, "", new ulong[0]));
		}

		[Test]
		public void Store_TryGet_RoundTripsProducts_AndCountsHits()
		{
			var store = new DerivedCacheStore(tempDir);

			ulong key = DerivedCacheKeys.Compute(1UL, "recipe", 1, "", new ulong[0]);

			Product[] written = { MakeProduct("p0", "Raw", 128, 3), MakeProduct("p1", "Raw", 64, 9) };

			Product[] read;

			Assert.IsFalse(store.TryGet(key, out read));

			store.Store(key, "recipe", 1, written);

			Assert.IsTrue(store.TryGet(key, out read));

			Assert.AreEqual(2, read.Length);
			Assert.AreEqual("p1", read[1].Name);
			Assert.AreEqual(64, read[1].Data.Length);
			Assert.AreEqual(written[1].Data[10], read[1].Data[10]);

			Assert.AreEqual(1, store.Stats.Misses);
			Assert.AreEqual(1, store.Stats.Hits);
			Assert.AreEqual(1, store.Stats.Stores);
		}

		[Test]
		public void Store_PersistsAcrossInstances()
		{
			ulong key = DerivedCacheKeys.Compute(11UL, "recipe", 1, "", new ulong[0]);

			var store = new DerivedCacheStore(tempDir);

			store.Store(key, "recipe", 1, new[] { MakeProduct("p", "Raw", 32, 1) });

			// A fresh store instance (new process simulation) reloads the index.
			var reopened = new DerivedCacheStore(tempDir);

			Product[] read;

			Assert.IsTrue(reopened.TryGet(key, out read));

			Assert.AreEqual("p", read[0].Name);
		}

		[Test]
		public void CorruptEntry_IsTreatedAsMiss_AndEvicted()
		{
			var store = new DerivedCacheStore(tempDir);

			ulong key = DerivedCacheKeys.Compute(21UL, "recipe", 1, "", new ulong[0]);

			store.Store(key, "recipe", 1, new[] { MakeProduct("p", "Raw", 48, 4) });

			// Corrupt the product file (flip a byte past the checksum header).
			string file = Path.Combine(tempDir, key.ToString("x16") + ".product");

			byte[] onDisk = File.ReadAllBytes(file);

			onDisk[onDisk.Length - 1] ^= 0xFF;

			File.WriteAllBytes(file, onDisk);

			Product[] read;

			Assert.IsFalse(store.TryGet(key, out read), "corrupt entry must be a miss, never an error");

			Assert.AreEqual(1, store.Stats.Corruptions);

			// The corrupt entry was dropped from the index.
			Assert.AreEqual(0, store.EntryCount);
		}

		[Test]
		public void LruEviction_CapsTotalBytes()
		{
			var settings = new DerivedCacheSettings { MaxSizeBytes = 512 };

			var store = new DerivedCacheStore(tempDir, settings);

			// Each product file is ~64 header + payload; store several and force eviction.
			for (int i = 0; i < 8; i++)
			{
				ulong key = DerivedCacheKeys.Compute((ulong)(100 + i), "recipe", 1, "", new ulong[0]);

				store.Store(key, "recipe", 1, new[] { MakeProduct("p" + i, "Raw", 200, (byte)i) });
			}

			Assert.LessOrEqual(store.Stats.BytesStored, 512);
			Assert.Greater(store.Stats.Evictions, 0);

			// The most recently stored entry survives (LRU order).
			ulong newest = DerivedCacheKeys.Compute(107UL, "recipe", 1, "", new ulong[0]);

			Product[] read;

			Assert.IsTrue(store.TryGet(newest, out read));
		}

		[Test]
		public void TypedDtoProducts_SurviveCacheRoundTrip()
		{
			var store = new DerivedCacheStore(tempDir);

			var texture = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 9, 8, 7 });

			byte[] payload = DtoBinarySerializer.Serialize(texture);

			var product = new Product(
				"tex",
				DtoBinarySerializer.TypeTagFor(EDtoKind.Texture),
				payload,
				texture,
				new[] { "dep" });

			ulong key = DerivedCacheKeys.Compute(31UL, "recipe", 1, "", new ulong[0]);

			store.Store(key, "recipe", 1, new[] { product });

			Product[] read;

			Assert.IsTrue(store.TryGet(key, out read));

			Assert.AreEqual("tex", read[0].Name);
			Assert.AreEqual(1, read[0].Dependencies.Length);

			// The DTO is re-deserialized from the payload on cache read.
			var dto = read[0].Dto as TextureDto;

			Assert.IsNotNull(dto);
			Assert.AreEqual(1, dto.Width);
			Assert.AreEqual(9, dto.Pixels[0]);
		}
	}
}
