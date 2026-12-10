using System;
using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	/// <summary>
	/// 3D counterpart of SpatialDifferentialFixture2D.
	/// </summary>
	public static class SpatialDifferentialFixture3D
	{
		public static void RunFuzz(
			string structureName,
			Func<ISpatialIndex<int, AABB3, Vector3>> indexFactory,
			int seed,
			int operationCount,
			float worldExtent = 1000f,
			float maxBoxSize = 40f)
		{
			var random = new Random(seed);

			var index = indexFactory();

			var oracle = new Dictionary<int, AABB3>();

			int nextId = 0;
			var liveIds = new List<int>();

			for (int op = 0; op < operationCount; op++)
			{
				double roll = random.NextDouble();

				if (roll < 0.40 || liveIds.Count == 0)
				{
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
					int id = liveIds[random.Next(liveIds.Count)];

					bool indexResult = index.Remove(id);
					bool oracleResult = oracle.Remove(id);

					Assert.AreEqual(oracleResult, indexResult,
						$"[{structureName}] seed {seed} op {op}: remove mismatch for id {id}");

					liveIds.Remove(id);
				}
				else if (roll < 0.80)
				{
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
					var area = RandomBox(random, worldExtent * 1.2f, maxBoxSize * 8f);

					var expected = OracleQuery(oracle, area);

					var actual = new HashSet<int>();
					var visitor = new CollectVisitor { Sink = actual };

					index.Query(area, ref visitor);

					Assert.AreEqual(expected.Count, actual.Count,
						$"[{structureName}] seed {seed} op {op}: query count mismatch");

					foreach (var id in expected)
						Assert.IsTrue(actual.Contains(id),
							$"[{structureName}] seed {seed} op {op}: query missing id {id}");
				}

				Assert.AreEqual(oracle.Count, index.Count,
					$"[{structureName}] seed {seed} op {op}: Count mismatch");
			}
		}

		public static HashSet<int> OracleQuery(Dictionary<int, AABB3> oracle, in AABB3 area)
		{
			var result = new HashSet<int>();

			foreach (var pair in oracle)
				if (pair.Value.Intersects(area))
					result.Add(pair.Key);

			return result;
		}

		public static AABB3 RandomBox(Random random, float worldExtent, float maxBoxSize)
		{
			Vector3 min = new Vector3(
				(float)(random.NextDouble() * 2.0 - 1.0) * worldExtent,
				(float)(random.NextDouble() * 2.0 - 1.0) * worldExtent,
				(float)(random.NextDouble() * 2.0 - 1.0) * worldExtent);

			Vector3 size = new Vector3(
				(float)(random.NextDouble() * maxBoxSize) + 0.001f,
				(float)(random.NextDouble() * maxBoxSize) + 0.001f,
				(float)(random.NextDouble() * maxBoxSize) + 0.001f);

			return new AABB3(min, min + size);
		}

		private struct CollectVisitor : ISpatialQueryVisitor<int, AABB3, Vector3>
		{
			public HashSet<int> Sink;

			public bool Visit(int value, in AABB3 bounds)
			{
				Sink.Add(value);
				return true;
			}
		}
	}
}
