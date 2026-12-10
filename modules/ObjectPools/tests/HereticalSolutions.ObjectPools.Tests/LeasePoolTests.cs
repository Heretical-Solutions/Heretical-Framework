using System;

using HereticalSolutions.Allocations;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Lease pool behaviour: lifecycle, set-once pool injection (R2), post-build
	/// population (R1), adoption (R9), recycle drain, double-push protection.
	/// </summary>
	public class LeasePoolTests
	{
		private static int counter;

		private static int AllocateValue() => ++counter;

		private static LeasePoolCore<int> BuildLeasePool(
			PoolPolicy policy,
			IPoolStorage<IPoolLease<int>> storage = null)
		{
			var leaseAllocationContext = new AllocationContext<IPoolLease<int>>(
				default,
				() => new PoolLease<int>(new TestMetadata()),
				null);

			var valueAllocationContext = new AllocationContext<int>(
				default,
				AllocateValue,
				null);

			var innerPool = new PoolCore<IPoolLease<int>>(
				storage ?? new StackStorage<IPoolLease<int>>(0),
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			return new LeasePoolCore<int>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);
		}

		[Test]
		public void Pop_LazyValueInit_AllocatesValueOnFirstPop()
		{
			counter = 0;

			var pool = BuildLeasePool(PoolPolicy.Default);

			var lease = pool.Pop();

			Assert.AreEqual(EPoolLeaseStatus.POPPED, lease.Status);
			Assert.AreEqual(1, lease.Value); // value allocated on first pop
		}

		[Test]
		public void Push_SetsStatusPushed()
		{
			var pool = BuildLeasePool(PoolPolicy.Default);

			var lease = pool.Pop();

			pool.Push(lease);

			Assert.AreEqual(EPoolLeaseStatus.PUSHED, lease.Status);
		}

		[Test]
		public void Push_WhenAlreadyPushed_ThrowsDoublePush()
		{
			var pool = BuildLeasePool(PoolPolicy.Default);

			var lease = pool.Pop();

			pool.Push(lease);

			Assert.Throws<DoublePushException>(() => pool.Push(lease));
		}

		// R2: SetPool is set-once.
		[Test]
		public void SetPool_SecondCall_Throws()
		{
			var lease = new PoolLease<int>(new TestMetadata());

			var pool = BuildLeasePool(PoolPolicy.Default);

			((IPoolLeaseInternal<int>)lease).SetPool(pool);

			Assert.Throws<PoolException>(
				() => ((IPoolLeaseInternal<int>)lease).SetPool(pool));
		}

		// R2: lease.Push() returns to the injected pool.
		[Test]
		public void LeasePush_ReturnsToInjectedPool()
		{
			var pool = BuildLeasePool(PoolPolicy.Default);

			var lease = pool.Pop();

			// Inject the pool as the lease's top layer.
			((IPoolLeaseInternal<int>)lease).SetPool(pool);

			lease.Push();

			Assert.AreEqual(EPoolLeaseStatus.PUSHED, lease.Status);
		}

		// R9: adoption assigns a foreign value to an uninitialized lease.
		[Test]
		public void TryAdopt_AssignsForeignValue()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.EXPAND)
				.Build(isLease: true);

			// Pre-create one uninitialized lease in storage.
			var storage = new StackStorage<IPoolLease<int>>(0);

			var uninitializedLease = new PoolLease<int>(new TestMetadata());

			storage.Add(uninitializedLease);

			var pool = BuildLeasePool(policy, storage);

			bool adopted = pool.TryAdopt(777, out var lease);

			Assert.IsTrue(adopted);
			Assert.AreEqual(777, lease.Value);
			Assert.AreEqual(EPoolLeaseStatus.PUSHED, lease.Status);
		}

		[Test]
		public void TryAdopt_NoUninitializedLease_ReturnsFalse()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.TRY_POP)
				.Build(isLease: true);

			// Empty storage — no leases at all.
			var pool = BuildLeasePool(policy, new StackStorage<IPoolLease<int>>(0));

			Assert.IsFalse(pool.TryAdopt(777, out _));
		}

		[Test]
		public void RecycleOldest_RecyclesOldestCheckout()
		{
			var policy = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.RECYCLE_OLDEST)
				.Build(isLease: true);

			// Two leases, both will be popped.
			var storage = new StackStorage<IPoolLease<int>>(0);

			var leaseA = new PoolLease<int>(new TestMetadata());
			var leaseB = new PoolLease<int>(new TestMetadata());

			storage.Add(leaseA);
			storage.Add(leaseB);

			var pool = BuildLeasePool(policy, storage);

			var first = pool.Pop();
			var second = pool.Pop();

			// Pool drained. Next pop recycles the oldest checkout (first).
			var recycled = pool.Pop();

			Assert.AreSame(first, recycled);
			Assert.AreEqual(EPoolLeaseStatus.POPPED, recycled.Status);
		}

		[Test]
		public void ForeignLease_Push_Throws()
		{
			var pool = BuildLeasePool(PoolPolicy.Default);

			// A lease that doesn't implement the internal contract.
			var foreign = new ForeignLease();

			Assert.Throws<ForeignElementException>(() => pool.Push(foreign));
		}

		private sealed class ForeignLease : IPoolLease<int>
		{
			public int Value { get; set; }

			public EPoolLeaseStatus Status => EPoolLeaseStatus.POPPED;

			public Metadata.IMetadata Metadata => null;

			public void Push() { }
		}
	}
}
