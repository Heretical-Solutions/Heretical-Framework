using System;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// No-alloc verification of the struct enumerables via
	/// <see cref="GC.GetAllocatedBytesForCurrentThread"/>: a full
	/// <c>foreach</c> over <c>All</c>/<c>AllKeys</c>/<c>AllValues</c> must
	/// allocate nothing. (Boxing the enumerable to IEnumerable explicitly
	/// is the documented allocating path and is NOT exercised here.)
	/// </summary>
	public class NoAllocEnumerationTests
	{
		private const int KEY_COUNT = 200;

		[Test]
		public void Set_All_Foreach_AllocatesZeroBytes()
		{
			var tree = new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				ICollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE);

			foreach (var key in Enumerable.Range(0, KEY_COUNT))
			{
				tree.Insert(key);
			}

			// Warm-up enumeration.
			long warmSum = 0;

			foreach (var key in tree.All)
			{
				warmSum += key;
			}

			long allocatedBefore =
				GC.GetAllocatedBytesForCurrentThread();

			long sum = 0;

			foreach (var key in tree.All)
			{
				sum += key;
			}

			long allocated =
				GC.GetAllocatedBytesForCurrentThread()
				- allocatedBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Struct enumeration of All must not allocate");
			Assert.AreEqual(warmSum, sum);
		}

		[Test]
		public void Map_AllKeysAndAllValues_Foreach_AllocatesZeroBytes()
		{
			var map = new BPlusTreeMap<int, int>(
				new FakeNodePool<BPlusTreeMapNode<int, int>>(),
				ICollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE);

			foreach (var key in Enumerable.Range(0, KEY_COUNT))
			{
				map.Insert(key, key * 10);
			}

			// Warm-up.
			long warmKeys = 0;
			long warmValues = 0;

			foreach (var key in map.AllKeys)
			{
				warmKeys += key;
			}

			foreach (var value in map.AllValues)
			{
				warmValues += value;
			}

			long allocatedBefore =
				GC.GetAllocatedBytesForCurrentThread();

			long keys = 0;
			long values = 0;

			foreach (var key in map.AllKeys)
			{
				keys += key;
			}

			foreach (var value in map.AllValues)
			{
				values += value;
			}

			long allocated =
				GC.GetAllocatedBytesForCurrentThread()
				- allocatedBefore;

			Assert.AreEqual(
				0,
				allocated,
				"Struct enumeration of AllKeys/AllValues must not allocate");
			Assert.AreEqual(warmKeys, keys);
			Assert.AreEqual(warmValues, values);
		}
	}
}
