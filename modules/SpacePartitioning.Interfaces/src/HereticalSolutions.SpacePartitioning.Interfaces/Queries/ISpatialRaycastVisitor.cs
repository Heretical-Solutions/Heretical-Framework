namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Allocation-free raycast callback. t is the ray parameter of the hit against the
	/// reported bounds. Order guarantees are per-structure (KD/BVH visit in increasing t
	/// where documented).
	/// </summary>
	/// <returns>True to continue, false to early-out.</returns>
	public interface ISpatialRaycastVisitor<TValue, TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		bool Visit(TValue value, in TBounds bounds, float t);
	}
}
