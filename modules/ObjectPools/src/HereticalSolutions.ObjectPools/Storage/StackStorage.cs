using System;
using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// LIFO stack storage strategy.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class StackStorage<T>
		: IPoolStorage<T>
	{
		private readonly Stack<T> stack;

		// Total slots (available + checked out). Tracked separately from
		// stack.Count (which is only the available count) so that capacity-based
		// policies (max capacity, double growth) behave correctly.
		private int capacity;

		public StackStorage(
			int initialCapacity)
		{
			stack = new Stack<T>(initialCapacity);

			capacity = 0;
		}

		/// <inheritdoc/>
		public bool TryTake(
			out T element)
		{
			return stack.TryPop(out element);
		}

		/// <inheritdoc/>
		public void Add(
			T element)
		{
			stack.Push(element);
		}

		/// <inheritdoc/>
		public int AvailableCount => stack.Count;

		/// <inheritdoc/>
		public int Capacity => capacity;

		/// <inheritdoc/>
		public void Grow(
			int additionalAmount,
			Func<T> allocationDelegate)
		{
			for (int i = 0; i < additionalAmount; i++)
			{
				stack.Push(allocationDelegate());
			}

			capacity += additionalAmount;
		}

		/// <inheritdoc/>
		public int RemoveAvailable(
			int maxCount,
			System.Action<T> onEvict)
		{
			int evicted = 0;

			while (evicted < maxCount && stack.Count > 0)
			{
				var element = stack.Pop();

				onEvict?.Invoke(element);

				evicted++;
			}

			capacity -= evicted;

			return evicted;
		}

		/// <inheritdoc/>
		public IEnumerable<T> PushedElements => stack;
	}
}
