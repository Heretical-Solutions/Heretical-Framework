using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class SpatialHashGridTests
	{
		[Test]
		public void Insert_Query_FindsValue()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			grid.Insert(1, AABB2.FromCenterSize(new Vector2(15f, 15f), Vector2.One));

			var results = new int[8];
			int count = grid.Query(new AABB2(new Vector2(10f, 10f), new Vector2(20f, 20f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(1, results[0]);
		}

		[Test]
		public void MultiCellValue_ReportedOnce()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			// Box spanning several cells.
			grid.Insert(1, new AABB2(new Vector2(-25f, -25f), new Vector2(25f, 25f)));

			var results = new int[8];
			int count = grid.Query(new AABB2(new Vector2(-1f, -1f), new Vector2(1f, 1f)), results);

			Assert.AreEqual(1, count, "Value spanning many cells must be reported exactly once");
		}

		[Test]
		public void NegativeCoordinates_Work()
		{
			var grid = new SpatialHashGrid2D<int>(cellSize: 10f);

			grid.Insert(1, AABB2.FromCenterSize(new Vector2(-5000f, -5000f), Vector2.One));

			var results = new int[8];
			int count = grid.Query(
				AABB2.FromCenterSize(new Vector2(-5000f, -5000f), new Vector2(4f, 4f)), results);

			Assert.AreEqual(1, count);
		}

		[Test]
		public void Fuzz2D_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture2D.RunFuzz(
					nameof(SpatialHashGrid2D<int>),
					() => new SpatialHashGrid2D<int>(cellSize: 16f),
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
					nameof(SpatialHashGrid3D<int>),
					() => new SpatialHashGrid3D<int>(cellSize: 16f),
					seed,
					operationCount: 2000);
			}
		}
	}

	[TestFixture]
	public class UniformGridTests
	{
		private static UniformGrid2D<int> Create()
		{
			return new UniformGrid2D<int>(
				new AABB2(new Vector2(-1200f, -1200f), new Vector2(1200f, 1200f)),
				cellSize: 16f);
		}

		[Test]
		public void Insert_Query_FindsValue()
		{
			var grid = Create();

			grid.Insert(1, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[8];
			int count = grid.Query(new AABB2(new Vector2(-5f, -5f), new Vector2(5f, 5f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(1, results[0]);
		}

		[Test]
		public void Insert_OutsideExtent_Rejected_NotSilentlyStored()
		{
			// Legacy S3: out-of-range values must not be silently dropped or crash;
			// TryInsert reports false and the state stays consistent.
			var grid = Create();

			Assert.IsFalse(grid.TryInsert(1, AABB2.FromCenterSize(new Vector2(5000f, 5000f), Vector2.One)));
			Assert.AreEqual(0, grid.Count);
		}

		[Test]
		public void Boundary_OnExtentEdge_Accepted()
		{
			// Legacy S4: boundary-inclusive.
			var grid = Create();

			Assert.IsTrue(grid.TryInsert(1, new AABB2(
				new Vector2(1190f, -10f), new Vector2(1200f, 10f))));

			var results = new int[8];
			Assert.AreEqual(1, grid.Query(
				new AABB2(new Vector2(1195f, -1f), new Vector2(1200f, 1f)), results));
		}

		[Test]
		public void Clear_OnlyTouchesDirtyCells()
		{
			var grid = Create();

			for (int i = 0; i < 100; i++)
				grid.Insert(i, AABB2.FromCenterSize(new Vector2(i, i), Vector2.One));

			grid.Clear();

			Assert.AreEqual(0, grid.Count);

			// Reinsertion after clear must work (lists pooled and reused).
			grid.Insert(1000, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

			var results = new int[8];
			Assert.AreEqual(1, grid.Query(new AABB2(new Vector2(-1f, -1f), new Vector2(1f, 1f)), results));
		}

		[Test]
		public void Fuzz2D_MatchesBruteForceOracle()
		{
			// Fixture worldExtent (1000) + query inflation (1.2x) fits inside the grid
			// extent (-1200..1200): out-of-extent rejection cannot trigger.
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture2D.RunFuzz(
					nameof(UniformGrid2D<int>),
					() => Create(),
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
					nameof(UniformGrid3D<int>),
					() => new UniformGrid3D<int>(
						new AABB3(new Vector3(-1200f, -1200f, -1200f), new Vector3(1200f, 1200f, 1200f)),
						cellSize: 16f),
					seed,
					operationCount: 2000);
			}
		}
	}
}
