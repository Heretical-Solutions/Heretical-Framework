namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds node-pooled (non-allocating) bag implementations.
	/// Method names keep the backing prefix: adding a backing later means
	/// adding a method, never breaking the contract.
	/// </summary>
	public interface INonAllocBagFactory
	{
		/// <summary>
		/// Builds a linked-list–backed bag whose nodes come from a pool:
		/// after warm-up, push/pop churn produces no GC garbage. Each built
		/// bag owns its node pool — no cross-bag node sharing.
		/// </summary>
		/// <typeparam name="T">The type of the instances in the bag.</typeparam>
		/// <returns>A new, empty <see cref="IBag{T}"/>.</returns>
		IBag<T> BuildNonAllocLinkedListBag<T>();
	}
}
