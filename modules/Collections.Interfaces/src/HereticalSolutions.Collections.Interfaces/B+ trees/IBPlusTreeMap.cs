using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// B+ tree map: every key/value pair lives in a leaf; internal nodes
	/// hold separator keys only (each separator is the minimum key of the
	/// subtree to its right). Leaves are linked so <see cref="Count"/>,
	/// <see cref="AllKeys"/> and <see cref="AllValues"/> enumerate in
	/// ascending key order.
	/// </summary>
	/// <remarks>
	/// Nodes are pooled internally: structural operations produce no GC
	/// allocations after warm-up, and <see cref="AllKeys"/> /
	/// <see cref="AllValues"/> are struct enumerables (boxing them to
	/// <see cref="System.Collections.Generic.IEnumerable{T}"/> allocates —
	/// use that path only for LINQ/debug).
	///
	/// Keys are ordered via the comparer injected at construction
	/// (<see cref="System.Collections.Generic.Comparer{T}.Default"/> when
	/// none is given); the comparer is a tree-lifetime constant.
	///
	/// Single-threaded. Mutating the tree during enumeration is undefined.
	/// </remarks>
	/// <typeparam name="TKey">Key type.</typeparam>
	/// <typeparam name="TValue">Value type.</typeparam>
	public interface IBPlusTreeMap<TKey, TValue>
		: ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Returns true and the value when <paramref name="key"/> is
		/// present; otherwise false and <c>default</c>.
		/// </summary>
		bool Search(
			TKey key,
			out TValue value);

		/// <summary>
		/// Inserts the pair. Does NOT deduplicate keys — guard with
		/// <see cref="Search(TKey, out TValue)"/> first or use
		/// <see cref="TryInsert(TKey, TValue)"/> when uniqueness matters.
		/// </summary>
		void Insert(
			TKey key,
			TValue value);

		/// <summary>
		/// Inserts the pair only when <paramref name="key"/> is absent.
		/// </summary>
		/// <returns>False when the key was already present.</returns>
		bool TryInsert(
			TKey key,
			TValue value);

		/// <summary>
		/// Removes <paramref name="key"/> (and its value). False when
		/// absent. Freed nodes return to the tree's node pool.
		/// </summary>
		bool Remove(
			TKey key);

		/// <summary>
		/// Pair count (all pairs live in leaves; O(n) leaf walk).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Struct enumerable over all keys, ascending. Do not mutate the
		/// tree while enumerating.
		/// </summary>
		BPlusTreeMapKeyEnumerable<TKey, TValue> AllKeys { get; }

		/// <summary>
		/// Struct enumerable over all values, in ascending key order. Do
		/// not mutate the tree while enumerating.
		/// </summary>
		BPlusTreeMapValueEnumerable<TKey, TValue> AllValues { get; }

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
