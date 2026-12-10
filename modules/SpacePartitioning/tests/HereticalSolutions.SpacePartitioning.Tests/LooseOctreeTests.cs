using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class LooseOctreeTests
	{
		private static LooseOctree3D<int> Create()
		{
			return new LooseOctree3D<int>(
				new AABB3(new Vector3(-100f, -100f, -100f), new Vector3(100f, 100f, 100f)));
		}

		[Test]
		public void Insert_Query_FindsValue()
		{
			var tree = Create();

			tree.Insert(11, AABB3.FromCenterSize(Vector3.Zero, Vector3.One));

			var results = new int[8];
			int count = tree.Query(
				new AABB3(new Vector3(-5f, -5f, -5f), new Vector3(5f, 5f, 5f)), results);

			Assert.AreEqual(1, count);
			Assert.AreEqual(11, results[0]);
		}

		[Test]
		public void Insert_OutsideRoot_AutoGrows()
		{
			var tree = Create();

			var far = AABB3.FromCenterSize(new Vector3(5000f, -5000f, 5000f), Vector3.One);

			Assert.DoesNotThrow(() => tree.Insert(9, far));

			var results = new int[8];
			Assert.AreEqual(1, tree.Query(far.Expanded(1f), results));
			Assert.AreEqual(9, results[0]);
		}

		[Test]
		public void Fuzz_MatchesBruteForceOracle()
		{
			for (int seed = 1; seed <= 5; seed++)
			{
				SpatialDifferentialFixture3D.RunFuzz(
					nameof(LooseOctree3D<int>),
					() => new LooseOctree3D<int>(
						new AABB3(new Vector3(-50f, -50f, -50f), new Vector3(50f, 50f, 50f))),
					seed,
					operationCount: 2000);
			}
		}
	}
}
