namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// k-nearest-neighbor queries. Implemented by KDTree and DynamicBVH.
	/// </summary>
	public interface ISpatialKNearest<TValue, TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		/// <summary>
		/// Finds up to k nearest values to the point (by bounds-center distance).
		/// Results are written to the buffer in increasing distance order; returns count written.
		/// </summary>
		int KNearest(in TVector point, int k, TValue[] results);
	}
}
