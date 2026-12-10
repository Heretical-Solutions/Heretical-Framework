using System.Collections.Generic;
using System.Threading;

using HereticalSolutions.Logging;
using HereticalSolutions.Collections;

namespace HereticalSolutions.Collections.Concurrent.Factories
{
	/// <summary>
	/// Builds the thread-safe collections: MPMC ring buffers directly,
	/// concurrent trees by wrapping the core factory's trees in
	/// reader/writer locks
	/// (<see cref="LockRecursionPolicy.NoRecursion"/>).
	/// </summary>
	public class ConcurrentCollectionFactory
		: IConcurrentCollectionFactory
	{
		private readonly ICollectionFactory collectionFactory;

		private readonly ILoggerResolver loggerResolver;

		public ConcurrentCollectionFactory(
			ICollectionFactory collectionFactory,
			ILoggerResolver loggerResolver)
		{
			this.collectionFactory = collectionFactory;

			this.loggerResolver = loggerResolver;
		}

		#region IConcurrentCollectionFactory

		/// <inheritdoc/>
		public IConcurrentCircularBuffer<T> BuildMPMCCircularBuffer<T>(
			int capacity)
		{
			if (capacity < 1)
			{
				throw new System.ArgumentException(
					loggerResolver
						?.GetLogger<ConcurrentCollectionFactory>()
						.TryFormatException(
							GetType(),
							$"MPMC CIRCULAR BUFFER CAPACITY MUST BE >= 1, WAS: {capacity}"),
					nameof(capacity));
			}

			return new MPMCCircularBuffer<T>(
				new T[capacity]);
		}

		/// <inheritdoc/>
		public IBPlusTree<T> BuildConcurrentBPlusTree<T>(
			int degree = IConcurrentCollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<T> comparer = null)
		{
			var inner = collectionFactory.BuildBPlusTree<T>(
				degree,
				comparer);

			return new ConcurrentBPlusTree<T>(
				inner,
				new ReaderWriterLockSlim(
					LockRecursionPolicy.NoRecursion));
		}

		/// <inheritdoc/>
		public IBPlusTreeMap<TKey, TValue> BuildConcurrentBPlusTreeMap<TKey, TValue>(
			int degree = IConcurrentCollectionFactory.DEFAULT_B_PLUS_TREE_DEGREE,
			IComparer<TKey> comparer = null)
		{
			var inner = collectionFactory.BuildBPlusTreeMap<TKey, TValue>(
				degree,
				comparer);

			return new ConcurrentBPlusTreeMap<TKey, TValue>(
				inner,
				new ReaderWriterLockSlim(
					LockRecursionPolicy.NoRecursion));
		}

		#endregion
	}
}
