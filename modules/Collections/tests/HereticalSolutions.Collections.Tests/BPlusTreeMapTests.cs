using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Direct tests for <see cref="BPlusTreeMap{TKey, TValue}"/> (map
	/// variant), ported from the V1 tests pinning the 2026-07-29 B+
	/// rewrite (values pinned to keys across splits). Must stay green
	/// against V2 — plus V2-only additions: TryInsert, injected comparer.
	/// </summary>

	/// <summary>
	/// Direct tests for <see cref="BPlusTreeMap{TKey, TValue}"/> (map
	/// variant), targeting the defect family fixed in the 2026-07-29 B+
	/// rewrite — in particular values staying pinned to their keys across
	/// splits.
	/// </summary>
	[TestFixture]
	public class BPlusTreeMapTests
	{
		private const int DEFAULT_DEGREE = 32;

		private static IBPlusTreeMap<int, string> CreateMap()
		{
			return new BPlusTreeMap<int, string>(
				new FakeNodePool<BPlusTreeMapNode<int, string>>(),
				DEFAULT_DEGREE);
		}

		[Test]
		public void Search_AfterBulkInsert_FindsEveryKeyWithItsValue()
		{
			var map = CreateMap();

			foreach (var key in Enumerable.Range(0, 500))
			{
				map.Insert(key, $"value{key}");
			}

			foreach (var key in Enumerable.Range(0, 500))
			{
				Assert.IsTrue(
					map.Search(key, out var value),
					$"Key {key} must be found after splits");

				Assert.AreEqual(
					$"value{key}",
					value,
					$"Value must stay pinned to key {key}");
			}
		}

		[Test]
		public void Search_OnMisses_ReturnsFalse()
		{
			var map = CreateMap();

			foreach (var key in Enumerable.Range(0, 200).Select(i => i * 2))
			{
				map.Insert(key, $"value{key}");
			}

			Assert.IsFalse(map.Search(-1, out _), "Below min");
			Assert.IsFalse(map.Search(101, out _), "Between present keys");
			Assert.IsFalse(map.Search(10_000, out _), "Above max");
		}

		[Test]
		public void Count_ExactAcrossInsertAndRemove()
		{
			var map = CreateMap();

			foreach (var key in Enumerable.Range(0, 500))
			{
				map.Insert(key, $"value{key}");
			}

			Assert.AreEqual(500, map.Count);

			foreach (var key in Enumerable.Range(0, 500).Where(i => i % 2 == 0))
			{
				Assert.IsTrue(map.Remove(key));
			}

			Assert.AreEqual(250, map.Count);

			foreach (var key in Enumerable.Range(0, 500).Where(i => i % 2 != 0))
			{
				Assert.IsTrue(map.Remove(key));
			}

			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void AllKeys_AscendingAndComplete_AllValuesTravelWithKeys()
		{
			var map = CreateMap();

			var shuffleRandom = new Random(999);

			var shuffled = Enumerable.Range(0, 500)
				.OrderBy(_ => shuffleRandom.Next())
				.ToArray();

			foreach (var key in shuffled)
			{
				map.Insert(key, $"value{key}");
			}

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 500).ToArray(),
				map.AllKeys.ToArray());

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 500)
				.Select(key => $"value{key}")
				.ToArray(),
				map.AllValues.ToArray(),
				"Values must enumerate in the same (ascending-key) order");
		}

		[Test]
		public void Remove_InRandomOrder_KeepsRestIntact()
		{
			var map = CreateMap();

			var remaining = new Dictionary<int, string>();

			foreach (var key in Enumerable.Range(0, 500))
			{
				map.Insert(key, $"value{key}");

				remaining.Add(key, $"value{key}");
			}

			var removalRandom = new Random(31337);

			var removalOrder = Enumerable.Range(0, 500)
				.OrderBy(_ => removalRandom.Next())
				.ToArray();

			foreach (var key in removalOrder)
			{
				Assert.IsTrue(map.Remove(key));

				remaining.Remove(key);
			}

			Assert.AreEqual(0, map.Count);

			foreach (var key in removalOrder.Take(100))
			{
				Assert.IsFalse(map.Search(key, out _));
			}
		}

		[Test]
		public void Churn_KeepsContentsConsistent()
		{
			var map = CreateMap();

			var expected = new Dictionary<int, string>();

			var random = new Random(4242);

			for (int cycle = 0; cycle < 20; cycle++)
			{
				for (int i = 0; i < 50; i++)
				{
					int key = random.Next(0, 1000);

					if (!expected.ContainsKey(key))
					{
						expected.Add(key, $"value{key}");

						map.Insert(key, $"value{key}");
					}
				}

				foreach (var key in expected.Keys.Take(20).ToArray())
				{
					Assert.IsTrue(map.Remove(key));

					expected.Remove(key);
				}

				Assert.AreEqual(expected.Count, map.Count);

				foreach (var pair in expected)
				{
					Assert.IsTrue(
						map.Search(pair.Key, out var value),
						$"Key {pair.Key} must be found");

					Assert.AreEqual(pair.Value, value);
				}
			}
		}

		[Test]
		public void Clear_OnPopulatedTree_WorksAndTreeIsReusable()
		{
			var map = CreateMap();

			foreach (var key in Enumerable.Range(0, 500))
			{
				map.Insert(key, $"value{key}");
			}

			Assert.DoesNotThrow(() => map.Clear());

			Assert.AreEqual(0, map.Count);
			Assert.IsFalse(map.Search(42, out _));

			foreach (var key in Enumerable.Range(0, 100))
			{
				map.Insert(key, $"value{key}");
			}

			Assert.AreEqual(100, map.Count);
			Assert.IsTrue(map.Search(42, out var value));
			Assert.AreEqual("value42", value);
		}

		[Test]
		public void TryInsert_Deduplicates_KeepsOriginalValue()
		{
			var map = CreateMap();

			Assert.IsTrue(map.TryInsert(5, "first"));
			Assert.IsFalse(map.TryInsert(5, "second"));

			Assert.IsTrue(map.Search(5, out var value));
			Assert.AreEqual("first", value);
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void InjectedComparer_OrdersKeysAndValues()
		{
			var map = new BPlusTreeMap<int, string>(
				new FakeNodePool<BPlusTreeMapNode<int, string>>(),
				DEFAULT_DEGREE,
				Comparer<int>.Create((a, b) => b.CompareTo(a)));

			foreach (var key in Enumerable.Range(0, 100))
			{
				map.Insert(key, $"value{key}");
			}

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 100).Reverse().ToArray(),
				map.AllKeys.ToArray());

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 100).Reverse().Select(k => $"value{k}").ToArray(),
				map.AllValues.ToArray());
		}
	}
}