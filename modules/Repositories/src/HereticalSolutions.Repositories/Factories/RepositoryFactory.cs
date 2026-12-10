using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Stateful;

namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds dictionary-backed repositories and instance repositories.
	/// The optional <see cref="ILoggerResolver"/> is used only to format
	/// exception messages on throwing paths — happy-path reads and writes
	/// never log.
	/// </summary>
	public class RepositoryFactory
		: IRepositoryFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public RepositoryFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region IRepositoryFactory

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildDictionaryRepository<TKey, TValue>()
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryRepository<TKey, TValue>>();

			return new DictionaryRepository<TKey, TValue>(
				new Dictionary<TKey, TValue>(),
				this,
				logger);
		}

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildDictionaryRepository<TKey, TValue>(
				IEqualityComparer<TKey> comparer)
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryRepository<TKey, TValue>>();

			return new DictionaryRepository<TKey, TValue>(
				new Dictionary<TKey, TValue>(comparer),
				this,
				logger);
		}

		/// <inheritdoc/>
		public IInstanceRepository
			BuildDictionaryInstanceRepository()
		{
			return new DictionaryInstanceRepository(
				BuildDictionaryRepository<Type, object>(),
				this);
		}

		#endregion

		#region Dictionary repository

		/// <summary>
		/// Builds a dictionary-backed repository over a pre-built backing
		/// store (used as-is, not copied).
		/// </summary>
		public DictionaryRepository<TKey, TValue>
			BuildDictionaryRepository<TKey, TValue>(
				Dictionary<TKey, TValue> database)
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryRepository<TKey, TValue>>();

			return new DictionaryRepository<TKey, TValue>(
				database,
				this,
				logger);
		}

		/// <summary>
		/// Shallow-clones the mapping into a fresh backing store (preserving
		/// the comparer). Values are not cloned.
		/// </summary>
		public DictionaryRepository<TKey, TValue>
			CloneDictionaryRepository<TKey, TValue>(
				Dictionary<TKey, TValue> contents,
				ILogger logger)
		{
			return new DictionaryRepository<TKey, TValue>(
				new Dictionary<TKey, TValue>(
					contents,
					contents.Comparer),
				this,
				logger);
		}

		#endregion

		#region Dictionary instance repository

		/// <summary>
		/// Builds an instance repository over a pre-built backing repository
		/// (used as-is, not copied).
		/// </summary>
		public DictionaryInstanceRepository
			BuildDictionaryInstanceRepository(
				IRepository<Type, object> database)
		{
			return new DictionaryInstanceRepository(
				database,
				this);
		}

		/// <summary>
		/// Shallow-clones the registry. The backing repository must
		/// implement <see cref="IGenericClonable{T}"/> of
		/// <c>IRepository&lt;Type, object&gt;</c>. Values are not cloned.
		/// </summary>
		public DictionaryInstanceRepository
			CloneDictionaryInstanceRepository(
				IRepository<Type, object> contents)
		{
			if (contents is not IGenericClonable<IRepository<Type, object>> clonableContents)
			{
				throw new ArgumentException(
					"CONTENTS MUST IMPLEMENT IGenericClonable<IRepository<Type, object>>",
					nameof(contents));
			}

			return new DictionaryInstanceRepository(
				clonableContents.Clone(),
				this);
		}

		#endregion
	}
}
