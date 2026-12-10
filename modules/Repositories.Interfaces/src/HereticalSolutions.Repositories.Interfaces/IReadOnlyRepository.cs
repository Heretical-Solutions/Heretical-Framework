using System.Collections.Generic;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// Read-only view of a repository: a key→value store contract shaped
	/// like a dictionary, but backing-agnostic — a hash map, a B+ tree, or
	/// virtually anything, including facades over CRUD API calls.
	/// </summary>
	/// <remarks>
	/// The core CRUD members (<see cref="Has"/>, <see cref="Get"/>,
	/// <see cref="TryGet"/>) are the portable surface. <see cref="Count"/>,
	/// <see cref="Keys"/> and <see cref="Values"/> may be expensive on
	/// non-in-memory backings and are permitted to throw
	/// <see cref="System.NotSupportedException"/> there.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public interface IReadOnlyRepository<TKey, TValue>
	{
		/// <summary>
		/// Determines whether the repository contains a value with the
		/// specified key.
		/// </summary>
		bool Has(TKey key);

		/// <summary>
		/// Gets the value associated with the specified key.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		TValue Get(TKey key);

		/// <summary>
		/// Tries to get the value associated with the specified key. Never
		/// throws on a missing key.
		/// </summary>
		/// <param name="key">The key to locate.</param>
		/// <param name="value">
		/// When this method returns, contains the associated value, or
		/// <c>default</c> if the key is absent.
		/// </param>
		bool TryGet(TKey key, out TValue value);

		/// <summary>
		/// Gets the value associated with the specified key.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The key is not present in the repository.
		/// </exception>
		TValue this[TKey key] { get; }

		/// <summary>
		/// The number of key-value pairs in the repository. May throw
		/// <see cref="System.NotSupportedException"/> on non-in-memory
		/// backings.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Lazy live view of the keys in the repository. No ordering
		/// promise — order is an implementation property. Mutating the
		/// repository during enumeration invalidates the enumerator. May
		/// throw <see cref="System.NotSupportedException"/> on
		/// non-in-memory backings.
		/// </summary>
		IEnumerable<TKey> Keys { get; }

		/// <summary>
		/// Lazy live view of the values in the repository. No ordering
		/// promise — order is an implementation property. Mutating the
		/// repository during enumeration invalidates the enumerator. May
		/// throw <see cref="System.NotSupportedException"/> on
		/// non-in-memory backings.
		/// </summary>
		IEnumerable<TValue> Values { get; }
	}
}
