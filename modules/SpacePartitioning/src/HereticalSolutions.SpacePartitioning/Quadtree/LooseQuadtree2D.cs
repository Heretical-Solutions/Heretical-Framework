using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Loose quadtree facade. See LooseTree for implementation.
	/// </summary>
	public class LooseQuadtree2D<TValue>
		: LooseTree<TValue, AABB2, Vector2, AABB2Ops>
	{
		public LooseQuadtree2D(
			in AABB2 initialRootBounds,
			int maxDepth = 8,
			int maxValuesPerNode = 8,
			float looseness = 0.25f)
			: base(initialRootBounds, maxDepth, maxValuesPerNode, looseness)
		{
		}
	}
}
