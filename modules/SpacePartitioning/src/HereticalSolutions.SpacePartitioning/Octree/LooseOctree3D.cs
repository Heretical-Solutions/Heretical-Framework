using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Loose octree facade. See LooseTree for implementation.
	/// </summary>
	public class LooseOctree3D<TValue>
		: LooseTree<TValue, AABB3, Vector3, AABB3Ops>
	{
		public LooseOctree3D(
			in AABB3 initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f)
			: base(initialRootBounds, maxDepth, maxValuesPerNode, looseness)
		{
		}
	}
}
