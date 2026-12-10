using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// Read-only view of an async instance repository: a
	/// <see cref="Type"/>-keyed registry with strongly-typed generic sugar
	/// whose operations may be asynchronous. Keys are <b>exact types</b> —
	/// no interface/base-type resolution here.
	/// </summary>
	public interface IAsyncReadOnlyInstanceRepository
	{
		/// <summary>
		/// Determines whether the repository contains an instance registered
		/// under <c>typeof(TValue)</c>.
		/// </summary>
		Task<bool> HasAsync<TValue>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Determines whether the repository contains an instance registered
		/// under the exact specified type.
		/// </summary>
		Task<bool> HasAsync(
			Type valueType,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task<TValue> GetAsync<TValue>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task<object> GetAsync(
			Type valueType,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to get the instance registered under
		/// <c>typeof(TValue)</c>. Never throws on a missing key.
		/// </summary>
		Task<(bool Success, TValue Value)> TryGetAsync<TValue>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to get the instance registered under the exact specified
		/// type. Never throws on a missing key.
		/// </summary>
		Task<(bool Success, object Value)> TryGetAsync(
			Type valueType,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// The number of registered instances.
		/// </summary>
		Task<int> GetCountAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of the registered (exact) types.
		/// </summary>
		Task<Type[]> GetKeysAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of the registered instances.
		/// </summary>
		Task<object[]> GetValuesAsync(
			CancellationToken cancellationToken = default);
	}
}
