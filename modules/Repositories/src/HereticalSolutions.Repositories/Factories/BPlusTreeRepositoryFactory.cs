using HereticalSolutions.Collections;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds B+ tree–backed repositories. The optional
	/// <see cref="ILoggerResolver"/> is used only to format exception
	/// messages on throwing paths — happy-path reads and writes never log.
	/// </summary>
	/// <remarks>
	/// The tree backing is injected through the
	/// <see cref="ICollectionFactory"/> contract, so callers compose their
	/// own degree/comparer/node-pool strategy rather than depending on one
	/// concrete collection factory.
	/// </remarks>
	public class BPlusTreeRepositoryFactory
		: IBPlusTreeRepositoryFactory
	{
		private readonly ICollectionFactory collectionFactory;

		private readonly ILoggerResolver loggerResolver;

		public BPlusTreeRepositoryFactory(
			ICollectionFactory collectionFactory,
			ILoggerResolver loggerResolver)
		{
			this.collectionFactory = collectionFactory;

			this.loggerResolver = loggerResolver;
		}

		#region IBPlusTreeRepositoryFactory

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildBPlusTreeRepository<TKey, TValue>()
		{
			ILogger logger = loggerResolver
				?.GetLogger<BPlusTreeRepository<TKey, TValue>>();

			return new BPlusTreeRepository<TKey, TValue>(
				this,
				collectionFactory.BuildBPlusTreeMap<TKey, TValue>(),
				logger);
		}

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildBPlusTreeRepository<TKey, TValue>(
				IBPlusTreeMap<TKey, TValue> database)
		{
			ILogger logger = loggerResolver
				?.GetLogger<BPlusTreeRepository<TKey, TValue>>();

			return new BPlusTreeRepository<TKey, TValue>(
				this,
				database,
				logger);
		}

		#endregion

		/// <summary>
		/// Shallow-clones the mapping into a fresh default-degree tree.
		/// Values are not cloned.
		/// </summary>
		public BPlusTreeRepository<TKey, TValue>
			CloneBPlusTreeRepository<TKey, TValue>(
				IBPlusTreeMap<TKey, TValue> contents,
				ILogger logger)
		{
			var result = new BPlusTreeRepository<TKey, TValue>(
				this,
				collectionFactory.BuildBPlusTreeMap<TKey, TValue>(),
				logger);

			foreach (var key in contents.AllKeys)
			{
				contents.Search(
					key,
					out var value);

				result.Add(
					key,
					value);
			}

			return result;
		}
	}
}
