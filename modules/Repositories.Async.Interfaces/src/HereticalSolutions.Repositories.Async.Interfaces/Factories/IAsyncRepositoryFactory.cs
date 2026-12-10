using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Repositories.Async.Factories
{
	/// <summary>
	/// Builds async repository implementations. Method names keep the
	/// backing prefix: adding a backing later means adding a method, never
	/// breaking the contract.
	/// </summary>
	public interface IAsyncRepositoryFactory
	{
		/// <summary>
		/// Builds an async repository over the in-memory dictionary backing
		/// (operations complete synchronously).
		/// </summary>
		Task<IAsyncRepository<TKey, TValue>>
			BuildAsyncDictionaryRepository<TKey, TValue>(
				CancellationToken cancellationToken = default);

		/// <summary>
		/// Builds an async repository over the in-memory B+ tree backing
		/// (operations complete synchronously).
		/// </summary>
		Task<IAsyncRepository<TKey, TValue>>
			BuildAsyncBPlusTreeRepository<TKey, TValue>(
				CancellationToken cancellationToken = default);

		/// <summary>
		/// Builds an async instance repository over the in-memory
		/// dictionary backing (operations complete synchronously).
		/// </summary>
		Task<IAsyncInstanceRepository>
			BuildAsyncDictionaryInstanceRepository(
				CancellationToken cancellationToken = default);
	}
}
