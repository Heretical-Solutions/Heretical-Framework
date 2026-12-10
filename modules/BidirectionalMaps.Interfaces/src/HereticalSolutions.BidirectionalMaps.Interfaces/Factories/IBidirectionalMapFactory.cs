using System.Collections.Generic;

namespace HereticalSolutions.BidirectionalMaps.Factories
{
	/// <summary>
	/// Builds bidirectional map implementations.
	/// Method names keep the backing prefix: adding a backing later means
	/// adding a method, never breaking the contract.
	/// </summary>
	public interface IBidirectionalMapFactory
	{
		/// <summary>
		/// Builds an empty dictionary-backed bidirectional map with default
		/// equality comparers.
		/// </summary>
		IBidirectionalMap<TLeft, TRight> BuildDictionaryBidirectionalMap<TLeft, TRight>();

		/// <summary>
		/// Builds an empty dictionary-backed bidirectional map with custom
		/// per-side equality comparers. The comparers define what
		/// "duplicate" means on each side, including for the atomic
		/// <see cref="IBidirectionalMap{TLeft, TRight}.TryAdd"/> validation.
		/// </summary>
		IBidirectionalMap<TLeft, TRight> BuildDictionaryBidirectionalMap<TLeft, TRight>(
			IEqualityComparer<TLeft> leftComparer,
			IEqualityComparer<TRight> rightComparer);
	}
}
