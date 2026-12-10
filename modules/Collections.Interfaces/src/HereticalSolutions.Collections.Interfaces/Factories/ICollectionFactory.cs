using System.Collections.Generic;

namespace HereticalSolutions.Collections
{
	/// <summary>
	/// Factory for the core collections. Returned containers allocate
	/// only at construction (buffer arrays, initial node pools); steady-
	/// state use produces no GC allocations after warm-up.
	/// </summary>
	public interface ICollectionFactory
	{
		/// <summary>
		/// Default B+ tree degree. Must be even and at least 4.
		/// </summary>
		const int DEFAULT_B_PLUS_TREE_DEGREE = 32;

		/// <summary>
		/// Builds a bounded single-threaded ring buffer.
		/// </summary>
		/// <exception cref="System.ArgumentException">
		/// <paramref name="capacity"/> &lt; 1.
		/// </exception>
		ICircularBuffer<T> BuildCircularBuffer<T>(
			int capacity);

		/// <summary>
		/// Builds a pooled B+ tree set.
		/// </summary>
		/// <param name="degree">Node degree (max keys per node is
		/// <c>degree - 1</c>). Must be EVEN and &gt;= 4 — the
		/// proactive-rebalance merge capacity invariant holds only for even
		/// degrees (see CollectionFactory.ValidateDegree).</param>
		/// <param name="comparer">Key comparer; null →
		/// <see cref="Comparer{T}.Default"/>.</param>
		/// <exception cref="System.ArgumentException">
		/// <paramref name="degree"/> &lt; 3.
		/// </exception>
		IBPlusTree<T> BuildBPlusTree<T>(
			int degree = DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<T> comparer = null);

		/// <summary>
		/// Builds a pooled B+ tree map.
		/// </summary>
		/// <param name="degree">Node degree (max keys per node is
		/// <c>degree - 1</c>). Must be EVEN and &gt;= 4 — the
		/// proactive-rebalance merge capacity invariant holds only for even
		/// degrees (see CollectionFactory.ValidateDegree).</param>
		/// <param name="comparer">Key comparer; null →
		/// <see cref="Comparer{T}.Default"/>.</param>
		/// <exception cref="System.ArgumentException">
		/// <paramref name="degree"/> &lt; 3.
		/// </exception>
		IBPlusTreeMap<TKey, TValue> BuildBPlusTreeMap<TKey, TValue>(
			int degree = DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<TKey> comparer = null);
	}
}
