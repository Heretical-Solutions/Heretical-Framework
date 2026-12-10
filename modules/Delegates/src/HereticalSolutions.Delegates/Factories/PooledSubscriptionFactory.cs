using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Factories
{
	/// <summary>
	/// Pool-backed subscription factory (explicit opt-in). Subscriptions are
	/// popped from per-closed-type pools and are recycled on
	/// <c>Cleanup()</c>/<c>Dispose()</c>: a recycled instance is handed out
	/// again by a later build with a different handler, so it must not be
	/// used after cleanup/disposal.
	/// </summary>
	/// <remarks>
	/// Steady-state builds (pool already created and holding recycled
	/// instances) produce no GC allocations: the element-creation delegates
	/// are created only once per closed subscription type.
	/// <para/>
	/// Pools are built through <see cref="IPoolCoreFactory"/> over a stack
	/// storage strategy with an eager initial allocation and fixed growth
	/// amounts.
	/// </remarks>
	public class PooledSubscriptionFactory
		: ISubscriptionFactory
	{
		private const int DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy poolPolicy;

		private readonly Dictionary<Type, object> poolsByType;

		public PooledSubscriptionFactory(
			IPoolCoreFactory poolCoreFactory,
			ILoggerResolver loggerResolver)
		{
			this.poolCoreFactory = poolCoreFactory;

			this.loggerResolver = loggerResolver;

			// V1 parity: every subscription pool pre-allocates 8 instances and
			// grows by 8.
			poolPolicy = new PoolPolicyBuilder()
				.WithInitialPopulation(
					AllocationAmount.Fixed(
						DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT))
				.WithGrowth(
					GrowthRule.Fixed(
						DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT))
				.WithDrainResponse(
					EDrainResponse.EXPAND)
				.Build();

			poolsByType = new Dictionary<Type, object>();
		}

		#region ISubscriptionFactory

		/// <inheritdoc/>
		public ISubscriptionNoArgs BuildSubscriptionNoArgs(
			Action handler)
		{
			IPool<SubscriptionNoArgs> pool;

			if (!poolsByType.TryGetValue(
				typeof(SubscriptionNoArgs),
				out var existingPool))
			{
				pool = CreateNoArgsPool();
			}
			else
			{
				pool = (IPool<SubscriptionNoArgs>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public ISubscriptionSingleArg<T1> BuildSubscriptionSingleArg<T1>(
			Action<T1> handler)
		{
			IPool<SubscriptionSingleArg<T1>> pool;

			if (!poolsByType.TryGetValue(
				typeof(SubscriptionSingleArg<T1>),
				out var existingPool))
			{
				pool = CreateSingleArgPool<T1>();
			}
			else
			{
				pool = (IPool<SubscriptionSingleArg<T1>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public ISubscriptionTwoArgs<T1, T2> BuildSubscriptionTwoArgs<T1, T2>(
			Action<T1, T2> handler)
		{
			IPool<SubscriptionTwoArgs<T1, T2>> pool;

			if (!poolsByType.TryGetValue(
				typeof(SubscriptionTwoArgs<T1, T2>),
				out var existingPool))
			{
				pool = CreateTwoArgsPool<T1, T2>();
			}
			else
			{
				pool = (IPool<SubscriptionTwoArgs<T1, T2>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public ISubscriptionThreeArgs<T1, T2, T3> BuildSubscriptionThreeArgs<T1, T2, T3>(
			Action<T1, T2, T3> handler)
		{
			IPool<SubscriptionThreeArgs<T1, T2, T3>> pool;

			if (!poolsByType.TryGetValue(
				typeof(SubscriptionThreeArgs<T1, T2, T3>),
				out var existingPool))
			{
				pool = CreateThreeArgsPool<T1, T2, T3>();
			}
			else
			{
				pool = (IPool<SubscriptionThreeArgs<T1, T2, T3>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		#endregion

		#region Pool creation (once per closed subscription type)

		private IPool<SubscriptionNoArgs> CreateNoArgsPool()
		{
			Func<SubscriptionNoArgs> allocationDelegate =
				() => new SubscriptionNoArgs(
					null,
					loggerResolver?.GetLogger<SubscriptionNoArgs>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(SubscriptionNoArgs),
				pool);

			return pool;
		}

		private IPool<SubscriptionSingleArg<T1>> CreateSingleArgPool<T1>()
		{
			Func<SubscriptionSingleArg<T1>> allocationDelegate =
				() => new SubscriptionSingleArg<T1>(
					null,
					loggerResolver?.GetLogger<SubscriptionSingleArg<T1>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(SubscriptionSingleArg<T1>),
				pool);

			return pool;
		}

		private IPool<SubscriptionTwoArgs<T1, T2>> CreateTwoArgsPool<T1, T2>()
		{
			Func<SubscriptionTwoArgs<T1, T2>> allocationDelegate =
				() => new SubscriptionTwoArgs<T1, T2>(
					null,
					loggerResolver?.GetLogger<SubscriptionTwoArgs<T1, T2>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(SubscriptionTwoArgs<T1, T2>),
				pool);

			return pool;
		}

		private IPool<SubscriptionThreeArgs<T1, T2, T3>> CreateThreeArgsPool<T1, T2, T3>()
		{
			Func<SubscriptionThreeArgs<T1, T2, T3>> allocationDelegate =
				() => new SubscriptionThreeArgs<T1, T2, T3>(
					null,
					loggerResolver?.GetLogger<SubscriptionThreeArgs<T1, T2, T3>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(SubscriptionThreeArgs<T1, T2, T3>),
				pool);

			return pool;
		}

		#endregion

		/// <summary>
		/// Builds a per-closed-type subscription pool over a stack storage
		/// strategy that allocates
		/// <see cref="DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT"/> instances eagerly
		/// and the additional allocation of
		/// <see cref="DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT"/> instances on
		/// growth.
		/// </summary>
		private IPool<TSubscription> BuildPool<TSubscription>(
			Func<TSubscription> allocationDelegate)
		{
			var allocationContext = new AllocationContext<TSubscription>(
				default,
				allocationDelegate,
				null);

			IPool<TSubscription> pool =
				poolCoreFactory.Build<TSubscription>(
					new StackStorage<TSubscription>(
						DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT),
					poolPolicy,
					allocationContext,
					NullSyncStrategy.Instance,
					loggerResolver?.GetLogger<PooledSubscriptionFactory>());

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
