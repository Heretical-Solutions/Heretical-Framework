using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// A mutable repository: a key→value store contract shaped like a
	/// dictionary, but backing-agnostic — a hash map, a B+ tree, or
	/// virtually anything, including facades over CRUD API calls.
	/// </summary>
	/// <remarks>
	/// Not thread-safe: all operations must happen on one thread or under
	/// the caller's own lock.
	/// <para/>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained
	/// <b>values</b> that are <see cref="ICleanuppable"/>/
	/// <see cref="IDisposable"/>, then clear the repository. Keys are not
	/// cascaded. Do not store values whose lifetime is managed elsewhere.
	/// <para/>
	/// CRUD-API readiness: the synchronous CRUD surface maps 1:1 onto CRUD
	/// API calls. Latency and failure modes of remote backings are
	/// implementation-specific; this contract pins only the key-violation
	/// exception behaviour documented per member.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public interface IRepository<TKey, TValue>
		: IReadOnlyRepository<TKey, TValue>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Adds a new key-value pair to the repository.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// A pair with the same key already exists (all backings).
		/// </exception>
		void Add(TKey key, TValue value);

		/// <summary>
		/// Tries to add a new key-value pair to the repository.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was added; <c>false</c> if a pair with
		/// the same key already exists.
		/// </returns>
		bool TryAdd(TKey key, TValue value);

		/// <summary>
		/// Updates the value of an existing key-value pair.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		void Update(TKey key, TValue value);

		/// <summary>
		/// Tries to update the value of an existing key-value pair.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was updated; <c>false</c> if the key is
		/// absent.
		/// </returns>
		bool TryUpdate(TKey key, TValue value);

		/// <summary>
		/// Adds a new key-value pair or updates the value of an existing
		/// pair (explicit upsert).
		/// </summary>
		void AddOrUpdate(TKey key, TValue value);

		/// <summary>
		/// Gets or sets the value associated with the specified key. The
		/// getter behaves per the read-only contract
		/// (<see cref="KeyNotFoundException"/> on a missing key); the setter
		/// is an upsert (equivalent to <see cref="AddOrUpdate"/>).
		/// </summary>
		new TValue this[TKey key] { get; set; }

		/// <summary>
		/// Removes the key-value pair with the specified key.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		void Remove(TKey key);

		/// <summary>
		/// Tries to remove the key-value pair with the specified key.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was removed; <c>false</c> if the key is
		/// absent.
		/// </returns>
		bool TryRemove(TKey key);

		/// <summary>
		/// Removes all key-value pairs from the repository.
		/// </summary>
		void Clear();
	}
}
