using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Node pool recycling: heavy churn at a small degree (constant
	/// splits/merges/borrows — the pool's pop/push path) must keep contents
	/// consistent, and repeated Clear/reuse cycles must keep working.
	/// </summary>
	public class NodePoolRecyclingTests
	{
		[Test]
		public void HeavyChurn_SmallDegree_StaysConsistent()
		{
			// Degree 4 (smallest valid degree): nodes split/merge
			// constantly — heavy node-pool recycling (pop on split, push on
			// merge/clear).
			var tree = new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				4);

			var expected = new HashSet<int>();

			var random = new System.Random(2024);

			for (int cycle = 0; cycle < 30; cycle++)
			{
				for (int i = 0; i < 40; i++)
				{
					int key = random.Next(0, 500);

					if (expected.Add(key))
					{
						tree.Insert(key);
					}
				}

				foreach (var key in expected.Take(15).ToArray())
				{
					Assert.IsTrue(tree.Remove(key));

					expected.Remove(key);
				}

				Assert.AreEqual(expected.Count, tree.Count);

				foreach (var key in expected)
				{
					Assert.IsTrue(
						tree.Search(key),
						$"Key {key} lost across churn cycle {cycle}");
				}

				CollectionAssert.AreEqual(
					expected.OrderBy(key => key).ToArray(),
					tree.All.ToArray(),
					$"Enumeration corrupted across churn cycle {cycle}");
			}
		}

		[Test]
		public void ClearThenReuse_RepeatedCycles_Works()
		{
			var map = new BPlusTreeMap<int, string>(
				new FakeNodePool<BPlusTreeMapNode<int, string>>(),
				4);

			for (int round = 0; round < 5; round++)
			{
				foreach (var key in Enumerable.Range(0, 300))
				{
					map.Insert(key, $"value{key}");
				}

				Assert.AreEqual(300, map.Count);

				map.Clear();

				Assert.AreEqual(0, map.Count);
			}

			// Still functional after repeated clear cycles (root and nodes
			// come back from the pool).
			map.Insert(1, "one");

			Assert.IsTrue(map.Search(1, out var value));
			Assert.AreEqual("one", value);
		}

		[Test]
		public void Dispose_ThenClear_IsUndefinedButDoesNotCorruptOtherTrees()
		{
			// Two independent trees: disposing one must not affect the other
			// (each owns its node pool).
			var first = new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				4);
			var second = new BPlusTree<int>(
				new FakeNodePool<BPlusTreeNode<int>>(),
				4);

			foreach (var key in Enumerable.Range(0, 200))
			{
				first.Insert(key);
				second.Insert(key * 2);
			}

			first.Dispose();

			foreach (var key in Enumerable.Range(0, 200))
			{
				Assert.IsTrue(
					second.Search(key * 2),
					$"Second tree corrupted after first tree's dispose");
			}
		}
	}
}
