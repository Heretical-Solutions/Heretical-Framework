using System.Collections.Generic;
using HereticalSolutions.Collections;

namespace HereticalSolutions.Collections.Concurrent.Factories
{
	/// <summary>
	/// Factory for the thread-safe collections. Concurrent trees implement the
	/// same
	/// <see cref="IBPlusTree{T}"/>/<see cref="IBPlusTreeMap{TKey, TValue}"/>
	/// contracts as the core — callers swap factories, not APIs.
	/// </summary>
	public interface IConcurrentCollectionFactory
	{
		/// <summary>
		/// Default B+ tree degree. Must be even and at least 4.
		/// </summary>
		const int DEFAULT_B_PLUS_TREE_DEGREE = 32;

		/// <summary>
		/// Builds a bounded multi-producer multi-consumer ring buffer.
		/// </summary>
		/// <exception cref="System.ArgumentException">
		/// <paramref name="capacity"/> &lt; 1.
		/// </exception>
		IConcurrentCircularBuffer<T> BuildMPMCCircularBuffer<T>(
			int capacity);

		/// <summary>
		/// Builds a thread-safe (reader/writer-locked) pooled B+ tree set.
		/// </summary>
		/// <param name="degree">Node degree — EVEN and &gt;= 4 (merge
		/// capacity invariant, see the core factory).</param>
		/// <param name="comparer">Key comparer; null →
		/// <see cref="Comparer{T}.Default"/>.</param>
		IBPlusTree<T> BuildConcurrentBPlusTree<T>(
			int degree = DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<T> comparer = null);

		/// <summary>
		/// Builds a thread-safe (reader/writer-locked) pooled B+ tree map.
		/// </summary>
		/// <param name="degree">Node degree — EVEN and &gt;= 4 (merge
		/// capacity invariant, see the core factory).</param>
		/// <param name="comparer">Key comparer; null →
		/// <see cref="Comparer{T}.Default"/>.</param>
		IBPlusTreeMap<TKey, TValue> BuildConcurrentBPlusTreeMap<TKey, TValue>(
			int degree = DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<TKey> comparer = null);
	}
}
