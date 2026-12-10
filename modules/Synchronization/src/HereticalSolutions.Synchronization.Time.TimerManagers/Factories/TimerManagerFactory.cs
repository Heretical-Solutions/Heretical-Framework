using System;

using HereticalSolutions.Allocations;
using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.Synchronization.Time.Factories;
using HereticalSolutions.Synchronization.Time.Timers;
using HereticalSolutions.Synchronization.Time.Timers.Factories;

namespace HereticalSolutions.Synchronization.Time.TimerManagers.Factories
{
	/// <summary>
	/// Builds <see cref="TimerManager"/> instances with pooled timers and handles.
	/// Pool allocation descriptors are initialized exactly once.
	/// </summary>
	public class TimerManagerFactory
	{
		private const string TIME_UPDATER_POSTFIX = "TimeUpdater";

		private const int DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT = 128;

		private const int DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 128;

		private readonly TimeUpdaterFactory timeUpdaterFactory;

		private readonly TimerFactory timerFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly AllocationDescriptor defaultPoolInitialAllocationDescriptor;

		private readonly AllocationDescriptor defaultPoolAdditionalAllocationDescriptor;

		public TimerManagerFactory(
			TimeUpdaterFactory timeUpdaterFactory,
			TimerFactory timerFactory,
			ISubscriptionFactory subscriptionFactory,
			IPoolCoreFactory poolCoreFactory,
			ILoggerResolver loggerResolver = null)
			: this(
				timeUpdaterFactory,
				timerFactory,
				subscriptionFactory,
				poolCoreFactory,
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
					Amount = DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT,
				},
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
					Amount = DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT,
				},
				loggerResolver)
		{
		}

		public TimerManagerFactory(
			TimeUpdaterFactory timeUpdaterFactory,
			TimerFactory timerFactory,
			ISubscriptionFactory subscriptionFactory,
			IPoolCoreFactory poolCoreFactory,
			AllocationDescriptor defaultPoolInitialAllocationDescriptor,
			AllocationDescriptor defaultPoolAdditionalAllocationDescriptor,
			ILoggerResolver loggerResolver = null)
		{
			this.timeUpdaterFactory = timeUpdaterFactory;

			this.timerFactory = timerFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.poolCoreFactory = poolCoreFactory;

			this.defaultPoolInitialAllocationDescriptor =
				defaultPoolInitialAllocationDescriptor;

			this.defaultPoolAdditionalAllocationDescriptor =
				defaultPoolAdditionalAllocationDescriptor;

			this.loggerResolver = loggerResolver;
		}

		/// <summary>
		/// Builds a manager with its own dedicated time updater (to be synchronized
		/// externally or subscribed to another updater as a child).
		/// </summary>
		public TimerManager BuildTimerManager(
			string timerManagerID)
		{
			var timeUpdater = timeUpdaterFactory
				.BuildTimeUpdater(
					$"{timerManagerID} {TIME_UPDATER_POSTFIX}");

			return BuildTimerManager(
				timerManagerID,
				timeUpdater);
		}

		/// <summary>
		/// Builds a manager attached to an existing time updater (e.g. a child of a
		/// game-logic time domain).
		/// </summary>
		public TimerManager BuildTimerManager(
			string timerManagerID,
			ITimeUpdater timeUpdater)
		{
			Func<IFloatTimer> timerAllocationDelegate =
				() => timerFactory.BuildFloatTimer();

			var timerPool = BuildPool(
				timerAllocationDelegate);

			Func<TimerHandle> handleAllocationDelegate =
				() => new TimerHandle(
					subscriptionFactory);

			var handlePool = BuildPool(
				handleAllocationDelegate);

			return new TimerManager(
				timerManagerID,
				timeUpdater,
				timerPool,
				handlePool,
				loggerResolver?.GetLogger<TimerManager>());
		}

		/// <summary>
		/// Builds a stack-backed pool core over the descriptor-driven allocation
		/// policy. The policy holds a single <see cref="PoolPolicy"/> with an initial
		/// population taken from the initial descriptor and a custom growth rule that
		/// resolves the additional descriptor against the current capacity (supporting
		/// every rule shape: ADD_ONE, ADD_PREDEFINED_AMOUNT and DOUBLE_AMOUNT). The
		/// initial population is allocated eagerly and a null sync strategy is used.
		/// </summary>
		private IPool<T> BuildPool<T>(
			Func<T> allocationDelegate)
		{
			var initialAmount = defaultPoolInitialAllocationDescriptor
				.ResolveInitialAmount();

			var additionalDescriptor =
				defaultPoolAdditionalAllocationDescriptor;

			var poolPolicy = new PoolPolicyBuilder()
				.WithInitialPopulation(
					AllocationAmount.Fixed(
						initialAmount))
				.WithGrowth(
					GrowthRule.Custom(
						current => additionalDescriptor.ResolveAdditionalAmount(
							current)))
				.WithDrainResponse(
					EDrainResponse.EXPAND)
				.Build();

			var allocationContext = new AllocationContext<T>(
				default,
				allocationDelegate,
				null);

			IPool<T> pool = poolCoreFactory.Build<T>(
				new StackStorage<T>(
					initialAmount),
				poolPolicy,
				allocationContext,
				NullSyncStrategy.Instance,
				loggerResolver?.GetLogger<TimerManagerFactory>());

			// The pool core does not populate at construction; the V1 configurable
			// stack pool allocated its initial batch eagerly. Preserve that numeric
			// behavior by populating the initial batch here.
			if (pool is INumericalResizable resizable
				&& poolPolicy.InitialPopulation.Count > 0)
			{
				resizable.Resize(
					poolPolicy.InitialPopulation.Count);
			}

			return pool;
		}
	}
}
