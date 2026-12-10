using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.BidirectionalMaps.Async
{
	/// <summary>
	/// Read-only view of an async bidirectional map: a 1-to-1 value↔value
	/// map whose operations may be asynchronous (e.g. backed by a remote
	/// store). In-memory implementations complete synchronously.
	/// </summary>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public interface IAsyncReadOnlyBidirectionalMap<TLeft, TRight>
	{
		/// <summary>
		/// Determines whether the map contains a pair with the specified
		/// left value.
		/// </summary>
		Task<bool> HasLeftAsync(
			TLeft key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Determines whether the map contains a pair with the specified
		/// right value.
		/// </summary>
		Task<bool> HasRightAsync(
			TRight key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the right value paired with the specified left value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		Task<TRight> GetRightAsync(
			TLeft key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the left value paired with the specified right value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		Task<TLeft> GetLeftAsync(
			TRight key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to get the right value paired with the specified left
		/// value. Never throws on a missing key.
		/// </summary>
		/// <returns>
		/// <c>(true, value)</c> when found; <c>(false, default)</c>
		/// otherwise.
		/// </returns>
		Task<(bool Success, TRight Value)> TryGetRightAsync(
			TLeft key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Tries to get the left value paired with the specified right
		/// value. Never throws on a missing key.
		/// </summary>
		/// <returns>
		/// <c>(true, value)</c> when found; <c>(false, default)</c>
		/// otherwise.
		/// </returns>
		Task<(bool Success, TLeft Value)> TryGetLeftAsync(
			TRight key,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// The number of pairs in the map.
		/// </summary>
		Task<int> GetCountAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of all pairs (left → right). Mutating
		/// the map does not affect the returned array.
		/// </summary>
		Task<KeyValuePair<TLeft, TRight>[]> GetPairsAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of all left values.
		/// </summary>
		Task<TLeft[]> GetLeftValuesAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of all right values.
		/// </summary>
		Task<TRight[]> GetRightValuesAsync(
			CancellationToken cancellationToken = default);
	}
}
