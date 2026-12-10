using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Async.Factories
{
	/// <summary>
	/// Builds in-memory async repositories: async adapters over instances
	/// produced by the base factories.
	/// </summary>
	public class AsyncRepositoryFactory
		: IAsyncRepositoryFactory
	{
		private readonly RepositoryFactory repositoryFactory;

		private readonly BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory;

		public AsyncRepositoryFactory(
			RepositoryFactory repositoryFactory,
			BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory)
		{
			this.repositoryFactory = repositoryFactory;

			this.bPlusTreeRepositoryFactory = bPlusTreeRepositoryFactory;
		}

		#region IAsyncRepositoryFactory

		/// <inheritdoc/>
		public Task<IAsyncRepository<TKey, TValue>>
			BuildAsyncDictionaryRepository<TKey, TValue>(
				CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncRepository<TKey, TValue> result =
				new AsyncRepository<TKey, TValue>(
					repositoryFactory
						.BuildDictionaryRepository<TKey, TValue>());

			return Task.FromResult(result);
		}

		/// <inheritdoc/>
		public Task<IAsyncRepository<TKey, TValue>>
			BuildAsyncBPlusTreeRepository<TKey, TValue>(
				CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncRepository<TKey, TValue> result =
				new AsyncRepository<TKey, TValue>(
					bPlusTreeRepositoryFactory
						.BuildBPlusTreeRepository<TKey, TValue>());

			return Task.FromResult(result);
		}

		/// <inheritdoc/>
		public Task<IAsyncInstanceRepository>
			BuildAsyncDictionaryInstanceRepository(
				CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncInstanceRepository result =
				new AsyncDictionaryInstanceRepository(
					repositoryFactory
						.BuildDictionaryInstanceRepository());

			return Task.FromResult(result);
		}

		#endregion
	}
}
