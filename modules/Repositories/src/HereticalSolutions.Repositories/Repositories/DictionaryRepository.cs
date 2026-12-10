using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.Stateful;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// Dictionary-backed <see cref="IRepository{TKey, TValue}"/>: hash map,
	/// O(1) average access.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="IRepositoryFactory"/> and program against
	/// <see cref="IRepository{TKey, TValue}"/>.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public class DictionaryRepository<TKey, TValue>
		: IRepository<TKey, TValue>,
		  IGenericClonable<IReadOnlyRepository<TKey, TValue>>,
		  IGenericClonable<IRepository<TKey, TValue>>
	{
		private readonly Dictionary<TKey, TValue> database;

		private readonly RepositoryFactory repositoryFactory;

		private readonly ILogger logger;

		public DictionaryRepository(
			Dictionary<TKey, TValue> database,
			RepositoryFactory repositoryFactory,
			ILogger logger)
		{
			this.database = database;

			this.repositoryFactory = repositoryFactory;

			this.logger = logger;
		}

		#region IRepository

		public void Add(
			TKey key,
			TValue value)
		{
			if (database.ContainsKey(key))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"KEY ALREADY PRESENT: {key}"),
					nameof(key));
			}

			database.Add(
				key,
				value);
		}

		public bool TryAdd(
			TKey key,
			TValue value)
		{
			return database.TryAdd(
				key,
				value);
		}

		public void Update(
			TKey key,
			TValue value)
		{
			if (!database.ContainsKey(key))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"KEY NOT FOUND: {key}"));
			}

			database[key] = value;
		}

		public bool TryUpdate(
			TKey key,
			TValue value)
		{
			if (!database.ContainsKey(key))
			{
				return false;
			}

			database[key] = value;

			return true;
		}

		public void AddOrUpdate(
			TKey key,
			TValue value)
		{
			database[key] = value;
		}

		public void Remove(
			TKey key)
		{
			if (!database.Remove(key))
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
			return database.Remove(key);
		}

		public void Clear()
		{
			database.Clear();
		}

		/// <inheritdoc/>
		public TValue this[TKey key]
		{
			get
			{
				if (!database.TryGetValue(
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
				database[key] = value;
			}
		}

		#endregion

		#region IReadOnlyRepository

		public bool Has(
			TKey key)
		{
			return database.ContainsKey(key);
		}

		public TValue Get(
			TKey key)
		{
			if (!database.TryGetValue(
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
			return database.TryGetValue(
				key,
				out value);
		}

		public int Count
		{
			get { return database.Count; }
		}

		public IEnumerable<TKey> Keys
		{
			get { return database.Keys; }
		}

		public IEnumerable<TValue> Values
		{
			get { return database.Values; }
		}

		#endregion

		#region IGenericClonable

		/// <inheritdoc/>
		IReadOnlyRepository<TKey, TValue>
			IGenericClonable<IReadOnlyRepository<TKey, TValue>>.Clone()
		{
			return repositoryFactory.CloneDictionaryRepository(
				database,
				logger);
		}

		/// <inheritdoc/>
		IRepository<TKey, TValue>
			IGenericClonable<IRepository<TKey, TValue>>.Clone()
		{
			return repositoryFactory.CloneDictionaryRepository(
				database,
				logger);
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			foreach (var value in database.Values)
			{
				if (value is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			database.Clear();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var value in database.Values)
			{
				if (value is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			database.Clear();

			if (database is IDisposable disposableDatabase)
			{
				disposableDatabase.Dispose();
			}
		}

		#endregion
	}
}
