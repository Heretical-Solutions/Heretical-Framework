using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	/// <summary>
	/// Shared helpers for grid query regressions: a brute-force intersection oracle
	/// and a result-slice extractor for the buffer-based query overload.
	/// </summary>
	public static class GridQueryTestHelpers
	{
		public static int[] Oracle(Dictionary<int, AABB2> records, AABB2 area)
		{
			var hits = new List<int>();

			foreach (var pair in records)
			{
				if (pair.Value.Intersects(area))
					hits.Add(pair.Key);
			}

			return hits.ToArray();
		}

		public static int[] First(int count, int[] results)
		{
			var taken = new int[count];
			Array.Copy(results, taken, count);
			return taken;
		}
	}

	/// <summary>
	/// Query-stamp lifecycle regressions for the spatial hash grid: the wrap-boundary
	/// stamp collision, post-wrap epoch correctness, and non-overflow dedup pins.
	/// The private query stamp is driven through its natural boundary value via
	/// reflection so the wrap is exercised deterministically without running billions
	/// of queries.
	/// </summary>
	[TestFixture]
	public class SpatialHashGridStampTests
	{
		private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

		private static void SetQueryStamp(object grid, int value)
		{
			for (Type current = grid.GetType(); current != null; current = current.BaseType)
			{
				FieldInfo field = current.GetField("queryStamp", PrivateInstance);

				if (field != null)
				{
					field.SetValue(grid, value);
					return;
				}
			}

			throw new InvalidOperationException(
				$"Field 'queryStamp' not found on '{grid.GetType()}'.");
		}

		[Test]
		public void QueryStamp_WrapCollision_StillReportsIntersectingRecord()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);
			grid.Insert(1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));

			var area = new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f));
			var results = new int[8];

			// First query at the wrap boundary: the record takes the new stamp.
			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(area, results));

			// Re-enter the wrap boundary while the record still holds the previous
			// cycle's stamp. The query stamp must not collide with it and skip the
			// record even though it intersects the query area.
			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(area, results),
				"A query at the wrap boundary must not skip an intersecting record whose stale stamp collides with the wrapped stamp");
		}

		[Test]
		public void QueryStamp_WrapCollision_ReportsAllIntersectingRecords()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);
			grid.Insert(1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));
			grid.Insert(2, new AABB2(new Vector2(100f, 100f), new Vector2(110f, 110f)));

			var nearArea = new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f));
			var farArea = new AABB2(new Vector2(100f, 100f), new Vector2(110f, 110f));
			var results = new int[8];

			// Stamp the far record in a normal query, then drive the near record
			// through the wrap boundary.
			Assert.AreEqual(1, grid.Query(farArea, results));

			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(nearArea, results));

			// Boundary query covering both records: the far record's stamp is stale
			// but was not refreshed by the wrap query, so the reset must clear it too;
			// otherwise it collides with the restarted cycle stamp.
			SetQueryStamp(grid, int.MaxValue);
			int count = grid.Query(new AABB2(new Vector2(0f, 0f), new Vector2(110f, 110f)), results);

			Assert.AreEqual(2, count,
				"The wrap-boundary query must report every intersecting record, including records whose stale stamps the wrap query did not refresh");
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));
		}

		[Test]
		public void QueryStamp_AfterWrap_SubsequentQueriesDedupAndSkipNothing()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);
			grid.Insert(1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));
			grid.Insert(2, new AABB2(new Vector2(5f, 5f), new Vector2(15f, 15f)));
			grid.Insert(3, new AABB2(new Vector2(100f, 100f), new Vector2(110f, 110f)));

			var nearArea = new AABB2(new Vector2(0f, 0f), new Vector2(4f, 4f));
			var bothArea = new AABB2(new Vector2(0f, 0f), new Vector2(15f, 15f));
			var allArea = new AABB2(new Vector2(0f, 0f), new Vector2(110f, 110f));
			var results = new int[8];

			// Wrap query intersecting record 1 only (record 2 shares its cells but is
			// disjoint from the area, so it is visited, filtered, and stamped without
			// being reported).
			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(nearArea, results));

			// Boundary query covering records 1 and 2 (record 2 spans four cells).
			SetQueryStamp(grid, int.MaxValue);
			int count = grid.Query(bothArea, results);
			Assert.AreEqual(2, count,
				"The wrap-boundary query must report every intersecting record exactly once");
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));

			// Subsequent queries in the restarted cycle: stamps climb normally and
			// every query still reports the full set exactly once.
			count = grid.Query(bothArea, results);
			Assert.AreEqual(2, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));

			count = grid.Query(bothArea, results);
			Assert.AreEqual(2, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));

			// A second wrap boundary must reset again and keep every record findable.
			SetQueryStamp(grid, int.MaxValue);
			count = grid.Query(allArea, results);
			Assert.AreEqual(3, count,
				"The second wrap-boundary query must reset every stamp and report all records");
			CollectionAssert.AreEquivalent(
				new[] { 1, 2, 3 },
				GridQueryTestHelpers.First(count, results));

			count = grid.Query(allArea, results);
			Assert.AreEqual(3, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2, 3 },
				GridQueryTestHelpers.First(count, results));
		}

		[Test]
		public void QueryStamp_WrapCollision3D_StillReportsIntersectingRecord()
		{
			var grid = new SpatialHashGrid3D<int>(cellSize: 10f);
			grid.Insert(1, new AABB3(new Vector3(0f, 0f, 0f), new Vector3(10f, 10f, 10f)));

			var area = new AABB3(new Vector3(0f, 0f, 0f), new Vector3(10f, 10f, 10f));
			var results = new int[8];

			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(area, results));

			SetQueryStamp(grid, int.MaxValue);
			Assert.AreEqual(1, grid.Query(area, results),
				"The 3D grid must apply the same wrap-boundary stamp reset as the 2D grid");
		}

		[Test]
		public void Query_DedupUnchanged_RepeatedQueriesRestampCorrectly()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			// Record 1 spans nine cells; record 2 spans four.
			grid.Insert(1, new AABB2(new Vector2(-5f, -5f), new Vector2(15f, 15f)));
			grid.Insert(2, new AABB2(new Vector2(5f, 5f), new Vector2(15f, 15f)));

			var area = new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f));
			var results = new int[8];

			int count = grid.Query(area, results);
			Assert.AreEqual(2, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));

			// Repeated queries must keep reporting each record exactly once.
			count = grid.Query(area, results);
			Assert.AreEqual(2, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));

			// A disjoint query reports nothing and must not disturb later queries.
			var disjoint = new AABB2(new Vector2(100f, 100f), new Vector2(110f, 110f));
			Assert.AreEqual(0, grid.Query(disjoint, results));

			count = grid.Query(area, results);
			Assert.AreEqual(2, count);
			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				GridQueryTestHelpers.First(count, results));
		}

		[Test]
		public void Query_EarlyOut_StopsTraversalAndLeavesFollowingQueriesUnaffected()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);
			grid.Insert(1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));
			grid.Insert(2, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));
			grid.Insert(3, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)));

			var area = new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f));
			var visitor = new StopAfterFirstVisitor();

			grid.Query(area, ref visitor);

			Assert.AreEqual(1, visitor.Visited,
				"Returning false from the visitor must stop the query after the first visit");
			Assert.AreEqual(3, grid.Count);

			var results = new int[8];
			int count = grid.Query(area, results);

			Assert.AreEqual(3, count,
				"The query following an early-out must still report every record");
			CollectionAssert.AreEquivalent(
				new[] { 1, 2, 3 },
				GridQueryTestHelpers.First(count, results));
		}

		[Test]
		public void Query_CellBoundaryRecords_ReturnExactCompleteSet()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			// Records aligned exactly to cell boundaries, including edge and corner
			// contact on every side of the query areas.
			var records = new Dictionary<int, AABB2>
			{
				{ 1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)) },
				{ 2, new AABB2(new Vector2(10f, 0f), new Vector2(20f, 10f)) },
				{ 3, new AABB2(new Vector2(-10f, 0f), new Vector2(0f, 10f)) },
				{ 4, new AABB2(new Vector2(0f, -10f), new Vector2(10f, 0f)) },
				{ 5, new AABB2(new Vector2(20f, 20f), new Vector2(30f, 30f)) },
			};

			foreach (var pair in records)
				grid.Insert(pair.Key, pair.Value);

			var results = new int[8];

			var areaA = new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f));
			int countA = grid.Query(areaA, results);

			CollectionAssert.AreEquivalent(
				GridQueryTestHelpers.Oracle(records, areaA),
				GridQueryTestHelpers.First(countA, results));
			Assert.AreEqual(4, countA,
				"A boundary-aligned query must report every edge- and corner-touching record exactly once");

			var areaB = new AABB2(new Vector2(10f, 10f), new Vector2(20f, 20f));
			int countB = grid.Query(areaB, results);

			CollectionAssert.AreEquivalent(
				GridQueryTestHelpers.Oracle(records, areaB),
				GridQueryTestHelpers.First(countB, results));
			Assert.AreEqual(3, countB,
				"The second boundary query must report the corner-touching records exactly once");
		}

		[Test]
		public void Query_OverhangingArea_ReturnsExactIntersectingSet()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			var records = new Dictionary<int, AABB2>
			{
				{ 1, new AABB2(new Vector2(0f, 0f), new Vector2(10f, 10f)) },
				{ 2, new AABB2(new Vector2(20f, 10f), new Vector2(30f, 20f)) },
				{ 3, new AABB2(new Vector2(10f, 10f), new Vector2(20f, 20f)) },
				{ 4, new AABB2(new Vector2(-20f, -20f), new Vector2(-10f, -10f)) },
				{ 5, new AABB2(new Vector2(10f, 15f), new Vector2(20f, 25f)) },
				{ 6, new AABB2(new Vector2(30f, 5f), new Vector2(40f, 15f)) },
			};

			foreach (var pair in records)
				grid.Insert(pair.Key, pair.Value);

			// The query overhangs six cells; record 3 spans four of them and must be
			// deduplicated to a single report.
			var area = new AABB2(new Vector2(5f, 5f), new Vector2(25f, 15f));
			var results = new int[8];
			int count = grid.Query(area, results);

			CollectionAssert.AreEquivalent(
				GridQueryTestHelpers.Oracle(records, area),
				GridQueryTestHelpers.First(count, results));
			Assert.AreEqual(4, count,
				"An overhanging query must report the exact intersecting set with no duplicates or omissions");
		}

		private struct StopAfterFirstVisitor : ISpatialQueryVisitor<int, AABB2, Vector2>
		{
			public int Visited;

			public bool Visit(int value, in AABB2 bounds)
			{
				Visited++;
				return false;
			}
		}
	}

	/// <summary>
	/// Boundary-inclusive cell mapping and overhang coverage for the bounded uniform
	/// grid, validated against the brute-force intersection oracle.
	/// </summary>
	[TestFixture]
	public class UniformGridBoundaryOverhangTests
	{
		private static UniformGrid2D<int> Create()
		{
			return new UniformGrid2D<int>(
				new AABB2(new Vector2(-32f, -32f), new Vector2(32f, 32f)),
				cellSize: 16f);
		}

		[Test]
		public void ExtentEdgeBoundaryRecords_ExactCompleteSet()
		{
			var grid = Create();

			var records = new Dictionary<int, AABB2>
			{
				{ 1, new AABB2(new Vector2(-32f, -32f), new Vector2(-16f, -16f)) },
				{ 2, new AABB2(new Vector2(-16f, -16f), new Vector2(0f, 0f)) },
				{ 3, new AABB2(new Vector2(0f, 0f), new Vector2(16f, 16f)) },
				{ 4, new AABB2(new Vector2(-32f, -32f), new Vector2(-24f, -24f)) },
			};

			foreach (var pair in records)
				Assert.IsTrue(grid.TryInsert(pair.Key, pair.Value));

			var area = new AABB2(new Vector2(-32f, -32f), new Vector2(-16f, -16f));
			var results = new int[8];
			int count = grid.Query(area, results);

			CollectionAssert.AreEquivalent(
				GridQueryTestHelpers.Oracle(records, area),
				GridQueryTestHelpers.First(count, results));
			Assert.AreEqual(3, count,
				"Extent-edge boundary records must be reported exactly, including corner contact");
		}

		[Test]
		public void OverhangingQueryArea_MatchesExactIntersectionOracle()
		{
			var grid = Create();

			var records = new Dictionary<int, AABB2>
			{
				{ 1, new AABB2(new Vector2(-16f, -16f), new Vector2(0f, 0f)) },
				{ 2, new AABB2(new Vector2(24f, -16f), new Vector2(40f, 0f)) },
				{ 3, new AABB2(new Vector2(8f, 8f), new Vector2(24f, 24f)) },
				{ 4, new AABB2(new Vector2(-32f, -32f), new Vector2(-24f, -24f)) },
				{ 5, new AABB2(new Vector2(16f, 16f), new Vector2(32f, 32f)) },
			};

			foreach (var pair in records)
				Assert.IsTrue(grid.TryInsert(pair.Key, pair.Value));

			// The query overhangs six cells (x 1..3, y 1..2); record 1 spans four of
			// them and must be deduplicated to a single report.
			var area = new AABB2(new Vector2(-8f, -8f), new Vector2(24f, 8f));
			var results = new int[8];
			int count = grid.Query(area, results);

			CollectionAssert.AreEquivalent(
				GridQueryTestHelpers.Oracle(records, area),
				GridQueryTestHelpers.First(count, results));
			Assert.AreEqual(3, count,
				"An overhanging uniform-grid query must report the exact intersecting set with no duplicates or omissions");
		}
	}
}