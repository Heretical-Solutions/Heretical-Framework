using HereticalSolutions.BidirectionalMaps.Concurrent;

namespace HereticalSolutions.BidirectionalMaps.Factories
{
	/// <summary>
	/// Builds thread-safe bidirectional maps: wraps instances produced by
	/// the base factory into lock-guarded
	/// <see cref="ConcurrentBidirectionalMap{TLeft, TRight}"/> shells.
	/// </summary>
	public class ConcurrentBidirectionalMapFactory
		: IConcurrentBidirectionalMapFactory
	{
		private readonly BidirectionalMapFactory bidirectionalMapFactory;

		public ConcurrentBidirectionalMapFactory(
			BidirectionalMapFactory bidirectionalMapFactory)
		{
			this.bidirectionalMapFactory = bidirectionalMapFactory;
		}

		#region IConcurrentBidirectionalMapFactory

		/// <inheritdoc/>
		public IBidirectionalMap<TLeft, TRight>
			BuildConcurrentDictionaryBidirectionalMap<TLeft, TRight>()
		{
			return new ConcurrentBidirectionalMap<TLeft, TRight>(
				bidirectionalMapFactory
					.BuildDictionaryBidirectionalMap<TLeft, TRight>(),
				new object());
		}

		#endregion
	}
}
