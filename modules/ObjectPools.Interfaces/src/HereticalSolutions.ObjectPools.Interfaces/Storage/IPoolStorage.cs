using System;
using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The storage strategy backing a pool core: how available elements are held
	/// and retrieved. Implementations (stack, queue, linked list, packed array)
	/// contain only collection-specific take/add/grow logic; all pool behaviour
	/// (drain, grow, shrink, dispose) lives in the pool core, so each storage
	/// implementation only supplies collection-specific logic.
	/// </summary>
	/// <typeparam name="T">The type of the stored element.</typeparam>
	public interface IPoolStorage<T>
	{
		/// <summary>
		/// Attempts to take one available element.
		/// </summary>
		/// <param name="element">The taken element, or default if none available.</param>
		/// <returns>True if an element was taken; false if the storage is empty.</returns>
		bool TryTake(
			out T element);

		/// <summary>
		/// Returns an element to the available set.
		/// </summary>
		/// <param name="element">The element to store.</param>
		void Add(
			T element);

		/// <summary>
		/// The number of currently available (stored) elements.
		/// </summary>
		int AvailableCount { get; }

		/// <summary>
		/// The total number of element slots (available + checked out).
		/// </summary>
		int Capacity { get; }

		/// <summary>
		/// Grows the storage by <paramref name="additionalAmount"/> elements,
		/// allocating each via <paramref name="allocationDelegate"/>.
		/// </summary>
		/// <param name="additionalAmount">The number of elements to add.</param>
		/// <param name="allocationDelegate">Factory for one new element.</param>
		void Grow(
			int additionalAmount,
			Func<T> allocationDelegate);

		/// <summary>
		/// Removes up to <paramref name="maxCount"/> available elements from the
		/// storage, invoking <paramref name="onEvict"/> on each before removal.
		/// Cold path only (shrink). Never touches checked-out elements.
		/// </summary>
		/// <param name="maxCount">The maximum number of elements to evict.</param>
		/// <param name="onEvict">Callback invoked with each evicted element. May be null.</param>
		/// <returns>The number of elements actually evicted.</returns>
		int RemoveAvailable(
			int maxCount,
			System.Action<T> onEvict);

		/// <summary>
		/// Enumerates the currently available (stored) elements. Used on cold
		/// paths only (shrink, dispose); never on the hot Pop/Push path.
		/// </summary>
		IEnumerable<T> PushedElements { get; }
	}
}
