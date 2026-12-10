using System.Threading;
using HereticalSolutions.Collections;

namespace HereticalSolutions.Collections.Concurrent
{
	/// <summary>
	/// Thread-safe B+ tree set: wraps a core tree (pooled nodes, struct
	/// enumerables) with a <see cref="ReaderWriterLockSlim"/>
	/// (<see cref="LockRecursionPolicy.NoRecursion"/>).
	/// </summary>
	/// <remarks>
	/// Reads (<see cref="Search"/>, <see cref="Count"/>) proceed in
	/// parallel under the read lock; mutations
	/// (<see cref="Insert(T)"/>, <see cref="TryInsert(T)"/>,
	/// <see cref="Remove(T)"/>, <see cref="Clear"/>) serialize under the
	/// write lock.
	///
	/// <see cref="All"/> materializes a SNAPSHOT under the read lock (an
	/// allocating path, unlike the core tree's zero-alloc live
	/// enumeration): the read lock is never held across the caller's
	/// enumeration, so writers are never blocked by in-flight
	/// enumerations, and an enumeration can never observe torn state.
	///
	/// <see cref="Cleanup"/>/<see cref="Dispose"/> must be called
	/// quiescent (no active readers/writers).
	/// </remarks>
	/// <typeparam name="T">Key type.</typeparam>
	public class ConcurrentBPlusTree<T>
		: IBPlusTree<T>
	{
		private readonly IBPlusTree<T> tree;

		private readonly ReaderWriterLockSlim rwLock;

		public ConcurrentBPlusTree(
			IBPlusTree<T> tree,
			ReaderWriterLockSlim rwLock)
		{
			this.tree = tree;

			this.rwLock = rwLock;
		}

		#region IBPlusTree

		/// <inheritdoc/>
		public bool Search(
			T key)
		{
			rwLock.EnterReadLock();

			try
			{
				return tree.Search(
					key);
			}
			finally
			{
				rwLock.ExitReadLock();
			}
		}

		/// <inheritdoc/>
		public void Insert(
			T key)
		{
			rwLock.EnterWriteLock();

			try
			{
				tree.Insert(
					key);
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public bool TryInsert(
			T key)
		{
			rwLock.EnterWriteLock();

			try
			{
				return tree.TryInsert(
					key);
			}
			finally
			{
				rwLock.ExitWriteLock();
			}
		}

		/// <inheritdoc/>
		public bool Remove(
			T key)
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
		public BPlusTreeEnumerable<T> All
		{
			get
			{
				rwLock.EnterReadLock();

				try
				{
					// Materialize a snapshot under the read lock. The
					// core tree's live enumeration is zero-alloc; the
					// snapshot array is the one (documented) allocation.
					int count = tree.Count;

					var snapshot = new T[count];

					int i = 0;

					foreach (var key in tree.All)
					{
						snapshot[i++] = key;
					}

					return new BPlusTreeEnumerable<T>(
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
