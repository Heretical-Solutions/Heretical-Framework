namespace HereticalSolutions.BidirectionalMaps.Factories
{
	/// <summary>
	/// Builds thread-safe bidirectional maps (lock-guarded wrappers over
	/// the base implementations; returned as the base
	/// <see cref="IBidirectionalMap{TLeft, TRight}"/> contract). Method
	/// names keep the backing prefix: adding a backing later means adding
	/// a method, never breaking the contract.
	/// </summary>
	public interface IConcurrentBidirectionalMapFactory
	{
		/// <summary>
		/// Builds a thread-safe bidirectional map over the dictionary
		/// backing.
		/// </summary>
		IBidirectionalMap<TLeft, TRight> BuildConcurrentDictionaryBidirectionalMap<TLeft, TRight>();
	}
}
