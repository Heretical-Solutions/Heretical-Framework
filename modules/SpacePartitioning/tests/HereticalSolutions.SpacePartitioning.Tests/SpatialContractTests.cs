using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.SpacePartitioning.Tests
{
	[TestFixture]
	public class SpatialContractTests
	{
		private static AABB2 Box2(float x, float y)
			=> AABB2.FromCenterSize(new Vector2(x, y), Vector2.One);

		private static AABB3 Box3(float x, float y, float z = 0f)
			=> AABB3.FromCenterSize(new Vector3(x, y, z), Vector3.One);

		private static readonly AABB2 All2 =
			new AABB2(new Vector2(-1000f, -1000f), new Vector2(1000f, 1000f));

		private static readonly AABB3 All3 =
			new AABB3(new Vector3(-1000f, -1000f, -1000f), new Vector3(1000f, 1000f, 1000f));

		[Test]
		public void LooseQuadtree_QueryEarlyOut_StopsEntireTraversal()
		{
			var tree = new LooseQuadtree2D<int>(All2, maxValuesPerNode: 1);
			Populate2D(tree);
			var visitor = new FirstOnlyQuery2D();
			tree.Query(All2, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void LooseOctree_QueryEarlyOut_StopsEntireTraversal()
		{
			var tree = new LooseOctree3D<int>(All3, maxValuesPerNode: 1);
			Populate3D(tree);
			var visitor = new FirstOnlyQuery3D();
			tree.Query(All3, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void KDTree2D_QueryEarlyOut_StopsEntireTraversal()
		{
			var tree = new KDTree2D<int>(leafSize: 1);
			Populate2D(tree);
			var visitor = new FirstOnlyQuery2D();
			tree.Query(All2, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void KDTree3D_QueryEarlyOut_StopsEntireTraversal()
		{
			var tree = new KDTree3D<int>(leafSize: 1);
			Populate3D(tree);
			var visitor = new FirstOnlyQuery3D();
			tree.Query(All3, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void LooseQuadtree_RaycastEarlyOut_StopsEntireTraversal()
		{
			var tree = new LooseQuadtree2D<int>(All2, maxValuesPerNode: 1);
			Populate2D(tree);
			var visitor = new FirstOnlyRay2D();
			tree.Raycast(new Vector2(-100f, 0f), Vector2.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void LooseOctree_RaycastEarlyOut_StopsEntireTraversal()
		{
			var tree = new LooseOctree3D<int>(All3, maxValuesPerNode: 1);
			Populate3D(tree);
			var visitor = new FirstOnlyRay3D();
			tree.Raycast(new Vector3(-100f, 0f, 0f), Vector3.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void KDTree2D_RaycastEarlyOut_StopsEntireTraversal()
		{
			var tree = new KDTree2D<int>(leafSize: 1);
			Populate2D(tree);
			var visitor = new FirstOnlyRay2D();
			tree.Raycast(new Vector2(-100f, 0f), Vector2.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void KDTree3D_RaycastEarlyOut_StopsEntireTraversal()
		{
			var tree = new KDTree3D<int>(leafSize: 1);
			Populate3D(tree);
			var visitor = new FirstOnlyRay3D();
			tree.Raycast(new Vector3(-100f, 0f, 0f), Vector3.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
		}

		[Test]
		public void StaticBVH2D_QueryRejectsClear_AndReleasesGuard()
		{
			var bvh = Build2D();
			var visitor = new ClearQuery2D { Index = bvh };
			bvh.Query(All2, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
			Assert.IsInstanceOf<InvalidOperationException>(visitor.Exception);
			Assert.AreEqual(4, bvh.Count);
			bvh.Clear();
			Assert.AreEqual(0, bvh.Count);
		}

		[Test]
		public void StaticBVH3D_QueryRejectsClear_AndReleasesGuard()
		{
			var bvh = Build3D();
			var visitor = new ClearQuery3D { Index = bvh };
			bvh.Query(All3, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
			Assert.IsInstanceOf<InvalidOperationException>(visitor.Exception);
			Assert.AreEqual(4, bvh.Count);
			bvh.Clear();
			Assert.AreEqual(0, bvh.Count);
		}

		[Test]
		public void StaticBVH2D_RaycastRejectsClear_AndReleasesGuard()
		{
			var bvh = Build2D();
			var visitor = new ClearRay2D { Index = bvh };
			bvh.Raycast(new Vector2(-100f, 0f), Vector2.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
			Assert.IsInstanceOf<InvalidOperationException>(visitor.Exception);
			Assert.AreEqual(4, bvh.Count);
			bvh.Clear();
			Assert.AreEqual(0, bvh.Count);
		}

		[Test]
		public void StaticBVH3D_RaycastRejectsClear_AndReleasesGuard()
		{
			var bvh = Build3D();
			var visitor = new ClearRay3D { Index = bvh };
			bvh.Raycast(new Vector3(-100f, 0f, 0f), Vector3.UnitX, 200f, ref visitor);
			Assert.AreEqual(1, visitor.Visits);
			Assert.IsInstanceOf<InvalidOperationException>(visitor.Exception);
			Assert.AreEqual(4, bvh.Count);
			bvh.Clear();
			Assert.AreEqual(0, bvh.Count);
		}

		[Test]
		public void StaticBVH_EmptyBuildSupportsQueryAndClear()
		{
			var bvh = SpacePartitioningFactory.BuildStaticBVH2D<int>(
				Array.Empty<int>(), Array.Empty<AABB2>());
			Assert.AreEqual(0, bvh.Count);
			Assert.AreEqual(0, bvh.Query(All2, new int[1]));
			bvh.Clear();
			Assert.AreEqual(0, bvh.Count);
		}

		[Test]
		public void StaticBVH_BuildRejectsNullAndMismatchedInputs()
		{
			Assert.Throws<ArgumentException>(() =>
				SpacePartitioningFactory.BuildStaticBVH2D<int>(null, Array.Empty<AABB2>()));
			Assert.Throws<ArgumentException>(() =>
				SpacePartitioningFactory.BuildStaticBVH2D(new[] { 1 }, Array.Empty<AABB2>()));
		}

		[Test]
		public void StaticBVH_BuildRejectsDuplicateValues()
		{
			Assert.Throws<InvalidOperationException>(() =>
				SpacePartitioningFactory.BuildStaticBVH2D(
					new[] { 1, 1 }, new[] { Box2(0f, 0f), Box2(2f, 0f) }));
		}

		[Test]
		public void StaticBVH_EqualCentroidsRemainQueryable()
		{
			var values = new[] { 1, 2, 3, 4, 5, 6 };
			var bounds = new AABB2[values.Length];
			for (int i = 0; i < bounds.Length; i++)
				bounds[i] = Box2(0f, 0f);
			var bvh = SpacePartitioningFactory.BuildStaticBVH2D(values, bounds, maxLeafSize: 1);
			var results = new int[values.Length];
			Assert.AreEqual(values.Length, bvh.Query(All2, results));
			CollectionAssert.AreEquivalent(values, results);
		}

		[Test]
		public void StaticBVH_SingleValueRemainsQueryable()
		{
			var bvh = SpacePartitioningFactory.BuildStaticBVH2D(
				new[] { 42 }, new[] { Box2(1f, 0f) });
			var results = new int[1];
			Assert.AreEqual(1, bvh.Query(All2, results));
			Assert.AreEqual(42, results[0]);
		}

		[Test]
		public void Factory_ReturnsUsableStructures()
		{
			Assert.IsNotNull(SpacePartitioningFactory.CreateLooseQuadtree<int>(All2));
			Assert.IsNotNull(SpacePartitioningFactory.CreateLooseOctree<int>(All3));
			Assert.IsNotNull(SpacePartitioningFactory.CreateDynamicBVH2D<int>());
			Assert.IsNotNull(SpacePartitioningFactory.CreateDynamicBVH3D<int>());
			Assert.IsNotNull(SpacePartitioningFactory.CreateSpatialHashGrid2D<int>(1f));
			Assert.IsNotNull(SpacePartitioningFactory.CreateSpatialHashGrid3D<int>(1f));
			Assert.IsNotNull(SpacePartitioningFactory.CreateUniformGrid2D<int>(
				new AABB2(new Vector2(-10f, -10f), new Vector2(10f, 10f)), 1f));
			Assert.IsNotNull(SpacePartitioningFactory.CreateUniformGrid3D<int>(
				new AABB3(new Vector3(-10f, -10f, -10f), new Vector3(10f, 10f, 10f)), 1f));
			Assert.IsNotNull(SpacePartitioningFactory.CreateKDTree2D<int>());
			Assert.IsNotNull(SpacePartitioningFactory.CreateKDTree3D<int>());
			Assert.IsNotNull(SpacePartitioningFactory.BuildStaticBVH2D<int>(
				Array.Empty<int>(), Array.Empty<AABB2>()));
			Assert.IsNotNull(SpacePartitioningFactory.BuildStaticBVH3D<int>(
				Array.Empty<int>(), Array.Empty<AABB3>()));

			var tree = SpacePartitioningFactory.CreateLooseQuadtree<int>(All2);
			tree.Insert(1, Box2(0f, 0f));
			Assert.IsTrue(tree.Contains(1));
		}

		[Test]
		public void SpatialSort_SortsCapturedValuesAndBoundsStably()
		{
			var values = new[] { 1, 2, 3 };
			var bounds = new[] { Box2(5f, 0f), Box2(1f, 0f), Box2(1f, 0f) };
			SpatialSort.ByDistanceSquared(
				Vector2.Zero, values, bounds, values.Length, new AABB2Ops());
			CollectionAssert.AreEqual(new[] { 2, 3, 1 }, values);
			Assert.AreEqual(Box2(1f, 0f), bounds[0]);
			Assert.AreEqual(Box2(1f, 0f), bounds[1]);
			Assert.AreEqual(Box2(5f, 0f), bounds[2]);
		}

		[Test]
		public void SpatialSort_CanRefetchBoundsFromIndex()
		{
			var index = new DynamicBVH2D<int>();
			index.Insert(1, Box2(5f, 0f));
			index.Insert(2, Box2(1f, 0f));
			index.Insert(3, Box2(3f, 0f));
			var values = new[] { 1, 2, 3 };
			SpatialSort.ByDistanceSquared(
				Vector2.Zero, values, values.Length, index, new AABB2Ops());
			CollectionAssert.AreEqual(new[] { 2, 3, 1 }, values);
		}

		private static void Populate2D(ISpatialIndex<int, AABB2, Vector2> index)
		{
			for (int i = 0; i < 16; i++)
				index.Insert(i, Box2(-30f + i * 4f, 0f));
		}

		private static void Populate3D(ISpatialIndex<int, AABB3, Vector3> index)
		{
			for (int i = 0; i < 16; i++)
				index.Insert(i, Box3(-30f + i * 4f, 0f));
		}

		private static StaticBVH<int, AABB2, Vector2, AABB2Ops> Build2D()
			=> SpacePartitioningFactory.BuildStaticBVH2D(
				new[] { 1, 2, 3, 4 },
				new[] { Box2(-6f, 0f), Box2(-2f, 0f), Box2(2f, 0f), Box2(6f, 0f) },
				maxLeafSize: 1);

		private static StaticBVH<int, AABB3, Vector3, AABB3Ops> Build3D()
			=> SpacePartitioningFactory.BuildStaticBVH3D(
				new[] { 1, 2, 3, 4 },
				new[] { Box3(-6f, 0f), Box3(-2f, 0f), Box3(2f, 0f), Box3(6f, 0f) },
				maxLeafSize: 1);

		private struct FirstOnlyQuery2D : ISpatialQueryVisitor<int, AABB2, Vector2>
		{
			public int Visits;
			public bool Visit(int value, in AABB2 bounds) { Visits++; return false; }
		}

		private struct FirstOnlyQuery3D : ISpatialQueryVisitor<int, AABB3, Vector3>
		{
			public int Visits;
			public bool Visit(int value, in AABB3 bounds) { Visits++; return false; }
		}

		private struct FirstOnlyRay2D : ISpatialRaycastVisitor<int, AABB2, Vector2>
		{
			public int Visits;
			public bool Visit(int value, in AABB2 bounds, float t) { Visits++; return false; }
		}

		private struct FirstOnlyRay3D : ISpatialRaycastVisitor<int, AABB3, Vector3>
		{
			public int Visits;
			public bool Visit(int value, in AABB3 bounds, float t) { Visits++; return false; }
		}

		private struct ClearQuery2D : ISpatialQueryVisitor<int, AABB2, Vector2>
		{
			public StaticBVH<int, AABB2, Vector2, AABB2Ops> Index;
			public Exception Exception;
			public int Visits;
			public bool Visit(int value, in AABB2 bounds)
			{
				Visits++;
				try { Index.Clear(); } catch (Exception exception) { Exception = exception; }
				return false;
			}
		}

		private struct ClearQuery3D : ISpatialQueryVisitor<int, AABB3, Vector3>
		{
			public StaticBVH<int, AABB3, Vector3, AABB3Ops> Index;
			public Exception Exception;
			public int Visits;
			public bool Visit(int value, in AABB3 bounds)
			{
				Visits++;
				try { Index.Clear(); } catch (Exception exception) { Exception = exception; }
				return false;
			}
		}

		private struct ClearRay2D : ISpatialRaycastVisitor<int, AABB2, Vector2>
		{
			public StaticBVH<int, AABB2, Vector2, AABB2Ops> Index;
			public Exception Exception;
			public int Visits;
			public bool Visit(int value, in AABB2 bounds, float t)
			{
				Visits++;
				try { Index.Clear(); } catch (Exception exception) { Exception = exception; }
				return false;
			}
		}

		private struct ClearRay3D : ISpatialRaycastVisitor<int, AABB3, Vector3>
		{
			public StaticBVH<int, AABB3, Vector3, AABB3Ops> Index;
			public Exception Exception;
			public int Visits;
			public bool Visit(int value, in AABB3 bounds, float t)
			{
				Visits++;
				try { Index.Clear(); } catch (Exception exception) { Exception = exception; }
				return false;
			}
		}
	}
}
