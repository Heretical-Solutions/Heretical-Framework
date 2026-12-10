namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Allocation-free query callback. Bounds travel with the value so narrow-phase
	/// filtering at the call site needs no re-lookup.
	/// </summary>
	/// <returns>True to continue the query, false to early-out.</returns>
	public interface ISpatialQueryVisitor<TValue, TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		bool Visit(TValue value, in TBounds bounds);
	}
}
