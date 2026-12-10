using System;

using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags
{
	/// <summary>
	/// Plain linked-list–backed <see cref="IBag{T}"/>. Allocates one
	/// <see cref="LinkedListNode{T}"/> per push — callers on strict
	/// no-alloc paths should use the node-pooled variant from
	/// <c>Bags.NonAlloc</c> instead.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="Factories.IBagFactory"/> and program against
	/// <see cref="IBag{T}"/>.
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public class LinkedListBag<T>
		: IBag<T>
	{
		private readonly LinkedList<T> bag;

		public LinkedListBag(
			LinkedList<T> bag)
		{
			this.bag = bag;
		}

		#region IBag

		/// <inheritdoc/>
		public bool Push(
			T instance)
		{
			bag.AddLast(instance);

			return true;
		}

		/// <inheritdoc/>
		public bool Pop(
			T instance)
		{
			return bag.Remove(instance);
		}

		/// <inheritdoc/>
		public void Clear()
		{
			bag.Clear();
		}

		#endregion

		#region IReadOnlyBag

		/// <inheritdoc/>
		public bool Peek(
			out T instance)
		{
			if (bag.Count > 0)
			{
				instance = bag
					.First
					.Value;

				return true;
			}

			instance = default;

			return false;
		}

		/// <inheritdoc/>
		public int Count { get => bag.Count; }

		/// <inheritdoc/>
		public LinkedListEnumerable<T> All
		{
			get
			{
				// Non-allocating version. WARNING! Casting the struct to an
				// interface (IEnumerable) still allocates (~48B) — the best
				// possible without exposing the concrete enumerable type.
				return new LinkedListEnumerable<T>(
					bag.First);
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			foreach (var item in bag)
			{
				if (item is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			bag.Clear();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var item in bag)
			{
				if (item is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			bag.Clear();
		}

		#endregion
	}
}
