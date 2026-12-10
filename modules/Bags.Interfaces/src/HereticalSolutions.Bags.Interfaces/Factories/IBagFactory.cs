namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds plain (allocating) bag implementations.
	/// Method names keep the backing prefix: adding a backing later means
	/// adding a method, never breaking the contract.
	/// </summary>
	public interface IBagFactory
	{
		/// <summary>
		/// Builds a linked-list–backed bag. Allocates one
		/// <see cref="System.Collections.Generic.LinkedListNode{T}"/> per
		/// push — callers on strict no-alloc paths should use
		/// <see cref="INonAllocBagFactory.BuildNonAllocLinkedListBag{T}"/>
		/// instead.
		/// </summary>
		/// <typeparam name="T">The type of the instances in the bag.</typeparam>
		/// <returns>A new, empty <see cref="IBag{T}"/>.</returns>
		IBag<T> BuildLinkedListBag<T>();
	}
}
