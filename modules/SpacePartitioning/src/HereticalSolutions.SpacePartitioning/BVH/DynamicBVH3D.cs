using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>3D facade for DynamicBVH.</summary>
	public class DynamicBVH3D<TValue>
		: DynamicBVH<TValue, AABB3, Vector3, AABB3Ops>
	{
		public DynamicBVH3D(int initialCapacity = 64, float margin = 0.1f)
			: base(initialCapacity, margin)
		{
		}
	}
}
