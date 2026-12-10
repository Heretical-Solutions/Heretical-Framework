using System.Threading;
using HereticalSolutions.Collections;

namespace HereticalSolutions.Collections.Concurrent
{
	/// <summary>
	/// Thread-safe B+ tree map: wraps a core tree (pooled nodes, struct
	/// enumerables) with a <see cref="ReaderWriterLockSlim"/>
	/// (<see cref="LockRecursionPolicy.NoRecursion"/>). Same contract as
	/// <see cref="ConcurrentBPlusTree{T}"/> — reads in parallel, writes
	/// serialized, <see cref="AllKeys"/>/<see cref="AllValues"/> are
	/// snapshots materialized under the read lock (allocating path).
	/// </summary>
	/// <typeparam name="TKey">Key type.</typeparam>
	/// <typeparam name="TValue">Value type.</typeparam>
	public class ConcurrentBPlusTreeMap<TKey, TValue>
		: IBPlusTreeMap<TKey, TValue>
	{
		private readonly IBPlusTreeMap<TKey, TValue> tree;

		private readonly ReaderWriterLockSlim rwLock;

		public ConcurrentBPlusTreeMap(
			IBPlusTreeMap<TKey, TValue> tree,
			ReaderWriterLockSlim rwLock)
		{
			this.tree = tree;

			this.rwLock = rwLock;
		}

		#region IBPlusTreeMap

		/// <inheritdoc/>
		public bool Search(
			TKey key,
			out TValue value)
		{
			rwLock.EnterReadLock();

			try
			{
				return tree.Search(
					key,
					out value);
			}
			finally
			{
				rwLock.ExitReadLock();
			}
		}

		/// <inheritdoc/>
		public void Insert(
			TKey key,
			TValue value)
		{
			rwLock.EnterWriteLock();

			try
			{
				tree.Insert(
					key,
					value);
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public bool TryInsert(
			TKey key,
			TValue value)
		{
			rwLock.EnterWriteLock();

			try
			{
				return tree.TryInsert(
					key,
					value);
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public bool Remove(
			TKey key)
		{
			rwLock.EnterWriteLock();

			try
			{
				return tree.Remove(
					key);
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public int Count
		{
			get
			{
				rwLock.EnterReadLock();

				try
				{
					return tree.Count;
				}
				finally
				{
					rwLock.ExitReadLock();
				}
			}
		}

		/// <inheritdoc/>
		public BPlusTreeMapKeyEnumerable<TKey, TValue> AllKeys
		{
			get
			{
				rwLock.EnterReadLock();

				try
				{
					int count = tree.Count;

					var snapshot = new TKey[count];

					int i = 0;

					foreach (var key in tree.AllKeys)
					{
						snapshot[i++] = key;
					}

					return new BPlusTreeMapKeyEnumerable<TKey, TValue>(
						snapshot);
				}
				finally
				{
					rwLock.ExitReadLock();
				}
			}
		}

		/// <inheritdoc/>
		public BPlusTreeMapValueEnumerable<TKey, TValue> AllValues
		{
			get
			{
				rwLock.EnterReadLock();

				try
				{
					int count = tree.Count;

					var snapshot = new TValue[count];

					int i = 0;

					foreach (var value in tree.AllValues)
					{
						snapshot[i++] = value;
					}

					return new BPlusTreeMapValueEnumerable<TKey, TValue>(
						snapshot);
				}
				finally
				{
					rwLock.ExitReadLock();
				}
			}
		}

		/// <inheritdoc/>
		public void Clear()
		{
			rwLock.EnterWriteLock();

			try
			{
				tree.Clear();
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public void Cleanup()
		{
			rwLock.EnterWriteLock();

			try
			{
				tree.Cleanup();
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			rwLock.EnterWriteLock();

			try
			{
				tree.Dispose();
			}
			finally
			{
				rwLock.ExitWriteLock();
			}

			rwLock.Dispose();
		}

		#endregion
	}
}
