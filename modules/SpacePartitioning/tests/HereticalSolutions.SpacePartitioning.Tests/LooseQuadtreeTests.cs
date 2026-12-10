using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class LooseQuadtreeTests
	{
		private static LooseQuadtree2D<int> Create()
		{
			return new LooseQuadtree2D<int>(
				new AABB2(new Vector2(-100f, -100f), new Vector2(100f, 100f)));
		}

		[Test]
		public void Insert_Query_FindsValue()
		{
			var tree = Create();

			tree.Insert(7, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[8];
			int count = tree.Query(new AABB2(new Vector2(-5f, -5f), new Vector2(5f, 5f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(7, results[0]);
		}

		[Test]
		public void Insert_Duplicate_Throws_TryInsertFalse()
		{
			var tree = Create();
			var b = AABB2.FromCenterSize(Vector2.Zero, Vector2.One);

			tree.Insert(1, b);

			Assert.Throws<System.InvalidOperationException>(() => tree.Insert(1, b));
			Assert.IsFalse(tree.TryInsert(1, b));
		}

		[Test]
		public void Insert_OutsideRoot_AutoGrows_InsteadOfThrowing()
		{
			// Regression: legacy S2 (GetSuitableNode threw).
			var tree = Create();

			var far = AABB2.FromCenterSize(new Vector2(10000f, 10000f), Vector2.One);

			Assert.DoesNotThrow(() => tree.Insert(42, far));

			// Old values still findable after re-rooting.
			tree.Insert(1, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[8];
			int count = tree.Query(far.Expanded(1f), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(42, results[0]);
		}

		[Test]
		public void Remove_Update_TryGetBounds()
		{
			var tree = Create();

			tree.Insert(3, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			Assert.IsTrue(tree.TryGetBounds(3, out _));

			Assert.IsTrue(tree.Update(3, AABB2.FromCenterSize(new Vector2(50f, 50f), Vector2.One)));

			var near = new int[8];
			Assert.AreEqual(0, tree.Query(new AABB2(new Vector2(-2f, -2f), new Vector2(2f, 2f)), near));

			var far = new int[8];
			Assert.AreEqual(1, tree.Query(
				new AABB2(new Vector2(48f, 48f), new Vector2(52f, 52f)), far));

			Assert.IsTrue(tree.Remove(3));
			Assert.IsFalse(tree.Remove(3));
			Assert.IsFalse(tree.Contains(3));
		}

		[Test]
		public void Clear_Then_Reinsert_Works()
		{
			// Exercises the node free-list: after Clear, nodes are recycled; recycled nodes
			// must not resurrect stale children (legacy defect S5).
			var tree = Create();

			for (int i = 0; i < 64; i++)
				tree.Insert(i, AABB2.FromCenterSize(
					new Vector2(i % 8, i / 8), Vector2.One));

			tree.Clear();

			Assert.AreEqual(0, tree.Count);

			tree.Insert(1000, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[128];
			int count = tree.Query(
				new AABB2(new Vector2(-10f, -10f), new Vector2(10f, 10f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(1000, results[0]);
		}

		[Test]
		public void Value_StraddlingSplitPlane_StaysInParent_StillFound()
		{
			var tree = new LooseQuadtree2D<int>(
				new AABB2(new Vector2(-100f, -100f), new Vector2(100f, 100f)),
				maxValuesPerNode: 1); // force aggressive splitting

			// Box centered on the origin straddles both split planes of the root.
			tree.Insert(5, AABB2.FromCenterSize(Vector2.Zero, new Vector2(4f, 4f)));

			for (int i = 0; i < 16; i++)
				tree.Insert(100 + i, AABB2.FromCenterSize(
					new Vector2(30f + i, 30f + i), Vector2.One));

			var results = new int[64];
			int count = tree.Query(
				new AABB2(new Vector2(-3f, -3f), new Vector2(3f, 3f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(5, results[0]);
		}

		[Test]
		public void Raycast_HitsInPath()
		{
			var tree = Create();

			tree.Insert(1, AABB2.FromCenterSize(new Vector2(5f, 0f), Vector2.One));
			tree.Insert(2, AABB2.FromCenterSize(new Vector2(-5f, 0f), Vector2.One));
			tree.Insert(3, AABB2.FromCenterSize(new Vector2(0f, 50f), Vector2.One));

			var hits = new List<int>();
			var visitor = new CollectRayVisitor { Sink = hits };

			ISpatialRaycaster<int, AABB2, Vector2> raycaster = tree;

			raycaster.Raycast(Vector2.Zero, Vector2.UnitX, 100f, ref visitor);

			Assert.AreEqual(1, hits.Count);
			Assert.AreEqual(1, hits[0]);
		}

		[Test]
		public void Fuzz_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture2D.RunFuzz(
					nameof(LooseQuadtree2D<int>),
					() => new LooseQuadtree2D<int>(
						new AABB2(new Vector2(-50f, -50f), new Vector2(50f, 50f))),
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
