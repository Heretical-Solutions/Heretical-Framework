using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.BidirectionalMaps.Factories
{
	/// <summary>
	/// Builds dictionary-backed bidirectional maps. The optional
	/// <see cref="ILoggerResolver"/> is used only to format exception
	/// messages on throwing paths — happy-path reads and writes never log.
	/// </summary>
	public class BidirectionalMapFactory
		: IBidirectionalMapFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public BidirectionalMapFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region IBidirectionalMapFactory

		/// <inheritdoc/>
		public IBidirectionalMap<TLeft, TRight>
			BuildDictionaryBidirectionalMap<TLeft, TRight>()
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryBidirectionalMap<TLeft, TRight>>();

			return new DictionaryBidirectionalMap<TLeft, TRight>(
				new Dictionary<TLeft, TRight>(),
				new Dictionary<TRight, TLeft>(),
				this,
				logger);
		}

		/// <inheritdoc/>
		public IBidirectionalMap<TLeft, TRight>
			BuildDictionaryBidirectionalMap<TLeft, TRight>(
				IEqualityComparer<TLeft> leftComparer,
				IEqualityComparer<TRight> rightComparer)
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryBidirectionalMap<TLeft, TRight>>();

			return new DictionaryBidirectionalMap<TLeft, TRight>(
				new Dictionary<TLeft, TRight>(leftComparer),
				new Dictionary<TRight, TLeft>(rightComparer),
				this,
				logger);
		}

		#endregion

		/// <summary>
		/// Builds a bidirectional map over pre-built backing stores (the
		/// stores are used as-is, not copied).
		/// </summary>
		public DictionaryBidirectionalMap<TLeft, TRight>
			BuildDictionaryBidirectionalMap<TLeft, TRight>(
				Dictionary<TLeft, TRight> leftDatabase,
				Dictionary<TRight, TLeft> rightDatabase)
		{
			ILogger logger = loggerResolver
				?.GetLogger<DictionaryBidirectionalMap<TLeft, TRight>>();

			return new DictionaryBidirectionalMap<TLeft, TRight>(
				leftDatabase,
				rightDatabase,
				this,
				logger);
		}

		/// <summary>
		/// Shallow-clones the mapping into fresh backing stores (preserving
		/// both comparers). Values are not cloned.
		/// </summary>
		public DictionaryBidirectionalMap<TLeft, TRight>
			CloneDictionaryBidirectionalMap<TLeft, TRight>(
				Dictionary<TLeft, TRight> leftToRightDatabase,
				Dictionary<TRight, TLeft> rightToLeftDatabase,
				ILogger logger)
		{
			return new DictionaryBidirectionalMap<TLeft, TRight>(
				new Dictionary<TLeft, TRight>(
					leftToRightDatabase,
					leftToRightDatabase.Comparer),
				new Dictionary<TRight, TLeft>(
					rightToLeftDatabase,
					rightToLeftDatabase.Comparer),
				this,
				logger);
		}
	}
}
