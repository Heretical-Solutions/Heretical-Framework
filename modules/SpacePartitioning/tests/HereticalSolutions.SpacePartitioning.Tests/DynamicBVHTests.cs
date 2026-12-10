using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class DynamicBVHTests
	{
		[Test]
		public void Insert_Query_FindsValue()
		{
			var bvh = new DynamicBVH2D<int>();

			bvh.Insert(1, AABB2.FromCenterSize(new Vector2(10f, 10f), Vector2.One));

			var results = new int[8];
			int count = bvh.Query(new AABB2(new Vector2(8f, 8f), new Vector2(12f, 12f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(1, results[0]);
		}

		[Test]
		public void FatBounds_DoNotProduceFalsePositives()
		{
			// Margin = 0.1 fattens leaf bounds; a query just outside the tight box but
			// inside the fat box must NOT report the value.
			var bvh = new DynamicBVH2D<int>(margin: 0.1f);

			bvh.Insert(1, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[8];
			int count = bvh.Query(
				new AABB2(new Vector2(0.55f, 0.55f), new Vector2(0.58f, 0.58f)), results);

			Assert.AreEqual(0, count);
		}

		[Test]
		public void Raycast_ReportsTightBoundsHit()
		{
			var bvh = new DynamicBVH2D<int>();

			bvh.Insert(1, AABB2.FromCenterSize(new Vector2(5f, 0f), Vector2.One));
			bvh.Insert(2, AABB2.FromCenterSize(new Vector2(0f, 50f), Vector2.One));

			var hits = new List<int>();
			var visitor = new CollectRayVisitor { Sink = hits };

			((ISpatialRaycaster<int, AABB2, Vector2>)bvh)
				.Raycast(Vector2.Zero, Vector2.UnitX, 100f, ref visitor);

			Assert.AreEqual(1, hits.Count);
			Assert.AreEqual(1, hits[0]);
		}

		[Test]
		public void KNearest_ReturnsOrderedNearest()
		{
			var bvh = new DynamicBVH2D<int>();

			for (int i = 1; i <= 10; i++)
				bvh.Insert(i, AABB2.FromCenterSize(new Vector2(i * 10f, 0f), Vector2.One));

			var results = new int[3];
			int count = ((ISpatialKNearest<int, AABB2, Vector2>)bvh)
				.KNearest(Vector2.Zero, 3, results);

			Assert.AreEqual(3, count);
			Assert.AreEqual(1, results[0]);
			Assert.AreEqual(2, results[1]);
			Assert.AreEqual(3, results[2]);
		}

		[Test]
		public void KNearest_MatchesBruteForce()
		{
			var random = new System.Random(7);
			var bvh = new DynamicBVH2D<int>();

			var oracle = new Dictionary<int, Vector2>();

			for (int i = 0; i < 200; i++)
			{
				var center = new Vector2(
					(float)random.NextDouble() * 1000f,
					(float)random.NextDouble() * 1000f);

				bvh.Insert(i, AABB2.FromCenterSize(center, Vector2.One));
				oracle.Add(i, center);
			}

			var query = new Vector2(500f, 500f);

			var results = new int[5];
			int count = ((ISpatialKNearest<int, AABB2, Vector2>)bvh)
				.KNearest(query, 5, results);

			Assert.AreEqual(5, count);

			var expected = new List<KeyValuePair<int, float>>();

			foreach (var pair in oracle)
				expected.Add(new KeyValuePair<int, float>(
					pair.Key, Vector2.DistanceSquared(pair.Value, query)));

			expected.Sort((a, b) => a.Value.CompareTo(b.Value));

			for (int i = 0; i < 5; i++)
				Assert.AreEqual(expected[i].Key, results[i], $"rank {i}");
		}

		[Test]
		public void Fuzz2D_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture2D.RunFuzz(
					nameof(DynamicBVH2D<int>),
					() => new DynamicBVH2D<int>(),
					seed,
					operationCount: 2000);
			}
		}

		[Test]
		public void Fuzz3D_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture3D.RunFuzz(
					nameof(DynamicBVH3D<int>),
					() => new DynamicBVH3D<int>(),
					seed,
					operationCount: 2000);
			}
		}

		private struct CollectRayVisitor : ISpatialRaycastVisitor<int, AABB2, Vector2>
		{
			public List<int> Sink;

			public bool Visit(int value, in AABB2 bounds, float t)
			{
				Sink.Add(value);
				return true;
			}
		}
	}
}
