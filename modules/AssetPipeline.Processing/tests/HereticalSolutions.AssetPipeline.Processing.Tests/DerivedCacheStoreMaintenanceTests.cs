using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Derived-cache maintenance tests: the deferred index write (Flush makes a
	/// non-persisting store's entries visible to the next instance), Clear
	/// (drops entries and product files), and Clear on an empty store.
	/// </summary>
	[TestFixture]
	public class DerivedCacheStoreMaintenanceTests
	{
		[Test]
		public void Flush_PersistsDeferredIndex_ForCrossInstanceReuse()
		{
			string dir = TempDir("ap3-flush");

			try
			{
				var settings = new DerivedCacheSettings { PersistIndexOnMutation = false };

				var store = new DerivedCacheStore(dir, settings);

				Product[] written = { MakeProduct("p", "Raw", 8, 2) };

				store.Store(1234UL, "recipe", 1, written);

				// The index was never persisted: a fresh instance cannot see it.
				var reader = new DerivedCacheStore(dir);

				Product[] products;

				Assert.IsFalse(reader.TryGet(1234UL, out products));

				store.Flush();

				var readerAfter = new DerivedCacheStore(dir);

				Assert.IsTrue(readerAfter.TryGet(1234UL, out products));
				Assert.AreEqual(1, products.Length);
				Assert.AreEqual("p", products[0].Name);
				Assert.AreEqual(8, products[0].Data.Length);
			}
			finally
			{
				Cleanup(dir);
			}
		}

		[Test]
		public void Clear_RemovesEntriesAndProductFiles()
		{
			string dir = TempDir("ap3-clear");

			try
			{
				var store = new DerivedCacheStore(dir);

				store.Store(7UL, "recipe", 1, new[] { MakeProduct("a", "Raw", 4, 1) });
				store.Store(8UL, "recipe", 1, new[] { MakeProduct("b", "Raw", 4, 2) });

				Assert.AreEqual(2, Directory.GetFiles(dir, "*.product").Length);

				store.Clear();

				Product[] products;

				Assert.IsFalse(store.TryGet(7UL, out products));
				Assert.IsFalse(store.TryGet(8UL, out products));
				Assert.AreEqual(0, Directory.GetFiles(dir, "*.product").Length);
				Assert.AreEqual(0, store.Stats.BytesStored);

				var reader = new DerivedCacheStore(dir);

				Assert.IsFalse(reader.TryGet(7UL, out products));
			}
			finally
			{
				Cleanup(dir);
			}
		}

		[Test]
		public void Clear_EmptyStore_IsNoOp()
		{
			string dir = TempDir("ap3-clear-empty");

			try
			{
				var store = new DerivedCacheStore(dir);

				store.Clear();

				Assert.AreEqual(0, store.Stats.BytesStored);
				Assert.AreEqual(0, Directory.GetFiles(dir, "*.product").Length);
			}
			finally
			{
				Cleanup(dir);
			}
		}

		private static Product MakeProduct(string name, string typeTag, int size, byte seed)
		{
			byte[] data = new byte[size];

			for (int i = 0; i < size; i++)
				data[i] = (byte)(seed + i);

			return new Product(name, typeTag, data, null, null);
		}

		private static string TempDir(string prefix)
		{
			string dir = Path.Combine(Path.GetTempPath(), prefix + "-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(dir);

			return dir;
		}

		private static void Cleanup(string dir)
		{
			if (Directory.Exists(dir))
				Directory.Delete(dir, true);
		}
	}
}