using System.Collections.Generic;

namespace HereticalSolutions.BidirectionalMaps
{
	/// <summary>
	/// Read-only view of a bidirectional map: a 1-to-1 value↔value map.
	/// Every left value maps to exactly one right value and vice versa;
	/// lookups work in both directions.
	/// </summary>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public interface IReadOnlyBidirectionalMap<TLeft, TRight>
	{
		/// <summary>
		/// Determines whether the map contains a pair with the specified
		/// left value.
		/// </summary>
		bool HasLeft(TLeft key);

		/// <summary>
		/// Determines whether the map contains a pair with the specified
		/// right value.
		/// </summary>
		bool HasRight(TRight key);

		/// <summary>
		/// Gets the right value paired with the specified left value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The left value is not present in the map.
		/// </exception>
		TRight GetRight(TLeft key);

		/// <summary>
		/// Gets the left value paired with the specified right value.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The right value is not present in the map.
		/// </exception>
		TLeft GetLeft(TRight key);

		/// <summary>
		/// Tries to get the right value paired with the specified left value.
		/// Never throws on a missing key.
		/// </summary>
		/// <param name="value">
		/// When this method returns, contains the paired right value, or
		/// <c>default</c> if the left value is absent.
		/// </param>
		bool TryGetRight(TLeft key, out TRight value);

		/// <summary>
		/// Tries to get the left value paired with the specified right value.
		/// Never throws on a missing key.
		/// </summary>
		/// <param name="value">
		/// When this method returns, contains the paired left value, or
		/// <c>default</c> if the right value is absent.
		/// </param>
		bool TryGetLeft(TRight key, out TLeft value);

		/// <summary>
		/// The number of pairs in the map.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Lazy live view of all pairs (left → right). Mutating the map
		/// during enumeration invalidates the enumerator.
		/// </summary>
		IEnumerable<KeyValuePair<TLeft, TRight>> Pairs { get; }

		/// <summary>
		/// Lazy live view of all left values. Mutating the map during
		/// enumeration invalidates the enumerator.
		/// </summary>
		IEnumerable<TLeft> LeftValues { get; }

		/// <summary>
		/// Lazy live view of all right values. Mutating the map during
		/// enumeration invalidates the enumerator.
		/// </summary>
		IEnumerable<TRight> RightValues { get; }
	}
}
