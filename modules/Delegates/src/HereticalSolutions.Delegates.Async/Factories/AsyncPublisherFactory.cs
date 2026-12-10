using System;

using HereticalSolutions.Allocations;
using HereticalSolutions.Bags;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async.Factories
{
	/// <summary>
	/// Builds async publishers (async pinger and broadcasters) wired with
	/// non-allocating subscription bags and pooled invocation-context
	/// snapshots. Allocation happens only at construction; steady-state
	/// publish/subscribe/unsubscribe produces no GC allocations.
	/// </summary>
	/// <remarks>
	/// The snapshot contexts are built through
	/// <see cref="IPoolCoreFactory"/> over a stack storage strategy with an
	/// eager initial allocation and fixed growth amounts.
	/// </remarks>
	public class AsyncPublisherFactory
		: IAsyncPublisherFactory
	{
		private const int DEFAULT_CONTEXT_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_CONTEXT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly INonAllocBagFactory nonAllocBagFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy contextPoolPolicy;

		public AsyncPublisherFactory(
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

		#region IAsyncPublisherFactory

		/// <inheritdoc/>
		public IAsyncPinger BuildAsyncPinger()
		{
			Func<IBag<IAsyncSubscriptionNoArgs>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionNoArgs>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionNoArgs>();

			ILogger logger =
				loggerResolver?.GetLogger<AsyncPinger>();

			return new AsyncPinger(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncBroadcasterSingleArg<T1> BuildAsyncBroadcasterSingleArg<T1>()
		{
			Func<IBag<IAsyncSubscriptionSingleArg<T1>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionSingleArg<T1>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionSingleArg<T1>>();

			ILogger logger =
				loggerResolver?.GetLogger<AsyncBroadcasterSingleArg<T1>>();

			return new AsyncBroadcasterSingleArg<T1>(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncBroadcasterTwoArgs<T1, T2> BuildAsyncBroadcasterTwoArgs<T1, T2>()
		{
			Func<IBag<IAsyncSubscriptionTwoArgs<T1, T2>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionTwoArgs<T1, T2>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionTwoArgs<T1, T2>>();

			ILogger logger =
				loggerResolver?.GetLogger<AsyncBroadcasterTwoArgs<T1, T2>>();

			return new AsyncBroadcasterTwoArgs<T1, T2>(
				subscriptionBag,
				contextPool,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncBroadcasterThreeArgs<T1, T2, T3> BuildAsyncBroadcasterThreeArgs<T1, T2, T3>()
		{
			Func<IBag<IAsyncSubscriptionThreeArgs<T1, T2, T3>>> contextAllocationDelegate =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionThreeArgs<T1, T2, T3>>;

			var contextPool = BuildContextPool(
				contextAllocationDelegate);

			var subscriptionBag =
				nonAllocBagFactory
					.BuildNonAllocLinkedListBag<IAsyncSubscriptionThreeArgs<T1, T2, T3>>();

			ILogger logger =
				loggerResolver?.GetLogger<AsyncBroadcasterThreeArgs<T1, T2, T3>>();

			return new AsyncBroadcasterThreeArgs<T1, T2, T3>(
				subscriptionBag,
				contextPool,
				logger);
		}

		#endregion

		/// <summary>
		/// Builds a snapshot-context pool over a stack storage strategy that
		/// allocates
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
					NullSyncStrategy.Instance,
					loggerResolver?.GetLogger<AsyncPublisherFactory>());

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
