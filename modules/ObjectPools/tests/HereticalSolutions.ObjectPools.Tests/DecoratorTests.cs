using System.Collections;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Decorator behaviour. Covers the V1 regressions: R5 (async lease cleanup
	/// cleans the value, not the lease) and R6 (list-cleanup reachable via builder).
	/// </summary>
	public class DecoratorTests
	{
		private static LeasePoolCore<T> BuildLeasePool<T>(
			System.Func<T> valueAllocator)
		{
			var policy = PoolPolicy.Default;

			var leaseAllocationContext = new AllocationContext<IPoolLease<T>>(
				default,
				() => new PoolLease<T>(new TestMetadata()),
				null);

			var valueAllocationContext = new AllocationContext<T>(
				default,
				valueAllocator,
				null);

			var innerPool = new PoolCore<IPoolLease<T>>(
				new StackStorage<IPoolLease<T>>(0),
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			return new LeasePoolCore<T>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);
		}

		[Test]
		public void CleanupDecoratorPool_CleansElementOnPush()
		{
			var policy = PoolPolicy.Default;

			var allocationContext = new AllocationContext<CleanuppableElement>(
				default,
				() => new CleanuppableElement(),
				null);

			var core = new PoolCore<CleanuppableElement>(
				new StackStorage<CleanuppableElement>(0),
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			var decorator = new CleanupDecoratorPool<CleanuppableElement>(core);

			var element = decorator.Pop();

			decorator.Push(element);

			Assert.AreEqual(2, element.CleanupCount); // cleaned on pop AND push
		}

		[Test]
		public void CleanupDecoratorLeasePool_CleansValueOnPush()
		{
			var pool = BuildLeasePool(() => new CleanuppableElement());

			var decorator = new CleanupDecoratorLeasePool<CleanuppableElement>(pool);

			var lease = decorator.Pop();

			decorator.Push(lease);

			Assert.AreEqual(2, lease.Value.CleanupCount); // cleaned on pop AND push
		}

		// R5 regression: async lease cleanup must clean the VALUE, not the lease.
		[Test]
		public void CleanupDecoratorAsyncLeasePool_CleansValue_NotLease()
		{
			var policy = PoolPolicy.Default;

			var leaseAllocationContext = new Allocations.Async.AsyncAllocationContext<IAsyncPoolLease<CleanuppableElement>>(
				default,
				() => System.Threading.Tasks.Task.FromResult<IAsyncPoolLease<CleanuppableElement>>(
					new AsyncPoolLease<CleanuppableElement>(new TestMetadata())),
				null);

			var valueAllocationContext = new Allocations.Async.AsyncAllocationContext<CleanuppableElement>(
				default,
				() => System.Threading.Tasks.Task.FromResult(new CleanuppableElement()),
				null);

			var innerPool = new AsyncPoolCore<IAsyncPoolLease<CleanuppableElement>>(
				new StackStorage<IAsyncPoolLease<CleanuppableElement>>(0),
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			var leasePool = new AsyncLeasePoolCore<CleanuppableElement>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);

			var decorator = new CleanupDecoratorAsyncLeasePool<CleanuppableElement>(leasePool);

			var asyncContext = new Asynchronous.AsyncExecutionContext
			{
				CancellationToken = System.Threading.CancellationToken.None,
			};

			var lease = decorator.Pop(asyncContext).GetAwaiter().GetResult();

			decorator.Push(lease, asyncContext).GetAwaiter().GetResult();

			// The VALUE must be cleaned (the lease itself is not ICleanuppable-tracked here).
			Assert.AreEqual(2, lease.Value.CleanupCount); // cleaned on pop AND push (on the VALUE, not the lease)
		}

		// R6 regression: DecoratedWithListCleanup builds a LIST-cleanup decorator.
		[Test]
		public void DecoratedWithListCleanup_BuildsListCleanupDecorator()
		{
			var builder = new ObjectPoolBuilder<List<int>>(
				Factories.PoolCoreFactories.Instance);

			var pool = builder.New()
				.WithAllocationDelegate(() => new List<int>())
				.DecoratedWithListCleanup(CleanupDecoratorPoolFactory.Instance)
				.Build();

			Assert.IsInstanceOf<ListCleanupDecoratorPool<List<int>>>(pool);
		}

		[Test]
		public void ListCleanupDecoratorPool_ClearsListOnPush()
		{
			var policy = PoolPolicy.Default;

			var allocationContext = new AllocationContext<List<int>>(
				default,
				() => new List<int>(),
				null);

			var core = new PoolCore<List<int>>(
				new StackStorage<List<int>>(0),
				policy,
				allocationContext,
				NullSyncStrategy.Instance,
				null);

			var decorator = new ListCleanupDecoratorPool<List<int>>(core);

			var list = decorator.Pop();

			list.Add(1);
			list.Add(2);

			decorator.Push(list);

			Assert.AreEqual(0, list.Count);
		}

		[Test]
		public void AdoptionDecorator_ForwardsTryAdopt()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.EXPAND)
				.Build(isLease: true);

			var storage = new StackStorage<IPoolLease<int>>(0);

			storage.Add(new PoolLease<int>(new TestMetadata()));

			var leaseAllocationContext = new AllocationContext<IPoolLease<int>>(
				default,
				() => new PoolLease<int>(new TestMetadata()),
				null);

			var valueAllocationContext = new AllocationContext<int>(
				default,
				() => 0,
				null);

			var innerPool = new PoolCore<IPoolLease<int>>(
				storage,
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			var leasePool = new LeasePoolCore<int>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);

			var decorator = new Decorators.Adoption.AdoptionDecoratorLeasePool<int>(leasePool);

			bool adopted = decorator.TryAdopt(555, out var lease);

			Assert.IsTrue(adopted);
			Assert.AreEqual(555, lease.Value);
		}
	}
}
