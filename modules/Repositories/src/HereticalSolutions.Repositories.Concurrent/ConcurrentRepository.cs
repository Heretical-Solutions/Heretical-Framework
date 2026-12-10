using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories.Concurrent
{
	/// <summary>
	/// Thread-safe <see cref="IRepository{TKey, TValue}"/>: a guard over a
	/// base (single-threaded) repository of ANY backing. Every operation is
	/// atomic under a single per-instance lock — including compound ones
	/// (<see cref="TryAdd(TKey, TValue)"/> = check + insert,
	/// <see cref="TryUpdate(TKey, TValue)"/>, removals).
	/// </summary>
	/// <remarks>
	/// A single lock per instance means no intra-instance deadlock.
	/// Cross-instance lock ordering is the caller's responsibility.
	/// <para/>
	/// <see cref="Keys"/> and <see cref="Values"/> are live views of the
	/// underlying repository, NOT snapshots: the lock is released before
	/// the caller enumerates. Callers must not mutate the repository
	/// concurrently with enumeration (or synchronize externally).
	/// <para/>
	/// Implementation detail — obtain instances from the concurrent factory
	/// and program against <see cref="IRepository{TKey, TValue}"/>.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public class ConcurrentRepository<TKey, TValue>
		: IRepository<TKey, TValue>
	{
		private readonly IRepository<TKey, TValue> innerRepository;

		private readonly object repositoryLock;

		public ConcurrentRepository(
			IRepository<TKey, TValue> innerRepository,
			object repositoryLock)
		{
			this.innerRepository = innerRepository;

			this.repositoryLock = repositoryLock;
		}

		#region IRepository

		/// <inheritdoc/>
		public void Add(
			TKey key,
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.Add(
					key,
					value);
			}
		}

		/// <inheritdoc/>
		public bool TryAdd(
			TKey key,
			TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryAdd(
					key,
					value);
			}
		}

		/// <inheritdoc/>
		public void Update(
			TKey key,
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.Update(
					key,
					value);
			}
		}

		/// <inheritdoc/>
		public bool TryUpdate(
			TKey key,
			TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryUpdate(
					key,
					value);
			}
		}

		/// <inheritdoc/>
		public void AddOrUpdate(
			TKey key,
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.AddOrUpdate(
					key,
					value);
			}
		}

		/// <inheritdoc/>
		public TValue this[TKey key]
		{
			get
			{
				lock (repositoryLock)
				{
					return innerRepository[key];
				}
			}

			set
			{
				lock (repositoryLock)
				{
					innerRepository[key] = value;
				}
			}
		}

		/// <inheritdoc/>
		public void Remove(
			TKey key)
		{
			lock (repositoryLock)
			{
				innerRepository.Remove(key);
			}
		}

		/// <inheritdoc/>
		public bool TryRemove(
			TKey key)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryRemove(key);
			}
		}

		/// <inheritdoc/>
		public void Clear()
		{
			lock (repositoryLock)
			{
				innerRepository.Clear();
			}
		}

		#endregion

		#region IReadOnlyRepository

		/// <inheritdoc/>
		public bool Has(
			TKey key)
		{
			lock (repositoryLock)
			{
				return innerRepository.Has(key);
			}
		}

		/// <inheritdoc/>
		public TValue Get(
			TKey key)
		{
			lock (repositoryLock)
			{
				return innerRepository.Get(key);
			}
		}

		/// <inheritdoc/>
		public bool TryGet(
			TKey key,
			out TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryGet(
					key,
					out value);
			}
		}

		/// <inheritdoc/>
		public int Count
		{
			get
			{
				lock (repositoryLock)
				{
					return innerRepository.Count;
				}
			}
		}

		/// <inheritdoc/>
		public IEnumerable<TKey> Keys
		{
			get
			{
				lock (repositoryLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerRepository.Keys;
				}
			}
		}

		/// <inheritdoc/>
		public IEnumerable<TValue> Values
		{
			get
			{
				lock (repositoryLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerRepository.Values;
				}
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			lock (repositoryLock)
			{
				innerRepository.Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (repositoryLock)
			{
				innerRepository.Dispose();
			}
		}

		#endregion
	}
}
