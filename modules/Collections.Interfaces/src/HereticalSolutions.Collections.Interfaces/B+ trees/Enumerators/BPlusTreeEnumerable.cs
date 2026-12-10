using System.Collections;
using System.Collections.Generic;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// Struct enumerable over a <see cref="IBPlusTree{T}"/>'s keys,
	/// ascending. <c>foreach</c> over it does not allocate. Also implements
	/// <see cref="IEnumerable{T}"/> explicitly for LINQ interop — that path
	/// boxes the enumerator (allocates); use it only off hot paths.
	/// Do not mutate the tree while enumerating.
	/// </summary>
	public readonly struct BPlusTreeEnumerable<T>
		: IEnumerable<T>
	{
		private readonly BPlusTreeNode<T> root;

		private readonly T[] snapshot;

		public BPlusTreeEnumerable(
			BPlusTreeNode<T> root)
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
		public BPlusTreeEnumerable(
			T[] snapshot)
		{
			root = null;

			this.snapshot = snapshot;
		}

		public BPlusTreeEnumerator<T> GetEnumerator() =>
			(snapshot != null)
				? new BPlusTreeEnumerator<T>(snapshot)
				: new BPlusTreeEnumerator<T>(root);

		IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}

	/// <summary>
	/// Struct enumerator backing <see cref="BPlusTreeEnumerable{T}"/>.
	/// Bounds traversal by <c>KeysCount</c> (NOT the key array capacity —
	/// a leaf's array is always full-length; only the first
	/// <c>KeysCount</c> slots are meaningful).
	/// </summary>
	public struct BPlusTreeEnumerator<T>
		: IEnumerator<T>
	{
		private readonly BPlusTreeNode<T> root;

		private readonly T[] snapshot;

		private BPlusTreeNode<T> currentNode;

		private int currentKeyIndex;

		private bool started;

		public BPlusTreeEnumerator(
			BPlusTreeNode<T> root)
		{
			this.root = root;

			snapshot = null;

			currentNode = null;

			currentKeyIndex = -1;

			started = false;
		}

		internal BPlusTreeEnumerator(
			T[] snapshot)
		{
			root = null;

			this.snapshot = snapshot;

			currentNode = null;

			currentKeyIndex = -1;

			started = false;
		}

		public T Current =>
			(snapshot != null)
				? snapshot[currentKeyIndex]
				: currentNode.Keys[currentKeyIndex];

		object IEnumerator.Current => Current;

		public readonly void Dispose()
		{
		}

		public bool MoveNext()
		{
			if (snapshot != null)
			{
				currentKeyIndex++;

				return currentKeyIndex < snapshot.Length;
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

				currentKeyIndex = -1;
			}

			// Try to move to the next key in the current node
			currentKeyIndex++;

			// Advance past full and empty nodes (an empty root leaf after a
			// clear is possible)
			while (currentNode != null
				&& currentKeyIndex >= currentNode.KeysCount)
			{
				currentNode = currentNode.Next;

				currentKeyIndex = 0;
			}

			return currentNode != null;
		}

		public void Reset()
		{
			currentNode = null;

			currentKeyIndex = -1;

			started = false;
		}
	}
}
