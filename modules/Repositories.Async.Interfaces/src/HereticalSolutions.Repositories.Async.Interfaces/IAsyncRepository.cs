using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// A mutable async repository: a key→value store contract whose
	/// operations may be asynchronous — the natural shape for backings
	/// whose CRUD operations translate into API calls. In-memory
	/// implementations complete synchronously.
	/// </summary>
	/// <remarks>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained
	/// <b>values</b> that are <see cref="ICleanuppable"/>/
	/// <see cref="IDisposable"/>, then clear the repository (synchronously —
	/// lifetime management is inherently synchronous in this framework).
	/// Keys are not cascaded.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public interface IAsyncRepository<TKey, TValue>
		: IAsyncReadOnlyRepository<TKey, TValue>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Adds a new key-value pair to the repository.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// A pair with the same key already exists (all backings).
		/// </exception>
		Task AddAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to add a new key-value pair to the repository.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was added; <c>false</c> if a pair with
		/// the same key already exists.
		/// </returns>
		Task<bool> TryAddAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the value of an existing key-value pair.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		Task UpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to update the value of an existing key-value pair.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was updated; <c>false</c> if the key is
		/// absent.
		/// </returns>
		Task<bool> TryUpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Adds a new key-value pair or updates the value of an existing
		/// pair (explicit upsert).
		/// </summary>
		Task AddOrUpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the key-value pair with the specified key.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		Task RemoveAsync(
			TKey key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to remove the key-value pair with the specified key.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was removed; <c>false</c> if the key is
		/// absent.
		/// </returns>
		Task<bool> TryRemoveAsync(
			TKey key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes all key-value pairs from the repository.
		/// </summary>
		Task ClearAsync(
			CancellationToken cancellationToken = default);
	}
}
