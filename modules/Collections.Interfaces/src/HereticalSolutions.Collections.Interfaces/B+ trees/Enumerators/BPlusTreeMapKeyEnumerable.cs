using System.Collections;
using System.Collections.Generic;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// Struct enumerable over a <see cref="IBPlusTreeMap{TKey, TValue}"/>'s
	/// keys, ascending. <c>foreach</c> over it does not allocate; the
	/// explicit <see cref="IEnumerable{T}"/> path boxes (allocates) — LINQ/
	/// debug only. Do not mutate the tree while enumerating.
	/// </summary>
	public readonly struct BPlusTreeMapKeyEnumerable<TKey, TValue>
		: IEnumerable<TKey>
	{
		private readonly BPlusTreeMapNode<TKey, TValue> root;

		private readonly TKey[] snapshot;

		public BPlusTreeMapKeyEnumerable(
			BPlusTreeMapNode<TKey, TValue> root)
		{
			this.root = root;

			snapshot = null;
		}

		/// <summary>
		/// Snapshot mode (public plumbing for the concurrent tree satellite):
		/// enumerates a materialized array instead of the live tree. This
		/// overload is public so a concurrent tree in a separate assembly can
		/// materialize its snapshots under its own read lock, without a
		/// friend-assembly coupling.
		/// </summary>
		public BPlusTreeMapKeyEnumerable(
			TKey[] snapshot)
		{
			root = null;

			this.snapshot = snapshot;
		}

		public BPlusTreeMapKeyEnumerator<TKey, TValue> GetEnumerator() =>
			(snapshot != null)
				? new BPlusTreeMapKeyEnumerator<TKey, TValue>(snapshot)
				: new BPlusTreeMapKeyEnumerator<TKey, TValue>(root);

		IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator() => GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}

	/// <summary>
	/// Struct enumerator backing
	/// <see cref="BPlusTreeMapKeyEnumerable{TKey, TValue}"/>. Bounds
	/// traversal by <c>KeysCount</c>, not the array capacity.
	/// </summary>
	public struct BPlusTreeMapKeyEnumerator<TKey, TValue>
		: IEnumerator<TKey>
	{
		private readonly BPlusTreeMapNode<TKey, TValue> root;

		private readonly TKey[] snapshot;

		private BPlusTreeMapNode<TKey, TValue> currentNode;

		private int currentIndex;

		private bool started;

		public BPlusTreeMapKeyEnumerator(
			BPlusTreeMapNode<TKey, TValue> root)
		{
			this.root = root;

			snapshot = null;

			currentNode = null;

			currentIndex = -1;

			started = false;
		}

		internal BPlusTreeMapKeyEnumerator(
			TKey[] snapshot)
		{
			root = null;

			this.snapshot = snapshot;

			currentNode = null;

			currentIndex = -1;

			started = false;
		}

		public TKey Current =>
			(snapshot != null)
				? snapshot[currentIndex]
				: currentNode.Keys[currentIndex];

		object IEnumerator.Current => Current;

		public readonly void Dispose()
		{
		}

		public bool MoveNext()
		{
			if (snapshot != null)
			{
				currentIndex++;

				return currentIndex < snapshot.Length;
			}

			if (!started)
			{
				started = true;

				if (root == null)
				{
					return false;
				}

				currentNode = root;

				// Traverse down to the first leaf node
				while (!currentNode.IsLeaf)
				{
					currentNode = currentNode.Children[0];
				}

				currentIndex = -1;
			}

			// Try to move to the next key in the current node
			currentIndex++;

			// Advance past full and empty nodes
			while (currentNode != null
				&& currentIndex >= currentNode.KeysCount)
			{
				currentNode = currentNode.Next;

				currentIndex = 0;
			}

			return currentNode != null;
		}

		public void Reset()
		{
			currentNode = null;

			currentIndex = -1;

			started = false;
		}
	}
}
