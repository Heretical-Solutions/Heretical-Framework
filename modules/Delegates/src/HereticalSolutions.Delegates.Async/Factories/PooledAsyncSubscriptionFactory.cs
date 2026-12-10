using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async.Factories
{
	/// <summary>
	/// Pool-backed async subscription factory (explicit opt-in).
	/// Subscriptions are popped from per-closed-type pools and are recycled
	/// on <c>Cleanup()</c>/<c>Dispose()</c>: a recycled instance is handed
	/// out again by a later build with a different handler, so it must not
	/// be used after cleanup/disposal.
	/// </summary>
	/// <remarks>
	/// Pools are built through <see cref="IPoolCoreFactory"/> over a stack
	/// storage strategy with an eager initial allocation and fixed growth
	/// amounts.
	/// </remarks>
	public class PooledAsyncSubscriptionFactory
		: IAsyncSubscriptionFactory
	{
		private const int DEFAULT_POOL_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_POOL_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		private readonly IPoolCoreFactory poolCoreFactory;

		private readonly ILoggerResolver loggerResolver;

		private readonly PoolPolicy poolPolicy;

		private readonly Dictionary<Type, object> poolsByType;

		public PooledAsyncSubscriptionFactory(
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

		#region IAsyncSubscriptionFactory

		/// <inheritdoc/>
		public IAsyncSubscriptionNoArgs BuildAsyncSubscriptionNoArgs(
			Func<AsyncExecutionContext, Task> handler)
		{
			IPool<AsyncSubscriptionNoArgs> pool;

			if (!poolsByType.TryGetValue(
				typeof(AsyncSubscriptionNoArgs),
				out var existingPool))
			{
				pool = CreateNoArgsPool();
			}
			else
			{
				pool = (IPool<AsyncSubscriptionNoArgs>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionSingleArg<T1> BuildAsyncSubscriptionSingleArg<T1>(
			Func<T1, AsyncExecutionContext, Task> handler)
		{
			IPool<AsyncSubscriptionSingleArg<T1>> pool;

			if (!poolsByType.TryGetValue(
				typeof(AsyncSubscriptionSingleArg<T1>),
				out var existingPool))
			{
				pool = CreateSingleArgPool<T1>();
			}
			else
			{
				pool = (IPool<AsyncSubscriptionSingleArg<T1>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionTwoArgs<T1, T2> BuildAsyncSubscriptionTwoArgs<T1, T2>(
			Func<T1, T2, AsyncExecutionContext, Task> handler)
		{
			IPool<AsyncSubscriptionTwoArgs<T1, T2>> pool;

			if (!poolsByType.TryGetValue(
				typeof(AsyncSubscriptionTwoArgs<T1, T2>),
				out var existingPool))
			{
				pool = CreateTwoArgsPool<T1, T2>();
			}
			else
			{
				pool = (IPool<AsyncSubscriptionTwoArgs<T1, T2>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionThreeArgs<T1, T2, T3> BuildAsyncSubscriptionThreeArgs<T1, T2, T3>(
			Func<T1, T2, T3, AsyncExecutionContext, Task> handler)
		{
			IPool<AsyncSubscriptionThreeArgs<T1, T2, T3>> pool;

			if (!poolsByType.TryGetValue(
				typeof(AsyncSubscriptionThreeArgs<T1, T2, T3>),
				out var existingPool))
			{
				pool = CreateThreeArgsPool<T1, T2, T3>();
			}
			else
			{
				pool = (IPool<AsyncSubscriptionThreeArgs<T1, T2, T3>>)existingPool;
			}

			var instance = pool.Pop();

			instance.Initialize(
				handler,
				pool);

			return instance;
		}

		#endregion

		#region Pool creation (once per closed subscription type)

		private IPool<AsyncSubscriptionNoArgs> CreateNoArgsPool()
		{
			Func<AsyncSubscriptionNoArgs> allocationDelegate =
				() => new AsyncSubscriptionNoArgs(
					null,
					loggerResolver?.GetLogger<AsyncSubscriptionNoArgs>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(AsyncSubscriptionNoArgs),
				pool);

			return pool;
		}

		private IPool<AsyncSubscriptionSingleArg<T1>> CreateSingleArgPool<T1>()
		{
			Func<AsyncSubscriptionSingleArg<T1>> allocationDelegate =
				() => new AsyncSubscriptionSingleArg<T1>(
					null,
					loggerResolver?.GetLogger<AsyncSubscriptionSingleArg<T1>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(AsyncSubscriptionSingleArg<T1>),
				pool);

			return pool;
		}

		private IPool<AsyncSubscriptionTwoArgs<T1, T2>> CreateTwoArgsPool<T1, T2>()
		{
			Func<AsyncSubscriptionTwoArgs<T1, T2>> allocationDelegate =
				() => new AsyncSubscriptionTwoArgs<T1, T2>(
					null,
					loggerResolver?.GetLogger<AsyncSubscriptionTwoArgs<T1, T2>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(AsyncSubscriptionTwoArgs<T1, T2>),
				pool);

			return pool;
		}

		private IPool<AsyncSubscriptionThreeArgs<T1, T2, T3>> CreateThreeArgsPool<T1, T2, T3>()
		{
			Func<AsyncSubscriptionThreeArgs<T1, T2, T3>> allocationDelegate =
				() => new AsyncSubscriptionThreeArgs<T1, T2, T3>(
					null,
					loggerResolver?.GetLogger<AsyncSubscriptionThreeArgs<T1, T2, T3>>());

			var pool = BuildPool(
				allocationDelegate);

			poolsByType.Add(
				typeof(AsyncSubscriptionThreeArgs<T1, T2, T3>),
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
					loggerResolver?.GetLogger<PooledAsyncSubscriptionFactory>());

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
