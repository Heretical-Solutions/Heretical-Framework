using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Decorators.Timers;
using HereticalSolutions.ObjectPools.Decorators.Timers.Factories;
using HereticalSolutions.Synchronization.Time;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.Timers;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Timers decorator behaviour. The decorator is exercised over a REAL merged
	/// <see cref="LeasePoolCore{T}"/>; the timer and the timer manager are minimal
	/// test doubles (the audit-permitted stub path — constructing a real
	/// ITimerManager would pull the entire Synchronization/Delegates implementation
	/// stack into this module's test project for no extra coverage of the decorator).
	/// </summary>
	public class TimerDecoratorTests
	{
		private sealed class Fixture
		{
			public StubTimer Timer;
			public StubTimerManager Manager;
			public AllocatedTimerMetadata Metadata;
			public StubTimerSubscription Subscription;
			public TimerDecoratorLeasePool<int> Decorator;
			public LeasePoolCore<int> InnerPool;
		}

		private static Fixture Build(float defaultDuration = 5f)
		{
			var fixture = new Fixture();

			fixture.Timer = new StubTimer();
			fixture.Manager = new StubTimerManager(fixture.Timer);
			fixture.Metadata = new AllocatedTimerMetadata();
			fixture.Subscription = new StubTimerSubscription();
			fixture.Metadata.PushToPoolOnTimeoutSubscription = fixture.Subscription;

			var policy = PoolPolicy.Default;

			var leaseAllocationContext = new AllocationContext<IPoolLease<int>>(
				default,
				() =>
				{
					var container = new TestMetadata();

					container.Set<IContainsAllocatedTimer>(fixture.Metadata);

					var lease = new PoolLease<int>(container);

					fixture.Subscription.OnInvoked = _ => fixture.Decorator.Push(lease);

					return lease;
				},
				null);

			var valueAllocationContext = new AllocationContext<int>(
				default,
				() => 0,
				null);

			var inner = new PoolCore<IPoolLease<int>>(
				new StackStorage<IPoolLease<int>>(0),
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			fixture.InnerPool = new LeasePoolCore<int>(
				inner,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);

			fixture.Decorator = new TimerDecoratorLeasePool<int>(
				fixture.InnerPool,
				fixture.Manager,
				defaultDuration,
				null);

			return fixture;
		}

		[Test]
		public void Pop_AllocatesArmsAndStartsTimer()
		{
			var fixture = Build();

			var lease = fixture.Decorator.Pop();

			Assert.IsNotNull(fixture.Metadata.TimerHandle);
			Assert.AreSame(fixture.Manager.Handle, fixture.Metadata.TimerHandle);
			Assert.IsTrue(fixture.Subscription.Active);
			Assert.AreEqual(ETimerState.STARTED, fixture.Timer.State);
			Assert.AreEqual(5f, fixture.Timer.CurrentDuration);
		}

		[Test]
		public void Pop_DurationArgumentOverridesDefault()
		{
			var fixture = Build();

			fixture.Decorator.Pop(new IPoolPopArgument[] { new DurationArgument { Duration = 2f } });

			Assert.AreEqual(2f, fixture.Timer.CurrentDuration);
			Assert.AreEqual(ETimerState.STARTED, fixture.Timer.State);
		}

		[Test]
		public void Pop_NegativeDurationDisablesTimer()
		{
			var fixture = Build();

			fixture.Decorator.Pop(new IPoolPopArgument[] { new DurationArgument { Duration = -1f } });

			Assert.IsNull(fixture.Metadata.TimerHandle);
			Assert.IsFalse(fixture.Manager.Allocated);
		}

		[Test]
		public void Timeout_PushesLeaseBackToPool()
		{
			var fixture = Build();

			var lease = fixture.Decorator.Pop();

			Assert.IsNotNull(fixture.Metadata.TimerHandle);

			fixture.Timer.RaiseFinish();

			Assert.IsNull(fixture.Metadata.TimerHandle);
			Assert.IsFalse(fixture.Subscription.Active);
			Assert.IsTrue(fixture.Manager.Freed);

			var poppedAgain = fixture.Decorator.Pop();

			Assert.AreSame(lease, poppedAgain);
		}

		[Test]
		public void Push_UnsubscribesAndFreesTimer()
		{
			var fixture = Build();

			var lease = fixture.Decorator.Pop();

			Assert.IsNotNull(fixture.Metadata.TimerHandle);

			fixture.Decorator.Push(lease);

			Assert.IsNull(fixture.Metadata.TimerHandle);
			Assert.IsFalse(fixture.Subscription.Active);
			Assert.IsTrue(fixture.Manager.Freed);
		}

		[Test]
		public void Metadata_RetargetsToV2SubscriptionSingleArg()
		{
			var type = typeof(ISubscriptionSingleArg<ITimer>);

			Assert.AreEqual(
				type,
				typeof(IContainsAllocatedTimer)
					.GetProperty("PushToPoolOnTimeoutSubscription").PropertyType);
			Assert.AreEqual(
				type,
				typeof(AllocatedTimerMetadata)
					.GetProperty("PushToPoolOnTimeoutSubscription").PropertyType);
		}

		[Test]
		public void DurationArgument_DefaultsAndImplementsPopArgument()
		{
			var argument = new DurationArgument();

			Assert.AreEqual(0f, argument.Duration);
			Assert.IsInstanceOf<IPoolPopArgument>(argument);
		}

		[Test]
		public void Factory_IsSingletonAndBuildsDecorator()
		{
			var fixture = Build();

			Assert.AreSame(
				TimerDecoratorPoolFactory.Instance,
				TimerDecoratorPoolFactory.Instance);

			var decorator = TimerDecoratorPoolFactory.Instance.BuildTimerDecoratorLeasePool<int>(
				fixture.InnerPool,
				fixture.Manager,
				5f,
				null);

			Assert.IsInstanceOf<TimerDecoratorLeasePool<int>>(decorator);
			Assert.AreSame(fixture.InnerPool, decorator.InnerPool);
		}
	}

	public sealed class StubTimerSubscription : ISubscriptionSingleArg<ITimer>
	{
		private ISubscribableSingleArg<ITimer> publisher;

		public Action<ITimer> OnInvoked;

		public bool Active => publisher != null;

		public bool Subscribe(ISubscribableSingleArg<ITimer> p)
		{
			if (publisher != null) return false;
			publisher = p;
			p.Subscribe(this);
			return true;
		}

		public bool Unsubscribe()
		{
			if (publisher == null) return false;
			publisher.Unsubscribe(this);
			publisher = null;
			return true;
		}

		public void Invoke(ITimer arg) => OnInvoked?.Invoke(arg);

		public void Cleanup() { }

		public void Dispose() { }
	}

	public sealed class StubSubscribable : ISubscribableSingleArg<ITimer>
	{
		private readonly List<ISubscriptionSingleArg<ITimer>> subscriptions = new List<ISubscriptionSingleArg<ITimer>>();

		public int SubscriptionCount => subscriptions.Count;

		public void UnsubscribeAll() => subscriptions.Clear();

		public bool Subscribe(ISubscriptionSingleArg<ITimer> subscription) { subscriptions.Add(subscription); return true; }

		public bool Unsubscribe(ISubscriptionSingleArg<ITimer> subscription) => subscriptions.Remove(subscription);

		public LinkedListEnumerable<ISubscriptionSingleArg<ITimer>> AllSubscriptions => default;

		public void Publish(ITimer value)
		{
			for (int i = subscriptions.Count - 1; i >= 0; i--)
				subscriptions[i].Invoke(value);
		}

		public void Cleanup() => subscriptions.Clear();

		public void Dispose() => subscriptions.Clear();
	}

	public sealed class StubTimer : IFloatTimer
	{
		private readonly StubSubscribable onFinish = new StubSubscribable();

		public string ID => "stub";

		public ETimerState State { get; private set; } = ETimerState.INACTIVE;

		public float ProgressNormal => 0f;

		public bool Accumulate { get; set; }

		public bool Repeat { get; set; }

		public bool FlushTimeElapsedOnRepeat { get; set; }

		public bool FireRepeatCallbackOnFinish { get; set; }

		public float TimeElapsed { get; private set; }

		public float Countdown => CurrentDuration - TimeElapsed;

		public float CurrentDuration { get; private set; }

		public float DefaultDuration => 0f;

		public ISubscribableSingleArg<ITimer> OnStart => null;

		public ISubscribableSingleArg<ITimer> OnStartRepeated => null;

		public ISubscribableSingleArg<ITimer> OnPause => null;

		public ISubscribableSingleArg<ITimer> OnResume => null;

		public ISubscribableSingleArg<ITimer> OnFinish => onFinish;

		public ISubscribableSingleArg<ITimer> OnFinishRepeated => null;

		public ISubscribableSingleArg<ITimer> OnAbort => null;

		public ISubscription SynchronizationSubscription => null;

		public void Reset() { TimeElapsed = 0f; CurrentDuration = 0f; State = ETimerState.INACTIVE; }

		public void Reset(float duration) { TimeElapsed = 0f; CurrentDuration = duration; State = ETimerState.INACTIVE; }

		public void Start() => State = ETimerState.STARTED;

		public void Start(float duration) { CurrentDuration = duration; State = ETimerState.STARTED; }

		public void Pause() => State = ETimerState.PAUSED;

		public void Resume() => State = ETimerState.STARTED;

		public void Resume(float duration) { CurrentDuration = duration; State = ETimerState.STARTED; }

		public void Abort() => State = ETimerState.INACTIVE;

		public void Finish() { State = ETimerState.FINISHED; onFinish.Publish(this); }

		public void Synchronize(float delta) => TimeElapsed += delta;

		public void RaiseFinish() { State = ETimerState.FINISHED; onFinish.Publish(this); }
	}

	public sealed class StubTimerHandle : ITimerHandle
	{
		public StubTimerHandle(ITimerManager owner, IFloatTimer timer) { Owner = owner; Timer = timer; }

		public IFloatTimer Timer { get; }

		public ITimerManager Owner { get; }

		public bool IsValid { get; private set; } = true;

		public void Free() => IsValid = false;
	}

	public sealed class StubTimerManager : ITimerManager
	{
		private readonly StubTimer timer;

		public string ID => "stub manager";

		public StubTimerManager(StubTimer timer) { this.timer = timer; }

		public bool Allocated { get; private set; }

		public bool Freed { get; private set; }

		public ITimerHandle Handle { get; private set; }

		public ITimeUpdater TimeUpdater => null;

		public ITimerHandle AllocateTimer()
		{
			Allocated = true;
			Freed = false;
			Handle = new StubTimerHandle(this, timer);
			return Handle;
		}

		public void FreeTimer(ITimerHandle handle)
		{
			Freed = true;
			handle.Free();
		}
	}
}
