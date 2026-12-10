namespace HereticalSolutions.Bags
{
	/// <summary>
	/// Read-only view of a bag: an expandable, non-indexed collection.
	/// You push things into it and pop them out — like a bag. No index-based
	/// or key-based access.
	/// </summary>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public interface IReadOnlyBag<T>
	{
		/// <summary>
		/// Attempts to peek at an instance in the bag without removing it.
		/// The element returned is <b>arbitrary</b> — shipped implementations
		/// return the oldest pushed item, which is an implementation property,
		/// not a contract. Do not build logic on the peek order.
		/// </summary>
		/// <param name="instance">
		/// When this method returns, contains an instance from the bag, or
		/// <c>default</c> if the bag is empty.
		/// </param>
		/// <returns>
		/// <c>true</c> if the bag is not empty; otherwise, <c>false</c>.
		/// </returns>
		bool Peek(out T instance);

		/// <summary>
		/// The number of contained instances (duplicates counted).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Live enumeration over the current contents.
		/// </summary>
		/// <remarks>
		/// The returned <see cref="LinkedListEnumerable{T}"/> is a struct:
		/// foreach over this concrete-typed property is allocation-free.
		/// Casting it to <see cref="System.Collections.Generic.IEnumerable{T}"/>
		/// boxes (~48 B) — avoid on strict no-alloc paths.
		/// This is a live view: mutating the bag during enumeration
		/// invalidates the enumerator.
		/// </remarks>
		LinkedListEnumerable<T> All { get; }
	}
}
