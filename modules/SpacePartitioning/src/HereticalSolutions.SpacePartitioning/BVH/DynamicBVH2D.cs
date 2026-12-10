using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>2D facade for DynamicBVH.</summary>
	public class DynamicBVH2D<TValue>
		: DynamicBVH<TValue, AABB2, Vector2, AABB2Ops>
	{
		public DynamicBVH2D(int initialCapacity = 64, float margin = 0.1f)
			: base(initialCapacity, margin)
		{
		}
	}
}
