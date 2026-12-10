using System;
using System.Collections.Generic;

using HereticalSolutions.Collections;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.Stateful;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// B+ tree–backed <see cref="IRepository{TKey, TValue}"/> over
	/// <see cref="IBPlusTreeMap{TKey, TValue}"/>. Keys are ordered via
	/// <see cref="Comparer{T}.Default"/> (keys must be meaningfully
	/// comparable); <see cref="Keys"/> and <see cref="Values"/> enumerate in
	/// ascending key order — an implementation property, not a contract
	/// promise.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="IBPlusTreeRepositoryFactory"/> and program against
	/// <see cref="IRepository{TKey, TValue}"/>.
	/// The underlying tree's insert does not deduplicate keys, so every
	/// write path here guards with a search / remove first (normalized
	/// semantics identical to the dictionary backing).
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public class BPlusTreeRepository<TKey, TValue>
		: IRepository<TKey, TValue>,
		  IGenericClonable<IReadOnlyRepository<TKey, TValue>>,
		  IGenericClonable<IRepository<TKey, TValue>>
	{
		private readonly BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory;

		private readonly IBPlusTreeMap<TKey, TValue> treeMap;

		private readonly ILogger logger;

		public BPlusTreeRepository(
			BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory,
			IBPlusTreeMap<TKey, TValue> treeMap,
			ILogger logger)
		{
			this.bPlusTreeRepositoryFactory = bPlusTreeRepositoryFactory
				?? throw new ArgumentNullException(
					nameof(bPlusTreeRepositoryFactory));

			this.treeMap = treeMap
				?? throw new ArgumentNullException(
					nameof(treeMap));

			this.logger = logger;
		}

		#region IRepository

		public void Add(
			TKey key,
			TValue value)
		{
			if (treeMap.Search(
				key,
				out _))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"KEY ALREADY PRESENT: {key}"),
					nameof(key));
			}

			treeMap.Insert(
				key,
				value);
		}

		public bool TryAdd(
			TKey key,
			TValue value)
		{
			if (treeMap.Search(
				key,
				out _))
			{
				return false;
			}

			treeMap.Insert(
				key,
				value);

			return true;
		}

		public void Update(
			TKey key,
			TValue value)
		{
			if (!treeMap.Remove(key))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"KEY NOT FOUND: {key}"));
			}

			treeMap.Insert(
				key,
				value);
		}

		public bool TryUpdate(
			TKey key,
			TValue value)
		{
			if (!treeMap.Remove(key))
			{
				return false;
			}

			treeMap.Insert(
				key,
				value);

			return true;
		}

		public void AddOrUpdate(
			TKey key,
			TValue value)
		{
			// The tree's Insert does not deduplicate keys — remove first to
			// keep upsert semantics identical to the dictionary backing.
			treeMap.Remove(key);

			treeMap.Insert(
				key,
				value);
		}

		public void Remove(
			TKey key)
		{
			if (!treeMap.Remove(key))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"KEY NOT FOUND: {key}"));
			}
		}

		public bool TryRemove(
			TKey key)
		{
			return treeMap.Remove(key);
		}

		public void Clear()
		{
			treeMap.Clear();
		}

		/// <inheritdoc/>
		public TValue this[TKey key]
		{
			get
			{
				if (!treeMap.Search(
					key,
					out var value))
				{
					throw new KeyNotFoundException(
						logger.TryFormatException(
							GetType(),
							$"KEY NOT FOUND: {key}"));
				}

				return value;
			}

			set
			{
				AddOrUpdate(
					key,
					value);
			}
		}

		#endregion

		#region IReadOnlyRepository

		public bool Has(
			TKey key)
		{
			return treeMap.Search(
				key,
				out _);
		}

		public TValue Get(
			TKey key)
		{
			if (!treeMap.Search(
				key,
				out var value))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"KEY NOT FOUND: {key}"));
			}

			return value;
		}

		public bool TryGet(
			TKey key,
			out TValue value)
		{
			return treeMap.Search(
				key,
				out value);
		}

		public int Count => treeMap.Count;

		public IEnumerable<TKey> Keys => treeMap.AllKeys;

		public IEnumerable<TValue> Values => treeMap.AllValues;

		#endregion

		#region IGenericClonable

		/// <inheritdoc/>
		IReadOnlyRepository<TKey, TValue>
			IGenericClonable<IReadOnlyRepository<TKey, TValue>>.Clone()
		{
			return bPlusTreeRepositoryFactory.CloneBPlusTreeRepository(
				treeMap,
				logger);
		}

		/// <inheritdoc/>
		IRepository<TKey, TValue>
			IGenericClonable<IRepository<TKey, TValue>>.Clone()
		{
			return bPlusTreeRepositoryFactory.CloneBPlusTreeRepository(
				treeMap,
				logger);
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			foreach (var value in treeMap.AllValues)
			{
				if (value is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			treeMap.Clear();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var value in treeMap.AllValues)
			{
				if (value is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			treeMap.Clear();

			if (treeMap is IDisposable disposableTreeMap)
			{
				disposableTreeMap.Dispose();
			}
		}

		#endregion
	}
}
