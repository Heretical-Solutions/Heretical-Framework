using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.BidirectionalMaps.Async
{
	/// <summary>
	/// A mutable async bidirectional map: a 1-to-1 value↔value map whose
	/// operations may be asynchronous (e.g. backed by a remote store).
	/// </summary>
	/// <remarks>
	/// Uniqueness holds on both sides, mirroring the synchronous contract:
	/// any operation that would map a value to a second counterpart fails
	/// (<see cref="ArgumentException"/> or <c>false</c>) without changing
	/// state.
	/// <para/>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained values that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the map (synchronously — lifetime management is inherently
	/// synchronous in this framework).
	/// </remarks>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public interface IAsyncBidirectionalMap<TLeft, TRight>
		: IAsyncReadOnlyBidirectionalMap<TLeft, TRight>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Adds a new pair. Atomic: both sides are added or neither is.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The left value or the right value is already present in the map.
		/// </exception>
		Task AddAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to add a new pair. Atomic: both sides are added or neither
		/// is; on failure the map is unchanged.
		/// </summary>
		Task<bool> TryAddAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Re-anchors an existing left value to a new right value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The right value is already paired with a different left value.
		/// </exception>
		Task UpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Re-anchors an existing right value to a new left value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The left value is already paired with a different right value.
		/// </exception>
		Task UpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to re-anchor an existing left value to a new right value.
		/// On failure the map is unchanged.
		/// </summary>
		Task<bool> TryUpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to re-anchor an existing right value to a new left value.
		/// On failure the map is unchanged.
		/// </summary>
		Task<bool> TryUpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the pair when the left value exists, adds a new pair
		/// otherwise (explicit upsert).
		/// </summary>
		Task AddOrUpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the pair when the right value exists, adds a new pair
		/// otherwise (explicit upsert).
		/// </summary>
		Task AddOrUpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the pair containing the specified left value, in both
		/// directions.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		Task RemoveByLeftAsync(
			TLeft leftValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the pair containing the specified right value, in both
		/// directions.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		Task RemoveByRightAsync(
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to remove the pair containing the specified left value.
		/// </summary>
		Task<bool> TryRemoveByLeftAsync(
			TLeft leftValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to remove the pair containing the specified right value.
		/// </summary>
		Task<bool> TryRemoveByRightAsync(
			TRight rightValue,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes all pairs from the map.
		/// </summary>
		Task ClearAsync(
			CancellationToken cancellationToken = default);
	}
}
