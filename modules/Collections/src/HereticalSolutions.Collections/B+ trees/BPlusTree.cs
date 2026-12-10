using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// B+ tree set: every key lives in a leaf; internal nodes hold separator
	/// keys only (each separator is the minimum key of the subtree to its
	/// right). Leaves are linked (<c>Next</c>) so <see cref="Count"/> and
	/// <see cref="All"/> enumerate in ascending key order.
	/// </summary>
	/// <remarks>
	/// <see cref="Insert(T)"/> does NOT deduplicate keys — callers that need
	/// unique keys use <see cref="TryInsert(T)"/> (or guard with
	/// <see cref="Search(T)"/> first).
	/// Nodes are pooled: structural operations produce no GC allocations after
	/// warm-up. Keys are ordered via the comparer injected at construction
	/// (<see cref="Comparer{T}.Default"/> when none is given): the key type
	/// must be meaningfully comparable.
	/// </remarks>
	public class BPlusTree<T>
		: IBPlusTree<T>
	{
		private readonly IPool<BPlusTreeNode<T>> nodePool;

		private readonly IComparer<T> comparer;

		private readonly int degree;

		private readonly int halfDegree;

		private BPlusTreeNode<T> root;

		public BPlusTree(
			IPool<BPlusTreeNode<T>> nodePool,
			int degree,
			IComparer<T> comparer = null)
		{
			this.nodePool = nodePool;

			this.degree = degree;

			this.comparer = comparer ?? Comparer<T>.Default;

			halfDegree = (int)Math.Ceiling((float)degree / 2);

			root = AllocateNode(
				true);
		}

		#region IBPlusTree

		public bool Search(
			T key)
		{
			return Search(
				root,
				key);
		}

		/// <inheritdoc/>
		public bool TryInsert(
			T key)
		{
			if (Search(
				key))
			{
				return false;
			}

			Insert(
				key);

			return true;
		}

		public void Insert(
			T key)
		{
			if (root.KeysCount == degree - 1)
			{
				BPlusTreeNode<T> newRoot = AllocateNode(
					false);

				newRoot.Children[0] = root;

				Split(
					newRoot,
					root,
					0);

				root = newRoot;
			}

			Insert(
				root,
				key);
		}

		public bool Remove(
			T key)
		{
			bool result = DeleteKey(
				root,
				key);

			if (root.KeysCount == 0
				&& !root.IsLeaf)
			{
				var previousRoot = root;

				root = root.Children[0];

				FreeNode(previousRoot);
			}

			return result;
		}

		public int Count
		{
			get
			{
				int count = 0;

				BPlusTreeNode<T> current = root;

				while (!current.IsLeaf)
				{
					current = current.Children[0];  // Go to the leftmost child
				}

				while (current != null)
				{
					count += current.KeysCount;

					current = current.Next;  // Move to the next leaf node
				}

				return count;
			}
		}

		public BPlusTreeEnumerable<T> All => new BPlusTreeEnumerable<T>(
			root);

		public void Clear()
		{
			RecursiveClear(
				root);

			root = AllocateNode(
				true);
		}

		#endregion

		#region Node operations

		#region Allocation and deallocation

		private BPlusTreeNode<T> AllocateNode(
			bool leaf)
		{
			BPlusTreeNode<T> newNode = nodePool.Pop();

			newNode.Initialize(
				degree,
				leaf);

			return newNode;
		}

		private void FreeNode(
			BPlusTreeNode<T> node)
		{
			node.Cleanup();

			nodePool.Push(
				node);
		}

		#endregion

		#region CRUD operations

		#region Searches

		/// <summary>
		/// Index of the first key (scanning from the finish) that the given
		/// key should be inserted at, keeping the node sorted.
		/// </summary>
		private int FindKeyFromFinish(
			BPlusTreeNode<T> node,
			T key)
		{
			int i = node.KeysCount - 1;

			while (i >= 0
				&& comparer.Compare(
					key,
					node.Keys[i])
					< 0)
			{
				i--;
			}

			return i + 1;
		}

		/// <summary>
		/// Index of the child to descend into for the given key: the first
		/// separator strictly greater than the key, or the rightmost child
		/// when the key is greater than or equal to every separator
		/// (separators are minimum keys of the subtree to their right).
		/// </summary>
		private int FindChildIndex(
			BPlusTreeNode<T> node,
			T key)
		{
			int i = 0;

			while (i < node.KeysCount
				&& comparer.Compare(
					key,
					node.Keys[i])
					>= 0)
			{
				i++;
			}

			return i;
		}

		private bool Search(
			BPlusTreeNode<T> node,
			T key)
		{
			if (node.IsLeaf)
			{
				for (int i = 0; i < node.KeysCount; i++)
				{
					int compareResult = comparer.Compare(
						key,
						node.Keys[i]);

					if (compareResult == 0)
					{
						return true;
					}

					if (compareResult < 0)
					{
						break;
					}
				}

				return false;
			}

			return Search(
				node.Children[FindChildIndex(
					node,
					key)],
				key);
		}

		#endregion

		#region Insertions

		private void Insert(
			BPlusTreeNode<T> node,
			T key)
		{
			if (node.IsLeaf)
			{
				int i = FindKeyFromFinish(
					node,
					key);

				Array.Copy(
					node.Keys,
					i,
					node.Keys,
					i + 1,
					node.KeysCount - i);

				node.Keys[i] = key;

				node.KeysCount++;

				return;
			}

			int childIndex = FindChildIndex(
				node,
				key);

			if (node.Children[childIndex]
				.KeysCount == degree - 1)
			{
				Split(
					node,
					node.Children[childIndex],
					childIndex);

				// After the split, the separator at childIndex is the
				// minimum key of the new right sibling.
				if (comparer.Compare(
					key,
					node.Keys[childIndex])
					>= 0)
				{
					childIndex++;
				}
			}

			Insert(
				node.Children[childIndex],
				key);
		}

		#endregion

		#region Deletions

		private bool DeleteKey(
			BPlusTreeNode<T> node,
			T key)
		{
			if (node.IsLeaf)
			{
				for (int i = 0; i < node.KeysCount; i++)
				{
					int compareResult = comparer.Compare(
						node.Keys[i],
						key);

					if (compareResult == 0)
					{
						RemoveFromLeaf(
							node,
							i);

						return true;
					}

					if (compareResult > 0)
					{
						break;
					}
				}

				return false;
			}

			int childIndex = FindChildIndex(
				node,
				key);

			bool isLastChild = childIndex == node.KeysCount;

			// Proactive rebalancing: ensure the child can absorb a removal
			// before descending.
			if (node.Children[childIndex]
				.KeysCount < halfDegree)
			{
				Rebalance(
					node,
					childIndex);
			}

			// A merge may have shrunk this node: the child that was at
			// childIndex is now at childIndex - 1.
			if (isLastChild
				&& childIndex > node.KeysCount)
			{
				childIndex--;
			}

			return DeleteKey(
				node.Children[childIndex],
				key);
		}

		private void RemoveFromLeaf(
			BPlusTreeNode<T> node,
			int keyIndex)
		{
			Array.Copy(
				node.Keys,
				keyIndex + 1,
				node.Keys,
				keyIndex,
				node.KeysCount - keyIndex - 1);

			node.KeysCount--;
		}

		#endregion

		#endregion

		#region Splits and rebalances

		private void Split(
			BPlusTreeNode<T> parent,
			BPlusTreeNode<T> node,
			int i)
		{
			BPlusTreeNode<T> newSibling = AllocateNode(
				node.IsLeaf);

			int totalKeys = node.KeysCount;

			int splitPoint = totalKeys / 2;

			T separator;

			if (node.IsLeaf)
			{
				// Leaf split: the right sibling KEEPS the separator key
				// (all keys live in leaves). The separator pushed to the
				// parent is a copy of the right sibling's first key.
				int rightCount = totalKeys - splitPoint;

				Array.Copy(
					node.Keys,
					splitPoint,
					newSibling.Keys,
					0,
					rightCount);

				newSibling.KeysCount = rightCount;

				node.KeysCount = splitPoint;

				// Chain the leaves.
				newSibling.Next = node.Next;

				node.Next = newSibling;

				separator = newSibling.Keys[0];
			}
			else
			{
				// Internal split: the middle separator moves up and is
				// removed from this level (routing keys live in exactly one
				// internal node each).
				int rightCount = totalKeys - splitPoint - 1;

				separator = node.Keys[splitPoint];

				Array.Copy(
					node.Keys,
					splitPoint + 1,
					newSibling.Keys,
					0,
					rightCount);

				Array.Copy(
					node.Children,
					splitPoint + 1,
					newSibling.Children,
					0,
					rightCount + 1);

				newSibling.KeysCount = rightCount;

				node.KeysCount = splitPoint;
			}

			// Insert the separator and the new sibling into the parent.
			Array.Copy(
				parent.Children,
				i + 1,
				parent.Children,
				i + 2,
				parent.KeysCount - i);

			parent.Children[i + 1] = newSibling;

			Array.Copy(
				parent.Keys,
				i,
				parent.Keys,
				i + 1,
				parent.KeysCount - i);

			parent.Keys[i] = separator;

			parent.KeysCount++;
		}

		private void Rebalance(
			BPlusTreeNode<T> node,
			int keyIndex)
		{
			if (keyIndex != 0
				&& node.Children[keyIndex - 1]
					.KeysCount >= halfDegree)
			{
				BorrowFromPrev(
					node,
					keyIndex);
			}
			else if (keyIndex != node.KeysCount
				&& node.Children[keyIndex + 1]
					.KeysCount >= halfDegree)
			{
				BorrowFromNext(
					node,
					keyIndex);
			}
			else
			{
				if (keyIndex != node.KeysCount)
				{
					Merge(
						node,
						keyIndex);
				}
				else
				{
					Merge(
						node,
						keyIndex - 1);
				}
			}
		}

		private void BorrowFromPrev(
			BPlusTreeNode<T> node,
			int keyIndex)
		{
			BPlusTreeNode<T> child = node.Children[keyIndex];

			BPlusTreeNode<T> sibling = node.Children[keyIndex - 1];

			Array.Copy(
				child.Keys,
				0,
				child.Keys,
				1,
				child.KeysCount);

			if (child.IsLeaf)
			{
				// Leaf borrow: rotate directly between leaves; the parent
				// separator becomes the child's new minimum key.
				child.Keys[0] = sibling.Keys[sibling.KeysCount - 1];

				node.Keys[keyIndex - 1] = child.Keys[0];
			}
			else
			{
				// Internal borrow: rotate through the parent (the parent
				// separator comes down, the sibling's last separator goes
				// up), and the sibling's last child moves over.
				Array.Copy(
					child.Children,
					0,
					child.Children,
					1,
					child.KeysCount + 1);

				child.Keys[0] = node.Keys[keyIndex - 1];

				child.Children[0] = sibling.Children[sibling.KeysCount];

				node.Keys[keyIndex - 1] = sibling.Keys[sibling.KeysCount - 1];
			}

			child.KeysCount++;

			sibling.KeysCount--;
		}

		private void BorrowFromNext(
			BPlusTreeNode<T> node,
			int keyIndex)
		{
			BPlusTreeNode<T> child = node.Children[keyIndex];

			BPlusTreeNode<T> sibling = node.Children[keyIndex + 1];

			if (child.IsLeaf)
			{
				// Leaf borrow: rotate directly between leaves; the parent
				// separator becomes the sibling's new minimum key.
				child.Keys[child.KeysCount] = sibling.Keys[0];
			}
			else
			{
				// Internal borrow: rotate through the parent and move the
				// sibling's first child over.
				child.Keys[child.KeysCount] = node.Keys[keyIndex];

				child.Children[child.KeysCount + 1] = sibling.Children[0];

				node.Keys[keyIndex] = sibling.Keys[0];
			}

			child.KeysCount++;

			Array.Copy(
				sibling.Keys,
				1,
				sibling.Keys,
				0,
				sibling.KeysCount - 1);

			if (!sibling.IsLeaf)
			{
				Array.Copy(
					sibling.Children,
					1,
					sibling.Children,
					0,
					sibling.KeysCount);
			}

			sibling.KeysCount--;

			if (child.IsLeaf)
			{
				// The parent separator becomes the sibling's new minimum
				// key (after the shift).
				node.Keys[keyIndex] = sibling.Keys[0];
			}
		}

		private void Merge(
			BPlusTreeNode<T> node,
			int keyIndex)
		{
			BPlusTreeNode<T> child = node.Children[keyIndex];

			BPlusTreeNode<T> sibling = node.Children[keyIndex + 1];

			if (child.IsLeaf)
			{
				// Leaf merge: concatenate the sibling's keys; the parent
				// separator is just a copy and is removed from the parent
				// below. Keep the leaf chain intact.
				Array.Copy(
					sibling.Keys,
					0,
					child.Keys,
					child.KeysCount,
					sibling.KeysCount);

				child.KeysCount += sibling.KeysCount;

				child.Next = sibling.Next;
			}
			else
			{
				// Internal merge: the parent separator comes down between
				// the two halves.
				child.Keys[child.KeysCount] = node.Keys[keyIndex];

				child.Children[child.KeysCount + 1] = sibling.Children[0];

				Array.Copy(
					sibling.Keys,
					0,
					child.Keys,
					child.KeysCount + 1,
					sibling.KeysCount);

				Array.Copy(
					sibling.Children,
					0,
					child.Children,
					child.KeysCount + 1,
					sibling.KeysCount + 1);

				child.KeysCount += sibling.KeysCount + 1;
			}

			// Remove the separator and the absorbed sibling from the parent.
			Array.Copy(
				node.Keys,
				keyIndex + 1,
				node.Keys,
				keyIndex,
				node.KeysCount - keyIndex - 1);

			Array.Copy(
				node.Children,
				keyIndex + 2,
				node.Children,
				keyIndex + 1,
				node.KeysCount - keyIndex - 1);

			node.KeysCount--;

			FreeNode(sibling);
		}

		#endregion

		#region Cleanup

		public void RecursiveClear(
			BPlusTreeNode<T> node)
		{
			if (!node.IsLeaf
				&& node.Children != null)
			{
				for (int i = 0; i <= node.KeysCount; i++)
				{
					if (node.Children[i] != null)
					{
						RecursiveClear(
							node.Children[i]);
					}
				}
			}

			FreeNode(node);
		}

		#endregion


		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public void Cleanup()
		{
			Clear();

			if (nodePool is ICleanuppable cleanuppablePool)
			{
				cleanuppablePool.Cleanup();
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Clear();

			if (nodePool is IDisposable disposablePool)
			{
				disposablePool.Dispose();
			}
		}

		#endregion

		#endregion
	}
}
