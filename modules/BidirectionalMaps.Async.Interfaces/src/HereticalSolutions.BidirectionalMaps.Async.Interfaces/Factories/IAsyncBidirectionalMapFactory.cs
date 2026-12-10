using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.BidirectionalMaps.Async.Factories
{
	/// <summary>
	/// Builds async bidirectional map implementations. Method names keep
	/// the backing prefix: adding a backing later means adding a method,
	/// never breaking the contract.
	/// </summary>
	public interface IAsyncBidirectionalMapFactory
	{
		/// <summary>
		/// Builds an async bidirectional map over the in-memory dictionary
		/// backing (operations complete synchronously).
		/// </summary>
		Task<IAsyncBidirectionalMap<TLeft, TRight>>
			BuildAsyncDictionaryBidirectionalMap<TLeft, TRight>(
				CancellationToken cancellationToken = default);
	}
}
