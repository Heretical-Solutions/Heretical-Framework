using HereticalSolutions.Repositories.Concurrent;

namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds thread-safe repositories: wraps instances produced by the
	/// base factories into lock-guarded shells
	/// (<see cref="ConcurrentRepository{TKey, TValue}"/>,
	/// <see cref="ConcurrentDictionaryInstanceRepository"/>).
	/// </summary>
	public class ConcurrentRepositoryFactory
		: IConcurrentRepositoryFactory
	{
		private readonly RepositoryFactory repositoryFactory;

		private readonly BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory;

		public ConcurrentRepositoryFactory(
			RepositoryFactory repositoryFactory,
			BPlusTreeRepositoryFactory bPlusTreeRepositoryFactory)
		{
			this.repositoryFactory = repositoryFactory;

			this.bPlusTreeRepositoryFactory = bPlusTreeRepositoryFactory;
		}

		#region IConcurrentRepositoryFactory

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildConcurrentDictionaryRepository<TKey, TValue>()
		{
			return new ConcurrentRepository<TKey, TValue>(
				repositoryFactory
					.BuildDictionaryRepository<TKey, TValue>(),
				new object());
		}

		/// <inheritdoc/>
		public IRepository<TKey, TValue>
			BuildConcurrentBPlusTreeRepository<TKey, TValue>()
		{
			return new ConcurrentRepository<TKey, TValue>(
				bPlusTreeRepositoryFactory
					.BuildBPlusTreeRepository<TKey, TValue>(),
				new object());
		}

		/// <inheritdoc/>
		public IInstanceRepository
			BuildConcurrentDictionaryInstanceRepository()
		{
			return new ConcurrentDictionaryInstanceRepository(
				repositoryFactory
					.BuildDictionaryInstanceRepository(),
				new object());
		}

		#endregion
	}
}
