using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Delegates;
using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Adoption;
using HereticalSolutions.ObjectPools.Decorators.Adoption.Builders;
using HereticalSolutions.ObjectPools.Decorators.Adoption.Factories;
using HereticalSolutions.ObjectPools.Decorators.Cleanup;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;
using HereticalSolutions.ObjectPools.Decorators.Timers;
using HereticalSolutions.ObjectPools.Decorators.Timers.Builders;
using HereticalSolutions.ObjectPools.Decorators.Timers.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.Timers;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Lease decorator builder extensions: each of the four lease overloads
	/// (<c>DecoratedWithAdoption</c>, the two Cleanup lease overloads, and
	/// <c>DecoratedWithTimers</c>) actually wraps the built <c>CurrentPool</c>, so
	/// the built pool's behaviour is the decorated one, and decorators compose in
	/// call order (last applied = outermost).
	/// </summary>
	public class DecoratorBuilderTests
	{
		private static LeaseObjectPoolBuilder<T> NewBuilder<T>()
		{
			return new LeaseObjectPoolBuilder<T>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance);
		}

		private static MetadataBindingDescriptor TimerDescriptor<TMetadata>()
		{
			return new MetadataBindingDescriptor
			{
				BindingType = typeof(IContainsAllocatedTimer),
				ConcreteType = typeof(TMetadata),
			};
		}

		[Test]
		public void DecoratedWithAdoption_WrapsPoolAndForwardsAdoption()
		{
			var pool = NewBuilder<int>()
				.New()
				.WithAllocationDelegate(() => 0)
				.DecoratedWithAdoption(AdoptionDecoratorPoolFactory.Instance)
				.Build();

			Assert.IsInstanceOf<AdoptionDecoratorLeasePool<int>>(pool);

			var decorator = (AdoptionDecoratorLeasePool<int>)pool;

			Assert.IsInstanceOf<LeasePoolCore<int>>(decorator.InnerPool);

			// Grow the wrapped core so an uninitialized lease is available to adopt.
			((INumericalResizable)decorator.InnerPool).Resize(1);

			Assert.IsTrue(pool.TryAdopt(555, out var lease));
			Assert.AreEqual(555, lease.Value);
		}

		[Test]
		public void DecoratedWithCleanup_WrapsLeasePoolAndCleansValue()
		{
			var pool = NewBuilder<CleanuppableElement>()
				.New()
				.WithAllocationDelegate(() => new CleanuppableElement())
				.DecoratedWithCleanup(CleanupDecoratorPoolFactory.Instance)
				.Build();

			Assert.IsInstanceOf<CleanupDecoratorLeasePool<CleanuppableElement>>(pool);

			var lease = pool.Pop();

			lease.Push();

			Assert.AreEqual(2, lease.Value.CleanupCount); // cleaned on pop AND push
		}

		[Test]
		public void DecoratedWithListCleanup_WrapsLeasePoolAndClearsList()
		{
			var pool = NewBuilder<List<int>>()
				.New()
				.WithAllocationDelegate(() => new List<int>())
				.DecoratedWithListCleanup(CleanupDecoratorPoolFactory.Instance)
				.Build();

			Assert.IsInstanceOf<ListCleanupDecoratorLeasePool<List<int>>>(pool);

			var lease = pool.Pop();

			lease.Value.Add(1);
			lease.Value.Add(2);

			lease.Push();

			Assert.AreEqual(0, lease.Value.Count);
		}

		[Test]
		public void DecoratedWithTimers_WrapsLeasePoolAndArmsTimer()
		{
			var timer = new StubTimer();
			var manager = new StubTimerManager(timer);

			var pool = NewBuilder<int>()
				.New()
				.WithAllocationDelegate(() => 0)
				.WithMetadata(TimerDescriptor<AllocatedTimerMetadata>())
				.DecoratedWithTimers(
					TimerDecoratorPoolFactory.Instance,
					manager,
					5f)
				.Build();

			Assert.IsInstanceOf<TimerDecoratorLeasePool<int>>(pool);

			var lease = pool.Pop();

			var metadata = (AllocatedTimerMetadata)lease.Metadata.Get<IContainsAllocatedTimer>();

			Assert.IsNotNull(metadata.TimerHandle);
			Assert.IsTrue(manager.Allocated);
			Assert.AreEqual(ETimerState.STARTED, timer.State);
			Assert.AreEqual(5f, timer.CurrentDuration);

			pool.Push(lease);

			Assert.IsNull(metadata.TimerHandle);
			Assert.IsTrue(manager.Freed);
		}

		[Test]
		public void DecoratedWithTimers_TimeoutPushesLeaseBack()
		{
			var timer = new StubTimer();
			var manager = new StubTimerManager(timer);

			var pool = NewBuilder<int>()
				.New()
				.WithAllocationDelegate(() => 0)
				.WithMetadata(TimerDescriptor<PushableTimerMetadata>())
				.DecoratedWithTimers(
					TimerDecoratorPoolFactory.Instance,
					manager,
					5f)
				.Build();

			var lease = pool.Pop();

			var metadata = (PushableTimerMetadata)lease.Metadata.Get<IContainsAllocatedTimer>();

			var subscription = (StubTimerSubscription)metadata.PushToPoolOnTimeoutSubscription;

			Assert.IsTrue(subscription.Active);

			subscription.OnInvoked = _ => pool.Push(lease);

			timer.RaiseFinish();

			Assert.IsNull(metadata.TimerHandle);
			Assert.IsFalse(subscription.Active);
			Assert.IsTrue(manager.Freed);

			Assert.AreSame(lease, pool.Pop());
		}

		[Test]
		public void Decorators_ChainInCallOrder()
		{
			var pool = NewBuilder<CleanuppableElement>()
				.New()
				.WithAllocationDelegate(() => new CleanuppableElement())
				.DecoratedWithCleanup(CleanupDecoratorPoolFactory.Instance)
				.DecoratedWithAdoption(AdoptionDecoratorPoolFactory.Instance)
				.Build();

			// Applied last is outermost (adoption), wrapping the earlier cleanup layer.
			Assert.IsInstanceOf<AdoptionDecoratorLeasePool<CleanuppableElement>>(pool);

			var adoption = (AdoptionDecoratorLeasePool<CleanuppableElement>)pool;

			Assert.IsInstanceOf<CleanupDecoratorLeasePool<CleanuppableElement>>(adoption.InnerPool);
		}

		private sealed class PushableTimerMetadata
			: IContainsAllocatedTimer
		{
			public PushableTimerMetadata()
			{
				PushToPoolOnTimeoutSubscription = new StubTimerSubscription();
			}

			public ITimerHandle TimerHandle { get; set; }

			public ISubscriptionSingleArg<ITimer> PushToPoolOnTimeoutSubscription { get; set; }
		}
	}
}
