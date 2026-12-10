using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Factory for SpacePartitioning structures. Constructors return fully usable
	/// objects — no post-init mutation required.
	/// </summary>
	public static class SpacePartitioningFactory
	{
		public static LooseQuadtree2D<TValue> CreateLooseQuadtree<TValue>(
			in AABB2 initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f)
		{
			return new LooseQuadtree2D<TValue>(initialRootBounds, maxDepth, maxValuesPerNode, looseness);
		}

		public static LooseOctree3D<TValue> CreateLooseOctree<TValue>(
			in AABB3 initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f)
		{
			return new LooseOctree3D<TValue>(initialRootBounds, maxDepth, maxValuesPerNode, looseness);
		}

		public static DynamicBVH2D<TValue> CreateDynamicBVH2D<TValue>(
			int initialCapacity = 64,
			float margin = 0.1f)
		{
			return new DynamicBVH2D<TValue>(initialCapacity, margin);
		}

		public static DynamicBVH3D<TValue> CreateDynamicBVH3D<TValue>(
			int initialCapacity = 64,
			float margin = 0.1f)
		{
			return new DynamicBVH3D<TValue>(initialCapacity, margin);
		}

		public static SpatialHashGrid2D<TValue> CreateSpatialHashGrid2D<TValue>(float cellSize)
		{
			return new SpatialHashGrid2D<TValue>(cellSize);
		}

		public static SpatialHashGrid3D<TValue> CreateSpatialHashGrid3D<TValue>(float cellSize)
		{
			return new SpatialHashGrid3D<TValue>(cellSize);
		}

		public static UniformGrid2D<TValue> CreateUniformGrid2D<TValue>(
			in AABB2 extent, float cellSize)
		{
			return new UniformGrid2D<TValue>(extent, cellSize);
		}

		public static UniformGrid3D<TValue> CreateUniformGrid3D<TValue>(
			in AABB3 extent, float cellSize)
		{
			return new UniformGrid3D<TValue>(extent, cellSize);
		}

		public static KDTree2D<TValue> CreateKDTree2D<TValue>(int leafSize = 8, int rebalanceDepth = 24)
		{
			return new KDTree2D<TValue>(leafSize, rebalanceDepth);
		}

		public static KDTree3D<TValue> CreateKDTree3D<TValue>(int leafSize = 8, int rebalanceDepth = 24)
		{
			return new KDTree3D<TValue>(leafSize, rebalanceDepth);
		}

		public static StaticBVH<TValue, AABB2, Vector2, AABB2Ops> BuildStaticBVH2D<TValue>(
			System.Collections.Generic.IReadOnlyList<TValue> values,
			System.Collections.Generic.IReadOnlyList<AABB2> bounds,
			int maxLeafSize = 4)
		{
			return StaticBVH<TValue, AABB2, Vector2, AABB2Ops>.Build(values, bounds, maxLeafSize);
		}

		public static StaticBVH<TValue, AABB3, Vector3, AABB3Ops> BuildStaticBVH3D<TValue>(
			System.Collections.Generic.IReadOnlyList<TValue> values,
			System.Collections.Generic.IReadOnlyList<AABB3> bounds,
			int maxLeafSize = 4)
		{
			return StaticBVH<TValue, AABB3, Vector3, AABB3Ops>.Build(values, bounds, maxLeafSize);
		}
	}
}
