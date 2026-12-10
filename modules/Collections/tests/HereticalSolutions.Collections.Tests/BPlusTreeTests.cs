using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Direct tests for <see cref="BPlusTree{T}"/> (set variant), ported
	/// from the V1 tests pinning the 2026-07-29 B+ rewrite. They must stay
	/// green against V2 (pooled nodes, struct enumerables) — plus V2-only
	/// additions: TryInsert, injected comparer.
	/// </summary>

	/// <summary>
	/// Direct tests for <see cref="BPlusTree{T}"/> (set variant), targeting
	/// the defect family fixed in the 2026-07-29 B+ rewrite.
	/// </summary>
	[TestFixture]
	public class BPlusTreeTests
	{
		private const int DEFAULT_DEGREE = 32;

		private static IBPlusTree<int> CreateTree()
		{
			return new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				DEFAULT_DEGREE);
		}

		[Test]
		public void Search_AfterBulkInsert_FindsEveryKey()
		{
			var tree = CreateTree();

			var keys = Enumerable.Range(0, 500).ToArray();

			foreach (var key in keys)
			{
				tree.Insert(key);
			}

			foreach (var key in keys)
			{
				Assert.IsTrue(
					tree.Search(key),
					$"Key {key} must be found after splits");
			}
		}

		[Test]
		public void Search_OnMisses_ReturnsFalse()
		{
			var tree = CreateTree();

			foreach (var key in Enumerable.Range(0, 200).Select(i => i * 2))
			{
				tree.Insert(key);
			}

			Assert.IsFalse(tree.Search(-1), "Below min");
			Assert.IsFalse(tree.Search(101), "Between present keys");
			Assert.IsFalse(tree.Search(10_000), "Above max");
		}

		[Test]
		public void Search_KeyGreaterThanAllSeparators_DescendsRightmost()
		{
			var tree = CreateTree();

			// Insert ascending — pushes every new key to the rightmost path.
			foreach (var key in Enumerable.Range(0, 500))
			{
				tree.Insert(key);

				Assert.IsTrue(
					tree.Search(key),
					$"Key {key} must be findable immediately after insert");
			}

			Assert.IsTrue(tree.Search(499));
		}

		[Test]
		public void Count_ExactAfterBulkInsert()
		{
			var tree = CreateTree();

			foreach (var key in Enumerable.Range(0, 500))
			{
				tree.Insert(key);
			}

			Assert.AreEqual(500, tree.Count);
		}

		[Test]
		public void All_AscendingAndComplete_BeyondSingleLeaf()
		{
			var tree = CreateTree();

			var shuffleRandom = new Random(12345);

			var shuffled = Enumerable.Range(0, 500)
				.OrderBy(_ => shuffleRandom.Next())
				.ToArray();

			foreach (var key in shuffled)
			{
				tree.Insert(key);
			}

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 500).ToArray(),
				tree.All.ToArray(),
				"All must yield every inserted key, ascending, across leaves");
		}

		[Test]
		public void Remove_InAscendingOrder_KeepsRestIntact()
		{
			RemoveBatchAndVerify(
				Enumerable.Range(0, 500).ToArray());
		}

		[Test]
		public void Remove_InDescendingOrder_KeepsRestIntact()
		{
			RemoveBatchAndVerify(
				Enumerable.Range(0, 500)
				.Reverse()
				.ToArray());
		}

		[Test]
		public void Remove_InRandomOrder_KeepsRestIntact()
		{
			var removalRandom = new Random(54321);

			RemoveBatchAndVerify(
				Enumerable.Range(0, 500)
				.OrderBy(_ => removalRandom.Next())
				.ToArray());
		}

		private static void RemoveBatchAndVerify(
			int[] removalOrder)
		{
			var tree = CreateTree();

			var remaining = new HashSet<int>(
				Enumerable.Range(0, 500));

			foreach (var key in remaining)
			{
				tree.Insert(key);
			}

			int removedCount = 0;

			foreach (var key in removalOrder)
			{
				Assert.IsTrue(
					tree.Remove(key),
					$"Remove({key}) must succeed");

				remaining.Remove(key);

				removedCount++;

				// Verify periodically to keep the test fast.
				if (removedCount % 50 == 0)
				{
					AssertTreeContents(
						tree,
						remaining);
				}
			}

			AssertTreeContents(
				tree,
				remaining);
		}

		[Test]
		public void Remove_AbsentKey_ReturnsFalse()
		{
			var tree = CreateTree();

			foreach (var key in Enumerable.Range(0, 100))
			{
				tree.Insert(key);
			}

			Assert.IsFalse(tree.Remove(10_000));
			Assert.IsFalse(tree.Remove(10_000)); // idempotent miss
			Assert.AreEqual(100, tree.Count);
		}

		[Test]
		public void Churn_KeepsContentsConsistent()
		{
			var tree = CreateTree();

			var expected = new HashSet<int>();

			var random = new Random(777);

			for (int cycle = 0; cycle < 20; cycle++)
			{
				for (int i = 0; i < 50; i++)
				{
					int key = random.Next(0, 1000);

					if (expected.Add(key))
					{
						tree.Insert(key);
					}
				}

				foreach (var key in expected.Take(20).ToArray())
				{
					Assert.IsTrue(tree.Remove(key));

					expected.Remove(key);
				}

				AssertTreeContents(
					tree,
					expected);
			}
		}

		[Test]
		public void Clear_OnPopulatedTree_WorksAndTreeIsReusable()
		{
			var tree = CreateTree();

			foreach (var key in Enumerable.Range(0, 500))
			{
				tree.Insert(key);
			}

			Assert.DoesNotThrow(() => tree.Clear());

			Assert.AreEqual(0, tree.Count);
			Assert.IsFalse(tree.Search(42));

			foreach (var key in Enumerable.Range(0, 100))
			{
				tree.Insert(key);
			}

			Assert.AreEqual(100, tree.Count);
			Assert.IsTrue(tree.Search(42));
		}

		private static void AssertTreeContents(
			IBPlusTree<int> tree,
			HashSet<int> expected)
		{
			Assert.AreEqual(
				expected.Count,
				tree.Count,
				"Count mismatch");

			foreach (var key in expected)
			{
				Assert.IsTrue(
					tree.Search(key),
					$"Remaining key {key} must be found");
			}

			CollectionAssert.AreEqual(
				expected.OrderBy(key => key).ToArray(),
				tree.All.ToArray(),
				"Enumeration must be complete and ascending");
		}

		[Test]
		public void TryInsert_Deduplicates_InsertDoesNot()
		{
			var tree = CreateTree();

			Assert.IsTrue(tree.TryInsert(5));
			Assert.IsFalse(tree.TryInsert(5));
			Assert.AreEqual(1, tree.Count);

			// Parity: plain Insert does NOT dedup.
			tree.Insert(5);
			Assert.AreEqual(2, tree.Count);
		}

		[Test]
		public void InjectedComparer_OrdersEnumeration()
		{
			var tree = new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				DEFAULT_DEGREE,
				Comparer<int>.Create((a, b) => b.CompareTo(a)));

			foreach (var key in Enumerable.Range(0, 100))
			{
				tree.Insert(key);
			}

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 100).Reverse().ToArray(),
				tree.All.ToArray());
		}
	}
}