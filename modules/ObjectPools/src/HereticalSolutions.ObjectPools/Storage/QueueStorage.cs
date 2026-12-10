using System;
using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// FIFO queue storage strategy.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class QueueStorage<T>
		: IPoolStorage<T>
	{
		private readonly Queue<T> queue;

		// Total slots (available + checked out), tracked separately from
		// queue.Count.
		private int capacity;

		public QueueStorage(
			int initialCapacity)
		{
			queue = new Queue<T>(initialCapacity);

			capacity = 0;
		}

		/// <inheritdoc/>
		public bool TryTake(
			out T element)
		{
			return queue.TryDequeue(out element);
		}

		/// <inheritdoc/>
		public void Add(
			T element)
		{
			queue.Enqueue(element);
		}

		/// <inheritdoc/>
		public int AvailableCount => queue.Count;

		/// <inheritdoc/>
		public int Capacity => capacity;

		/// <inheritdoc/>
		public void Grow(
			int additionalAmount,
			Func<T> allocationDelegate)
		{
			for (int i = 0; i < additionalAmount; i++)
			{
				queue.Enqueue(allocationDelegate());
			}

			capacity += additionalAmount;
		}

		/// <inheritdoc/>
		public int RemoveAvailable(
			int maxCount,
			System.Action<T> onEvict)
		{
			int evicted = 0;

			while (evicted < maxCount && queue.Count > 0)
			{
				var element = queue.Dequeue();

				onEvict?.Invoke(element);

				evicted++;
			}

			capacity -= evicted;

			return evicted;
		}

		/// <inheritdoc/>
		public IEnumerable<T> PushedElements => queue;
	}
}
