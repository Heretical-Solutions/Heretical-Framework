using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Concurrent.Factories
{
	/// <summary>
	/// Pool-backed thread-safe subscription factory (explicit opt-in).
	/// Subscriptions are popped from per-closed-type pools — each a
	/// lock-synchronized <see cref="LockSyncStrategy"/>-based pool — and are
	/// recycled on <c>Cleanup()</c>/<c>Dispose()</c>: a recycled instance is
	/// handed out again by a later build with a different handler, so it must
	/// not be used after cleanup/disposal.
	/// </summary>
	/// <remarks>
	/// Pools are built over a monitor-based
	/// <see cref="ISyncStrategy"/>/<see cref="LockSyncStrategy"/> baked into
	/// <c>PoolCore</c>, so the pools built here are thread-safe, with an eager
	/// initial allocation and fixed growth amounts.
	/// </remarks>
	public class PooledConcurrentSubscriptionFactory
		: ISubscriptionFactory
	{
		private const int DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy poolPolicy;

		private readonly Dictionary<Type, object> poolsByType;

		private readonly object factoryLock;

		public PooledConcurrentSubscriptionFactory(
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

			factoryLock = new object();
		}

		#region ISubscriptionFactory

		/// <inheritdoc/>
		public ISubscriptionNoArgs BuildSubscriptionNoArgs(
			Action handler)
		{
			IPool<ConcurrentSubscriptionNoArgs> pool;

			lock (factoryLock)
			{
				if (!poolsByType.TryGetValue(
					typeof(ConcurrentSubscriptionNoArgs),
					out var existingPool))
				{
					pool = CreateNoArgsPool();
				}
				else
				{
					pool = (IPool<ConcurrentSubscriptionNoArgs>)existingPool;
				}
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
			IPool<ConcurrentSubscriptionSingleArg<T1>> pool;

			lock (factoryLock)
			{
				if (!poolsByType.TryGetValue(
					typeof(ConcurrentSubscriptionSingleArg<T1>),
					out var existingPool))
				{
					pool = CreateSingleArgPool<T1>();
				}
				else
				{
					pool = (IPool<ConcurrentSubscriptionSingleArg<T1>>)existingPool;
				}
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
			IPool<ConcurrentSubscriptionTwoArgs<T1, T2>> pool;

			lock (factoryLock)
			{
				if (!poolsByType.TryGetValue(
					typeof(ConcurrentSubscriptionTwoArgs<T1, T2>),
					out var existingPool))
				{
					pool = CreateTwoArgsPool<T1, T2>();
				}
				else
				{
					pool = (IPool<ConcurrentSubscriptionTwoArgs<T1, T2>>)existingPool;
				}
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
			IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> pool;

			lock (factoryLock)
			{
				if (!poolsByType.TryGetValue(
					typeof(ConcurrentSubscriptionThreeArgs<T1, T2, T3>),
					out var existingPool))
				{
					pool = CreateThreeArgsPool<T1, T2, T3>();
				}
				else
				{
					pool = (IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>)existingPool;
				}
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		#endregion

		#region Pool creation (once per closed subscription type, factory lock held)

		private IPool<ConcurrentSubscriptionNoArgs> CreateNoArgsPool()
		{
			Func<ConcurrentSubscriptionNoArgs> allocationDelegate =
				() => new ConcurrentSubscriptionNoArgs(
					null,
					loggerResolver?.GetLogger<ConcurrentSubscriptionNoArgs>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(ConcurrentSubscriptionNoArgs),
				pool);

			return pool;
		}

		private IPool<ConcurrentSubscriptionSingleArg<T1>> CreateSingleArgPool<T1>()
		{
			Func<ConcurrentSubscriptionSingleArg<T1>> allocationDelegate =
				() => new ConcurrentSubscriptionSingleArg<T1>(
					null,
					loggerResolver?.GetLogger<ConcurrentSubscriptionSingleArg<T1>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(ConcurrentSubscriptionSingleArg<T1>),
				pool);

			return pool;
		}

		private IPool<ConcurrentSubscriptionTwoArgs<T1, T2>> CreateTwoArgsPool<T1, T2>()
		{
			Func<ConcurrentSubscriptionTwoArgs<T1, T2>> allocationDelegate =
				() => new ConcurrentSubscriptionTwoArgs<T1, T2>(
					null,
					loggerResolver?.GetLogger<ConcurrentSubscriptionTwoArgs<T1, T2>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(ConcurrentSubscriptionTwoArgs<T1, T2>),
				pool);

			return pool;
		}

		private IPool<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> CreateThreeArgsPool<T1, T2, T3>()
		{
			Func<ConcurrentSubscriptionThreeArgs<T1, T2, T3>> allocationDelegate =
				() => new ConcurrentSubscriptionThreeArgs<T1, T2, T3>(
					null,
					loggerResolver?.GetLogger<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(ConcurrentSubscriptionThreeArgs<T1, T2, T3>),
				pool);

			return pool;
		}

		#endregion

		/// <summary>
		/// Builds a lock-synchronized per-closed-type subscription pool over a
		/// stack storage strategy that allocates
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
					new LockSyncStrategy(),
					loggerResolver?.GetLogger<PooledConcurrentSubscriptionFactory>());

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
