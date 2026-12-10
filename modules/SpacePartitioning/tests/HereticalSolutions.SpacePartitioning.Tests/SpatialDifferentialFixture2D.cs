using System;
using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	/// <summary>
	/// Shared differential test fixture: runs identical seeded random operation sequences
	/// against any 2D spatial index and a brute-force oracle, and asserts equivalence.
	/// </summary>
	public static class SpatialDifferentialFixture2D
	{
		public static void RunFuzz(
			string structureName,
			Func<ISpatialIndex<int, AABB2, System.Numerics.Vector2>> indexFactory,
			int seed,
			int operationCount,
			float worldExtent = 1000f,
			float maxBoxSize = 40f)
		{
			var random = new Random(seed);

			var index = indexFactory();

			// Oracle: id -> bounds.
			var oracle = new Dictionary<int, AABB2>();

			int nextId = 0;
			var liveIds = new List<int>();

			for (int op = 0; op < operationCount; op++)
			{
				double roll = random.NextDouble();

				if (roll < 0.40 || liveIds.Count == 0)
				{
					// Insert
					int id = nextId++;
					var bounds = RandomBox(random, worldExtent, maxBoxSize);

					bool indexResult = index.TryInsert(id, bounds);
					bool oracleResult = !oracle.ContainsKey(id);

					Assert.AreEqual(oracleResult, indexResult,
						$"[{structureName}] seed {seed} op {op}: insert mismatch for id {id}");

					if (oracleResult)
					{
						oracle.Add(id, bounds);
						liveIds.Add(id);
					}
				}
				else if (roll < 0.60)
				{
					// Remove
					int id = liveIds[random.Next(liveIds.Count)];

					bool indexResult = index.Remove(id);
					bool oracleResult = oracle.Remove(id);

					Assert.AreEqual(oracleResult, indexResult,
						$"[{structureName}] seed {seed} op {op}: remove mismatch for id {id}");

					liveIds.Remove(id);
				}
				else if (roll < 0.80)
				{
					// Update (move/resize)
					int id = liveIds[random.Next(liveIds.Count)];
					var bounds = RandomBox(random, worldExtent, maxBoxSize);

					bool indexResult = index.Update(id, bounds);
					bool oracleResult = oracle.ContainsKey(id);

					Assert.AreEqual(oracleResult, indexResult,
						$"[{structureName}] seed {seed} op {op}: update mismatch for id {id}");

					if (oracleResult)
						oracle[id] = bounds;
				}
				else
				{
					// Query
					var area = RandomBox(random, worldExtent * 1.2f, maxBoxSize * 8f);

					var expected = OracleQuery(oracle, area);

					var actual = new HashSet<int>();
					var visitor = new CollectVisitor { Sink = actual };

					index.Query(area, ref visitor);

					Assert.AreEqual(expected.Count, actual.Count,
						$"[{structureName}] seed {seed} op {op}: query count mismatch. " +
						$"Area {area}. Expected {expected.Count}, got {actual.Count}");

					foreach (var id in expected)
						Assert.IsTrue(actual.Contains(id),
							$"[{structureName}] seed {seed} op {op}: query missing id {id}");
				}

				Assert.AreEqual(oracle.Count, index.Count,
					$"[{structureName}] seed {seed} op {op}: Count mismatch");
			}
		}

		public static HashSet<int> OracleQuery(Dictionary<int, AABB2> oracle, in AABB2 area)
		{
			var result = new HashSet<int>();

			foreach (var pair in oracle)
				if (pair.Value.Intersects(area))
					result.Add(pair.Key);

			return result;
		}

		public static AABB2 RandomBox(Random random, float worldExtent, float maxBoxSize)
		{
			float x = (float)(random.NextDouble() * 2.0 - 1.0) * worldExtent;
			float y = (float)(random.NextDouble() * 2.0 - 1.0) * worldExtent;

			float w = (float)(random.NextDouble() * maxBoxSize) + 0.001f;
			float h = (float)(random.NextDouble() * maxBoxSize) + 0.001f;

			var min = new System.Numerics.Vector2(x, y);
			var max = new System.Numerics.Vector2(x + w, y + h);

			return new AABB2(min, max);
		}

		private struct CollectVisitor
			: ISpatialQueryVisitor<int, AABB2, System.Numerics.Vector2>
		{
			public HashSet<int> Sink;

			public bool Visit(int value, in AABB2 bounds)
			{
				Sink.Add(value);
				return true;
			}
		}
	}
}
