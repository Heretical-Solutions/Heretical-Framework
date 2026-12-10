using System;
using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Linked-list storage strategy. Always operates on the head (O(1) take and
	/// add).
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class LinkedListStorage<T>
		: IPoolStorage<T>
	{
		private readonly LinkedList<T> list;

		// Total slots (available + checked out), tracked separately from
		// list.Count.
		private int capacity;

		public LinkedListStorage(
			int initialCapacity)
		{
			list = new LinkedList<T>();

			capacity = 0;
		}

		/// <inheritdoc/>
		public bool TryTake(
			out T element)
		{
			var first = list.First;

			if (first == null)
			{
				element = default;

				return false;
			}

			element = first.Value;

			list.RemoveFirst();

			return true;
		}

		/// <inheritdoc/>
		public void Add(
			T element)
		{
			list.AddFirst(element);
		}

		/// <inheritdoc/>
		public int AvailableCount => list.Count;

		/// <inheritdoc/>
		public int Capacity => capacity;

		/// <inheritdoc/>
		public void Grow(
			int additionalAmount,
			Func<T> allocationDelegate)
		{
			for (int i = 0; i < additionalAmount; i++)
			{
				list.AddFirst(allocationDelegate());
			}

			capacity += additionalAmount;
		}

		/// <inheritdoc/>
		public int RemoveAvailable(
			int maxCount,
			System.Action<T> onEvict)
		{
			int evicted = 0;

			while (evicted < maxCount && list.First != null)
			{
				var element = list.First.Value;

				list.RemoveFirst();

				onEvict?.Invoke(element);

				evicted++;
			}

			capacity -= evicted;

			return evicted;
		}

		/// <inheritdoc/>
		public IEnumerable<T> PushedElements => list;
	}
}
