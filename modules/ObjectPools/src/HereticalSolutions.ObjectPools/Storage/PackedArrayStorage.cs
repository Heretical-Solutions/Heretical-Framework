using System;
using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Dense packed-array storage strategy. Live (checked-out) elements occupy
	/// indices <c>[0, LiveCount)</c>; available elements occupy
	/// <c>[LiveCount, Capacity)</c>. Supports indexed access to live elements via
	/// <see cref="IPackedArrayStorage{T}"/>.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class PackedArrayStorage<T>
		: IPackedArrayStorage<T>
	{
		private T[] array;

		private int liveCount;

		public PackedArrayStorage(
			int initialCapacity)
		{
			array = new T[initialCapacity];

			liveCount = 0;
		}

		/// <inheritdoc/>
		public int LiveCount => liveCount;

		/// <inheritdoc/>
		public int AvailableCount => array.Length - liveCount;

		/// <inheritdoc/>
		public int Capacity => array.Length;

		/// <inheritdoc/>
		public bool TryTake(
			out T element)
		{
			if (liveCount >= array.Length)
			{
				element = default;

				return false;
			}

			element = array[liveCount];

			liveCount++;

			return true;
		}

		/// <inheritdoc/>
		public void Add(
			T element)
		{
			int lastLiveIndex = liveCount - 1;

			if (lastLiveIndex < 0)
			{
				throw new PoolException(
					"PackedArrayStorage.Add: no live elements to return against.");
			}

			int elementIndex = Array.IndexOf(
				array,
				element,
				0,
				liveCount);

			if (elementIndex == -1)
			{
				throw new ForeignElementException(
					"PackedArrayStorage.Add: element does not belong to this storage.");
			}

			// Swap the returned element with the last live element to keep the
			// live region packed at [0, LiveCount).
			if (elementIndex != lastLiveIndex)
			{
				(array[lastLiveIndex], array[elementIndex]) =
					(array[elementIndex], array[lastLiveIndex]);
			}

			liveCount--;
		}

		/// <inheritdoc/>
		public void Grow(
			int additionalAmount,
			Func<T> allocationDelegate)
		{
			int currentCapacity = array.Length;

			var newArray = new T[currentCapacity + additionalAmount];

			Array.Copy(
				array,
				newArray,
				currentCapacity);

			// Fill the NEW array's tail (not the old array), then assign it back.
			// (Fixes the V1 bug where the new array was discarded.)
			for (int i = currentCapacity; i < newArray.Length; i++)
			{
				newArray[i] = allocationDelegate();
			}

			array = newArray;
		}

		/// <inheritdoc/>
		public int RemoveAvailable(
			int maxCount,
			System.Action<T> onEvict)
		{
			int available = array.Length - liveCount;

			int evict = maxCount < available ? maxCount : available;

			if (evict <= 0)
				return 0;

			int newCapacity = array.Length - evict;

			// Evict from the available tail (the top of the available region).
			if (onEvict != null)
			{
				for (int i = array.Length - 1; i >= newCapacity; i--)
				{
					onEvict(array[i]);
				}
			}

			var newArray = new T[newCapacity];

			Array.Copy(
				array,
				newArray,
				newCapacity);

			array = newArray;

			return evict;
		}

		/// <inheritdoc/>
		public T ElementAt(
			int index)
		{
			if (index < 0 || index >= liveCount)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					$"Index {index} is outside the live region [0, {liveCount}).");
			}

			return array[index];
		}

		/// <inheritdoc/>
		public T this[
			int index] => ElementAt(index);

		/// <inheritdoc/>
		public IEnumerable<T> PushedElements
		{
			get
			{
				for (int i = liveCount; i < array.Length; i++)
				{
					yield return array[i];
				}
			}
		}
	}
}
