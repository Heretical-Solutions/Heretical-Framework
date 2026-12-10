using System;

using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags
{
	/// <summary>
	/// Node-pooled linked-list–backed <see cref="IBag{T}"/>: after warm-up,
	/// push/pop churn produces no GC garbage. Removed nodes are reset
	/// (<c>node.Value = default</c>) before returning to the pool, so removed
	/// items are not kept alive by the pool. Each bag owns its node pool —
	/// no cross-bag node sharing.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="Factories.INonAllocBagFactory"/> and program against
	/// <see cref="IBag{T}"/>.
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public class NonAllocLinkedListBag<T>
		: IBag<T>
	{
		private readonly LinkedList<T> bag;

		private readonly NonAllocNodePool<LinkedListNode<T>> nodePool;

		internal NonAllocLinkedListBag(
			LinkedList<T> bag,
			NonAllocNodePool<LinkedListNode<T>> nodePool)
		{
			this.bag = bag;

			this.nodePool = nodePool;
		}

		#region IBag

		/// <inheritdoc/>
		public bool Push(
			T instance)
		{
			var node = nodePool.Pop();

			node.Value = instance;

			bag.AddLast(node);

			return true;
		}

		/// <inheritdoc/>
		public bool Pop(
			T instance)
		{
			var node = bag.Find(instance);

			if (node == null)
			{
				return false;
			}

			bag.Remove(node);

			node.Value = default;

			nodePool.Push(node);

			return true;
		}

		/// <inheritdoc/>
		public void Clear()
		{
			// Pop node-by-node so every node is reset and recycled rather
			// than dropped with live references (see class remarks).
			while (bag.Count > 0)
			{
				Pop(bag
					.First
					.Value);
			}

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

			Clear();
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

			Clear();
		}

		#endregion
	}
}
