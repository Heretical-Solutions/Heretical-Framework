using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.Async.Factories
{
	/// <summary>
	/// Builds in-memory async bidirectional maps: async adapters over
	/// instances produced by the base factory.
	/// </summary>
	public class AsyncBidirectionalMapFactory
		: IAsyncBidirectionalMapFactory
	{
		private readonly BidirectionalMapFactory bidirectionalMapFactory;

		public AsyncBidirectionalMapFactory(
			BidirectionalMapFactory bidirectionalMapFactory)
		{
			this.bidirectionalMapFactory = bidirectionalMapFactory;
		}

		#region IAsyncBidirectionalMapFactory

		/// <inheritdoc/>
		public Task<IAsyncBidirectionalMap<TLeft, TRight>>
			BuildAsyncDictionaryBidirectionalMap<TLeft, TRight>(
				CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncBidirectionalMap<TLeft, TRight> result =
				new AsyncBidirectionalMap<TLeft, TRight>(
					bidirectionalMapFactory
						.BuildDictionaryBidirectionalMap<TLeft, TRight>());

			return Task.FromResult(result);
		}

		#endregion
	}
}
