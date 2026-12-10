using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class KDTreeTests
	{
		[Test]
		public void Insert_Query_FindsValue()
		{
			var tree = new KDTree2D<int>();

			tree.Insert(5, AABB2.FromCenterSize(new Vector2(10f, 10f), Vector2.One));

			var results = new int[8];
			int count = tree.Query(new AABB2(new Vector2(8f, 8f), new Vector2(12f, 12f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(5, results[0]);
		}

		[Test]
		public void KNearest_MatchesBruteForce()
		{
			var random = new System.Random(11);
			var tree = new KDTree2D<int>();

			var oracle = new Dictionary<int, Vector2>();

			for (int i = 0; i < 300; i++)
			{
				var center = new Vector2(
					(float)(random.NextDouble() * 2 - 1) * 500f,
					(float)(random.NextDouble() * 2 - 1) * 500f);

				tree.Insert(i, AABB2.FromCenterSize(center, Vector2.One));
				oracle.Add(i, center);
			}

			var query = new Vector2(123f, -45f);

			var results = new int[7];
			int count = ((ISpatialKNearest<int, AABB2, Vector2>)tree).KNearest(query, 7, results);

			Assert.AreEqual(7, count);

			var expected = new List<KeyValuePair<int, float>>();

			foreach (var pair in oracle)
				expected.Add(new KeyValuePair<int, float>(
					pair.Key, Vector2.DistanceSquared(pair.Value, query)));

			expected.Sort((a, b) => a.Value.CompareTo(b.Value));

			for (int i = 0; i < 7; i++)
				Assert.AreEqual(expected[i].Key, results[i], $"rank {i}");
		}

		[Test]
		public void Remove_Rebuilds_ValueGone()
		{
			var tree = new KDTree2D<int>();

			for (int i = 0; i < 50; i++)
				tree.Insert(i, AABB2.FromCenterSize(new Vector2(i * 10f, 0f), Vector2.One));

			Assert.IsTrue(tree.Remove(25));

			var results = new int[64];
			tree.Query(new AABB2(new Vector2(-10f, -10f), new Vector2(600f, 10f)), results);

			foreach (var id in results)
				if (id == 25)
					Assert.IsTrue(false, "Removed value still returned");

			Assert.IsTrue(true);
		}

		[Test]
		public void Fuzz2D_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture2D.RunFuzz(
					nameof(KDTree2D<int>),
					() => new KDTree2D<int>(),
					seed,
					operationCount: 1000); // rebuild-heavy: fewer ops
			}
		}

		[Test]
		public void Fuzz3D_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture3D.RunFuzz(
					nameof(KDTree3D<int>),
					() => new KDTree3D<int>(),
					seed,
					operationCount: 1000);
			}
		}
	}

	[TestFixture]
	public class StaticBVHTests
	{
		private static StaticBVH<int, AABB2, Vector2, AABB2Ops> BuildSet(
			Dictionary<int, AABB2> source)
		{
			var values = new List<int>(source.Keys);
			var bounds = new List<AABB2>(source.Values);

			return StaticBVH<int, AABB2, Vector2, AABB2Ops>.Build(values, bounds);
		}

		[Test]
		public void Build_Query_MatchesSource()
		{
			var random = new System.Random(13);

			var source = new Dictionary<int, AABB2>();

			for (int i = 0; i < 200; i++)
			{
				source.Add(i, SpatialDifferentialFixture2D.RandomBox(random, 500f, 30f));
			}

			var bvh = BuildSet(source);

			Assert.AreEqual(200, bvh.Count);

			// Verify several queries against the oracle.
			for (int q = 0; q < 20; q++)
			{
				var area = SpatialDifferentialFixture2D.RandomBox(random, 500f, 200f);

				var expected = SpatialDifferentialFixture2D.OracleQuery(source, area);

				var actual = new HashSet<int>();
				var visitor = new CollectVisitor { Sink = actual };

				bvh.Query(area, ref visitor);

				Assert.AreEqual(expected.Count, actual.Count, $"query {q} count");
				foreach (var id in expected)
					Assert.IsTrue(actual.Contains(id), $"query {q} missing {id}");
			}
		}

		[Test]
		public void Mutations_Rejected()
		{
			var source = new Dictionary<int, AABB2> { { 1, AABB2.FromCenterSize(Vector2.Zero, Vector2.One) } };
			var bvh = BuildSet(source);

			Assert.IsFalse(bvh.TryInsert(2, AABB2.FromCenterSize(Vector2.One, Vector2.One)));
			Assert.IsFalse(bvh.Remove(1));
			Assert.IsFalse(bvh.Update(1, AABB2.FromCenterSize(Vector2.One, Vector2.One)));

			Assert.Throws<System.NotSupportedException>(
				() => bvh.Insert(2, AABB2.FromCenterSize(Vector2.One, Vector2.One)));
		}

		[Test]
		public void KNearest_MatchesBruteForce()
		{
			var random = new System.Random(17);

			var source = new Dictionary<int, AABB2>();

			for (int i = 0; i < 300; i++)
			{
				var center = new Vector2(
					(float)(random.NextDouble() * 2 - 1) * 400f,
					(float)(random.NextDouble() * 2 - 1) * 400f);

				source.Add(i, AABB2.FromCenterSize(center, Vector2.One));
			}

			var bvh = BuildSet(source);

			var query = new Vector2(10f, 20f);

			var results = new int[5];
			int count = bvh.KNearest(query, 5, results);

			Assert.AreEqual(5, count);

			var expected = new List<KeyValuePair<int, float>>();

			foreach (var pair in source)
				expected.Add(new KeyValuePair<int, float>(
					pair.Key, Vector2.DistanceSquared(pair.Value.Center, query)));

			expected.Sort((a, b) => a.Value.CompareTo(b.Value));

			for (int i = 0; i < 5; i++)
				Assert.AreEqual(expected[i].Key, results[i], $"rank {i}");
		}

		private struct CollectVisitor : ISpatialQueryVisitor<int, AABB2, Vector2>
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
