namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Ray queries for structures where they are efficient (BVH, KD, quadtree/octree, uniform grid).
	/// Hits are reported in implementation-defined order, not sorted by distance.
	/// Returning false from the visitor stops the whole traversal.
	/// </summary>
	public interface ISpatialRaycaster<TValue, TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		void Raycast<TVisitor>(
			in TVector origin,
			in TVector direction,
			float maxLength,
			ref TVisitor visitor)
			where TVisitor : ISpatialRaycastVisitor<TValue, TBounds, TVector>;
	}
}
