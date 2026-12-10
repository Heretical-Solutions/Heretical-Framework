namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds thread-safe bags (lock-guarded wrappers over the base
	/// implementations; returned as the base <see cref="IBag{T}"/>
	/// contract). Method names keep the backing prefix: adding a backing
	/// later means adding a method, never breaking the contract.
	/// </summary>
	public interface IConcurrentBagFactory
	{
		/// <summary>
		/// Builds a thread-safe bag over the plain linked-list backing.
		/// </summary>
		IBag<T> BuildConcurrentLinkedListBag<T>();

		/// <summary>
		/// Builds a thread-safe bag over the node-pooled linked-list
		/// backing.
		/// </summary>
		IBag<T> BuildConcurrentNonAllocLinkedListBag<T>();
	}
}
