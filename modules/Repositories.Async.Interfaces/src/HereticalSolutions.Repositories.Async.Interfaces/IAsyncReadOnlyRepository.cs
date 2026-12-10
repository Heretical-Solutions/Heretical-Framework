using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// Read-only view of an async repository: a key→value store contract
	/// whose operations may be asynchronous — the natural shape for backings
	/// whose CRUD operations translate into API calls. In-memory
	/// implementations complete synchronously.
	/// </summary>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public interface IAsyncReadOnlyRepository<TKey, TValue>
	{
		/// <summary>
		/// Determines whether the repository contains a value with the
		/// specified key.
		/// </summary>
		Task<bool> HasAsync(
			TKey key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the value associated with the specified key.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		Task<TValue> GetAsync(
			TKey key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to get the value associated with the specified key. Never
		/// throws on a missing key.
		/// </summary>
		/// <returns>
		/// <c>(true, value)</c> when found; <c>(false, default)</c>
		/// otherwise.
		/// </returns>
		Task<(bool Success, TValue Value)> TryGetAsync(
			TKey key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// The number of key-value pairs in the repository.
		/// </summary>
		Task<int> GetCountAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of the keys in the repository. Mutating
		/// the repository does not affect the returned array.
		/// </summary>
		Task<TKey[]> GetKeysAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of the values in the repository.
		/// Mutating the repository does not affect the returned array.
		/// </summary>
		Task<TValue[]> GetValuesAsync(
			CancellationToken cancellationToken = default);
	}
}
