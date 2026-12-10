using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// B+ tree set: every key lives in a leaf; internal nodes hold
	/// separator keys only (each separator is the minimum key of the
	/// subtree to its right). Leaves are linked so <see cref="Count"/> and
	/// <see cref="All"/> enumerate in ascending key order.
	/// </summary>
	/// <remarks>
	/// Nodes are pooled internally: structural operations produce no GC
	/// allocations after warm-up, and <see cref="All"/> is a struct
	/// enumerable (boxing it to <see cref="System.Collections.Generic.IEnumerable{T}"/>
	/// allocates — use that path only for LINQ/debug).
	///
	/// Keys are ordered via the comparer injected at construction
	/// (<see cref="System.Collections.Generic.Comparer{T}.Default"/> when
	/// none is given); the comparer is a tree-lifetime constant.
	///
	/// Single-threaded. Mutating the tree during enumeration is undefined.
	/// </remarks>
	/// <typeparam name="T">Key type.</typeparam>
	public interface IBPlusTree<T>
		: ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Returns true when <paramref name="key"/> is present.
		/// </summary>
		bool Search(
			T key);

		/// <summary>
		/// Inserts <paramref name="key"/>. Does NOT deduplicate — guard
		/// with <see cref="Search(T)"/> first or use
		/// <see cref="TryInsert(T)"/> when uniqueness matters.
		/// </summary>
		void Insert(
			T key);

		/// <summary>
		/// Inserts <paramref name="key"/> only when absent.
		/// </summary>
		/// <returns>False when the key was already present.</returns>
		bool TryInsert(
			T key);

		/// <summary>
		/// Removes <paramref name="key"/>. False when absent. Freed nodes
		/// return to the tree's node pool.
		/// </summary>
		bool Remove(
			T key);

		/// <summary>
		/// Key count (all keys live in leaves; O(n) leaf walk).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Struct enumerable over all keys, ascending. Do not mutate the
		/// tree while enumerating.
		/// </summary>
		BPlusTreeEnumerable<T> All { get; }

		/// <summary>
		/// Empties the tree; all nodes return to the pool. The tree stays
		/// usable.
		/// </summary>
		void Clear();

		/// <summary>
		/// <see cref="Clear"/> plus cleanup of the owned node pool.
		/// </summary>
		new void Cleanup();

		/// <summary>
		/// <see cref="Cleanup"/> plus disposal of the owned node pool. The
		/// tree must not be used afterwards.
		/// </summary>
		new void Dispose();
	}
}
