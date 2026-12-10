using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.BidirectionalMaps
{
	/// <summary>
	/// A mutable bidirectional map: a 1-to-1 value↔value map. Every left
	/// value maps to exactly one right value and vice versa; lookups and
	/// removals work in both directions.
	/// </summary>
	/// <remarks>
	/// Uniqueness holds on both sides: any operation that would map a value
	/// to a second counterpart fails (<see cref="ArgumentException"/> or
	/// <c>false</c>) <b>without changing state</b> — all preconditions are
	/// validated before any mutation.
	/// <para/>
	/// Not thread-safe: all operations must happen on one thread or under
	/// the caller's own lock.
	/// <para/>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained values that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the map. Do not store values whose lifetime is managed elsewhere.
	/// </remarks>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public interface IBidirectionalMap<TLeft, TRight>
		: IReadOnlyBidirectionalMap<TLeft, TRight>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Adds a new pair. Atomic: both sides are added or neither is.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The left value or the right value is already present in the map.
		/// </exception>
		void Add(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Tries to add a new pair. Atomic: both sides are added or neither
		/// is; on failure the map is unchanged.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the pair was added; <c>false</c> if the left or
		/// the right value is already present.
		/// </returns>
		bool TryAdd(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Re-anchors an existing left value to a new right value; the stale
		/// reverse entry is removed.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The right value is already paired with a different left value.
		/// The map is unchanged.
		/// </exception>
		void UpdateByLeft(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Re-anchors an existing right value to a new left value; the stale
		/// reverse entry is removed.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The left value is already paired with a different right value.
		/// The map is unchanged.
		/// </exception>
		void UpdateByRight(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Tries to re-anchor an existing left value to a new right value.
		/// On failure the map is unchanged.
		/// </summary>
		/// <returns>
		/// <c>false</c> if the left value is absent, or the right value is
		/// already paired with a different left value.
		/// </returns>
		bool TryUpdateByLeft(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Tries to re-anchor an existing right value to a new left value.
		/// On failure the map is unchanged.
		/// </summary>
		/// <returns>
		/// <c>false</c> if the right value is absent, or the left value is
		/// already paired with a different right value.
		/// </returns>
		bool TryUpdateByRight(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Updates the pair when the left value exists, adds a new pair
		/// otherwise. Same uniqueness rules as
		/// <see cref="Add(TLeft, TRight)"/> and
		/// <see cref="UpdateByLeft(TLeft, TRight)"/>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The right value is already paired with a different left value.
		/// The map is unchanged.
		/// </exception>
		void AddOrUpdateByLeft(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Updates the pair when the right value exists, adds a new pair
		/// otherwise. Same uniqueness rules as
		/// <see cref="Add(TLeft, TRight)"/> and
		/// <see cref="UpdateByRight(TLeft, TRight)"/>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The left value is already paired with a different right value.
		/// The map is unchanged.
		/// </exception>
		void AddOrUpdateByRight(TLeft leftValue, TRight rightValue);

		/// <summary>
		/// Removes the pair containing the specified left value, in both
		/// directions.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		void RemoveByLeft(TLeft leftValue);

		/// <summary>
		/// Removes the pair containing the specified right value, in both
		/// directions.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		void RemoveByRight(TRight rightValue);

		/// <summary>
		/// Tries to remove the pair containing the specified left value.
		/// </summary>
		/// <returns><c>false</c> if the left value is absent.</returns>
		bool TryRemoveByLeft(TLeft leftValue);

		/// <summary>
		/// Tries to remove the pair containing the specified right value.
		/// </summary>
		/// <returns><c>false</c> if the right value is absent.</returns>
		bool TryRemoveByRight(TRight rightValue);

		/// <summary>
		/// Removes all pairs from the map.
		/// </summary>
		void Clear();
	}
}
