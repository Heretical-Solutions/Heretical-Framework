namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Dimension-generic spatial index.
	/// Inserting a duplicate value throws; use TryInsert for the non-throwing variant.
	/// Mutating an index from one of its active query visitors is rejected.
	/// </summary>
	public interface ISpatialIndex<TValue, TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		int Count { get; }

		void Insert(TValue value, in TBounds bounds);

		bool TryInsert(TValue value, in TBounds bounds);

		bool Remove(TValue value);

		bool Update(TValue value, in TBounds bounds);

		bool TryGetBounds(TValue value, out TBounds bounds);

		bool Contains(TValue value);

		void Clear();

		/// <summary>
		/// Broadphase query in implementation-defined order. Returning false from the
		/// visitor stops the whole traversal. Query-time allocation is implementation-
		/// specific; callers must not mutate the index from the visitor.
		/// </summary>
		void Query<TVisitor>(in TBounds area, ref TVisitor visitor)
			where TVisitor : ISpatialQueryVisitor<TValue, TBounds, TVector>;

		/// <summary>
		/// Buffer-based convenience query. Returns the number of results written.
		/// If the buffer is too small, results are truncated to buffer length.
		/// </summary>
		int Query(in TBounds area, TValue[] results);
	}
}
