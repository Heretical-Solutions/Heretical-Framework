using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories.Concurrent
{
	/// <summary>
	/// Thread-safe <see cref="IInstanceRepository"/>: a guard over a base
	/// (single-threaded) instance repository. Every operation is atomic
	/// under a single per-instance lock.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from the concurrent factory
	/// and program against <see cref="IInstanceRepository"/>.
	/// </remarks>
	public class ConcurrentDictionaryInstanceRepository
		: IInstanceRepository
	{
		private readonly IInstanceRepository innerRepository;

		private readonly object repositoryLock;

		public ConcurrentDictionaryInstanceRepository(
			IInstanceRepository innerRepository,
			object repositoryLock)
		{
			this.innerRepository = innerRepository;

			this.repositoryLock = repositoryLock;
		}

		#region IInstanceRepository

		/// <inheritdoc/>
		public void Add<TValue>(
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.Add<TValue>(value);
			}
		}

		/// <inheritdoc/>
		public void Add(
			Type valueType,
			object valueObject)
		{
			lock (repositoryLock)
			{
				innerRepository.Add(
					valueType,
					valueObject);
			}
		}

		/// <inheritdoc/>
		public bool TryAdd<TValue>(
			TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryAdd<TValue>(value);
			}
		}

		/// <inheritdoc/>
		public bool TryAdd(
			Type valueType,
			object valueObject)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryAdd(
					valueType,
					valueObject);
			}
		}

		/// <inheritdoc/>
		public void Update<TValue>(
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.Update<TValue>(value);
			}
		}

		/// <inheritdoc/>
		public void Update(
			Type valueType,
			object valueObject)
		{
			lock (repositoryLock)
			{
				innerRepository.Update(
					valueType,
					valueObject);
			}
		}

		/// <inheritdoc/>
		public bool TryUpdate<TValue>(
			TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryUpdate<TValue>(value);
			}
		}

		/// <inheritdoc/>
		public bool TryUpdate(
			Type valueType,
			object valueObject)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryUpdate(
					valueType,
					valueObject);
			}
		}

		/// <inheritdoc/>
		public void AddOrUpdate<TValue>(
			TValue value)
		{
			lock (repositoryLock)
			{
				innerRepository.AddOrUpdate<TValue>(value);
			}
		}

		/// <inheritdoc/>
		public void AddOrUpdate(
			Type valueType,
			object valueObject)
		{
			lock (repositoryLock)
			{
				innerRepository.AddOrUpdate(
					valueType,
					valueObject);
			}
		}

		/// <inheritdoc/>
		public object this[Type valueType]
		{
			get
			{
				lock (repositoryLock)
				{
					return innerRepository[valueType];
				}
			}

			set
			{
				lock (repositoryLock)
				{
					innerRepository[valueType] = value;
				}
			}
		}

		/// <inheritdoc/>
		public void Remove<TValue>()
		{
			lock (repositoryLock)
			{
				innerRepository.Remove<TValue>();
			}
		}

		/// <inheritdoc/>
		public void Remove(
			Type valueType)
		{
			lock (repositoryLock)
			{
				innerRepository.Remove(valueType);
			}
		}

		/// <inheritdoc/>
		public bool TryRemove<TValue>()
		{
			lock (repositoryLock)
			{
				return innerRepository.TryRemove<TValue>();
			}
		}

		/// <inheritdoc/>
		public bool TryRemove(
			Type valueType)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryRemove(valueType);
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

		#region IReadOnlyInstanceRepository

		/// <inheritdoc/>
		public bool Has<TValue>()
		{
			lock (repositoryLock)
			{
				return innerRepository.Has<TValue>();
			}
		}

		/// <inheritdoc/>
		public bool Has(
			Type valueType)
		{
			lock (repositoryLock)
			{
				return innerRepository.Has(valueType);
			}
		}

		/// <inheritdoc/>
		public TValue Get<TValue>()
		{
			lock (repositoryLock)
			{
				return innerRepository.Get<TValue>();
			}
		}

		/// <inheritdoc/>
		public object Get(
			Type valueType)
		{
			lock (repositoryLock)
			{
				return innerRepository.Get(valueType);
			}
		}

		/// <inheritdoc/>
		public bool TryGet<TValue>(
			out TValue value)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryGet<TValue>(
					out value);
			}
		}

		/// <inheritdoc/>
		public bool TryGet(
			Type valueType,
			out object valueObject)
		{
			lock (repositoryLock)
			{
				return innerRepository.TryGet(
					valueType,
					out valueObject);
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
		public System.Collections.Generic.IEnumerable<Type> Keys
		{
			get
			{
				lock (repositoryLock)
				{
					// Live view, NOT a snapshot — same rule as the
					// concurrent repository guard.
					return innerRepository.Keys;
				}
			}
		}

		/// <inheritdoc/>
		public System.Collections.Generic.IEnumerable<object> Values
		{
			get
			{
				lock (repositoryLock)
				{
					// Live view, NOT a snapshot — same rule as the
					// concurrent repository guard.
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
