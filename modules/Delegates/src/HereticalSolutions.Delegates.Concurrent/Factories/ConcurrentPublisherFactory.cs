using System;

using HereticalSolutions.Allocations;
using HereticalSolutions.Bags;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent.Factories
{
	/// <summary>
	/// Builds thread-safe publishers (concurrent pinger and broadcasters)
	/// wired with non-allocating subscription bags and pooled
	/// invocation-context snapshots. Implements the base
	/// <see cref="IPublisherFactory"/> — concurrency is an implementation
	/// detail behind the interface.
	/// </summary>
	/// <remarks>
	/// The snapshot contexts are built through
	/// <see cref="IPoolCoreFactory"/> over a stack storage strategy and a
	/// monitor-based <see cref="LockSyncStrategy"/>, so every pool is
	/// thread-safe, with an eager initial allocation and fixed growth amounts.
	/// </remarks>
	public class ConcurrentPublisherFactory
		: IPublisherFactory
	{
		private const int DEFAULT_CONTEXT_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_CONTEXT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly INonAllocBagFactory nonAllocBagFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy contextPoolPolicy;

		public ConcurrentPublisherFactory(
			IPoolCoreFactory poolCoreFactory,
			INonAllocBagFactory nonAllocBagFactory,
			ILoggerResolver loggerResolver)
		{
			this.poolCoreFactory = poolCoreFactory;

			this.nonAllocBagFactory = nonAllocBagFactory;

			this.loggerResolver = loggerResolver;

			// V1 parity: the context pool pre-allocates 8 bags and grows by 8.
			contextPoolPolicy = new PoolPolicyBuilder()
				.WithInitialPopulation(
					AllocationAmount.Fixed(
						DEFAULT_CONTEXT_POOL_INITIAL_ALLOCATION_AMOUNT))
				.WithGrowth(
					GrowthRule.Fixed(
						DEFAULT_CONTEXT_POOL_ADDITIONAL_ALLOCATION_AMOUNT))
				.WithDrainResponse(
					EDrainResponse.EXPAND)
				.Build();
		}

		#region IPublisherFactory

		/// <inheritdoc/>
		public IPinger BuildPinger()
		{
			Func<IBag<ISubscriptionNoArgs>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionNoArgs>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionNoArgs>();

			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentPinger>();

			return new ConcurrentPinger(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IBroadcasterSingleArg<T1> BuildBroadcasterSingleArg<T1>()
		{
			Func<IBag<ISubscriptionSingleArg<T1>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionSingleArg<T1>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionSingleArg<T1>>();

			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentBroadcasterSingleArg<T1>>();

			return new ConcurrentBroadcasterSingleArg<T1>(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IBroadcasterTwoArgs<T1, T2> BuildBroadcasterTwoArgs<T1, T2>()
		{
			Func<IBag<ISubscriptionTwoArgs<T1, T2>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionTwoArgs<T1, T2>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionTwoArgs<T1, T2>>();

			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentBroadcasterTwoArgs<T1, T2>>();

			return new ConcurrentBroadcasterTwoArgs<T1, T2>(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IBroadcasterThreeArgs<T1, T2, T3> BuildBroadcasterThreeArgs<T1, T2, T3>()
		{
			Func<IBag<ISubscriptionThreeArgs<T1, T2, T3>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionThreeArgs<T1, T2, T3>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<ISubscriptionThreeArgs<T1, T2, T3>>();

			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentBroadcasterThreeArgs<T1, T2, T3>>();

			return new ConcurrentBroadcasterThreeArgs<T1, T2, T3>(
				subscriptionBag,
				contextPool,
				logger);
		}

		#endregion

		/// <summary>
		/// Builds a lock-synchronized snapshot-context pool over a stack storage
		/// strategy that allocates
		/// <see cref="DEFAULT_CONTEXT_POOL_INITIAL_ALLOCATION_AMOUNT"/> bags
		/// eagerly and the additional allocation of
		/// <see cref="DEFAULT_CONTEXT_POOL_ADDITIONAL_ALLOCATION_AMOUNT"/> bags
		/// on growth.
		/// </summary>
		private IPool<IBag<TSubscription>> BuildContextPool<TSubscription>(
			Func<IBag<TSubscription>> contextAllocationDelegate)
		{
			var allocationContext = new AllocationContext<IBag<TSubscription>>(
				default,
				contextAllocationDelegate,
				null);

			IPool<IBag<TSubscription>> contextPool =
				poolCoreFactory.Build<IBag<TSubscription>>(
					new StackStorage<IBag<TSubscription>>(
						DEFAULT_CONTEXT_POOL_INITIAL_ALLOCATION_AMOUNT),
					contextPoolPolicy,
					allocationContext,
					new LockSyncStrategy(),
					loggerResolver?.GetLogger<ConcurrentPublisherFactory>());

			// The pool core does not populate at construction; the V1 configurable
			// stack pool allocated its initial batch eagerly. Preserve that numeric
			// behavior by populating the initial batch here.
			if (contextPool is INumericalResizable resizable
				&& contextPoolPolicy.InitialPopulation.Count > 0)
			{
				resizable.Resize(
					contextPoolPolicy.InitialPopulation.Count);
			}

			return contextPool;
		}
	}
}
