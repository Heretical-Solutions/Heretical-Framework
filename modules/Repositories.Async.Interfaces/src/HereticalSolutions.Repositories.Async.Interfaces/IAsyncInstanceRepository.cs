using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// A mutable async instance repository: a <see cref="Type"/>-keyed
	/// registry with strongly-typed generic sugar whose operations may be
	/// asynchronous. Keys are <b>exact types</b> — no interface/base-type
	/// resolution here (use the repository type extensions over the sync
	/// contract for that).
	/// </summary>
	/// <remarks>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained values that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the repository (synchronously).
	/// </remarks>
	public interface IAsyncInstanceRepository
		: IAsyncReadOnlyInstanceRepository,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Registers an instance under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// An instance is already registered under the type.
		/// </exception>
		Task AddAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Registers an instance under the exact specified type.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// An instance is already registered under the type.
		/// </exception>
		Task AddAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to register an instance under <c>typeof(TValue)</c>.
		/// </summary>
		Task<bool> TryAddAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to register an instance under the exact specified type.
		/// </summary>
		Task<bool> TryAddAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Replaces the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task UpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Replaces the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task UpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to replace the instance registered under
		/// <c>typeof(TValue)</c>.
		/// </summary>
		Task<bool> TryUpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to replace the instance registered under the exact
		/// specified type.
		/// </summary>
		Task<bool> TryUpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Registers or replaces the instance under <c>typeof(TValue)</c>
		/// (explicit upsert).
		/// </summary>
		Task AddOrUpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Registers or replaces the instance under the exact specified
		/// type (explicit upsert).
		/// </summary>
		Task AddOrUpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task RemoveAsync<TValue>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		Task RemoveAsync(
			Type valueType,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to remove the instance registered under
		/// <c>typeof(TValue)</c>.
		/// </summary>
		Task<bool> TryRemoveAsync<TValue>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to remove the instance registered under the exact
		/// specified type.
		/// </summary>
		Task<bool> TryRemoveAsync(
			Type valueType,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes all registered instances.
		/// </summary>
		Task ClearAsync(
			CancellationToken cancellationToken = default);
	}
}
