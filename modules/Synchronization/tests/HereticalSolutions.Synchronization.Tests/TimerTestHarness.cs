using System;
using System.Collections.Generic;

using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;
using HereticalSolutions.Synchronization;
using HereticalSolutions.Synchronization.Time.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers.Factories;
using HereticalSolutions.Synchronization.Time.Timers;
using HereticalSolutions.Synchronization.Time.Timers.Factories;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Builds the real Timers / Time / TimerManagers factory chain over the accepted
	/// V2 delegate infrastructure and provides timers plus event recording for tests.
	/// The full harness (D-046 rung 3): the Time/TimerManagers factory members that
	/// deferred at rung 2 now land, rewired to the merged V2 factories.
	/// </summary>
	public class TimerTestHarness
	{
		public ISubscriptionFactory SubscriptionFactory { get; }

		public IPublisherFactory PublisherFactory { get; }

		public TimerFactory TimerFactory { get; }

		public WallClockTimerFactory WallClockTimerFactory { get; }

		public TimeUpdaterFactory TimeUpdaterFactory { get; }

		public TimerManagerFactory TimerManagerFactory { get; }

		public TimerTestHarness()
		{
			var poolCoreFactory = new PoolCoreFactory();

			var bagFactory = new NonAllocBagFactory();

			// The merged V2 delegate factories accept a null logger resolver, matching
			// the Delegates module's own tests; the Timers tests do not need a logger.
			PublisherFactory = new PublisherFactory(
				poolCoreFactory,
				bagFactory,
				null);

			SubscriptionFactory = new SubscriptionFactory(
				null);

			TimerFactory = new TimerFactory(
				PublisherFactory,
				SubscriptionFactory);

			WallClockTimerFactory = new WallClockTimerFactory(
				PublisherFactory,
				SubscriptionFactory);

			TimeUpdaterFactory = new TimeUpdaterFactory(
				SubscriptionFactory,
				PublisherFactory,
				TimerFactory);

			TimerManagerFactory = new TimerManagerFactory(
				TimeUpdaterFactory,
				TimerFactory,
				SubscriptionFactory,
				poolCoreFactory);
		}

		public FloatTimer BuildFloatTimer(
			float defaultDuration = 0f,
			string id = "test timer")
		{
			return TimerFactory.BuildFloatTimer(
				id,
				defaultDuration);
		}

		public TickTimer BuildTickTimer(
			uint defaultDuration = 0u,
			string id = "test timer")
		{
			return TimerFactory.BuildTickTimer(
				id,
				defaultDuration);
		}

		public WallClockTimer BuildWallClockTimer(
			IDateTimeProvider dateTimeProvider,
			TimeSpan defaultDuration = default,
			string id = "test timer")
		{
			return WallClockTimerFactory.BuildWallClockTimer(
				id,
				defaultDuration,
				dateTimeProvider);
		}
	}

	/// <summary>
	/// Deterministic <see cref="IDateTimeProvider"/> for wall-clock timer tests.
	/// </summary>
	public class FakeDateTimeProvider
		: IDateTimeProvider
	{
		public static readonly DateTime T0 =
			new DateTime(
				2026, 8, 2, 21, 0, 0,
				DateTimeKind.Utc);

		public DateTime UtcNow { get; set; }

		public FakeDateTimeProvider()
		{
			UtcNow = T0;
		}

		public void Advance(
			TimeSpan delta)
		{
			UtcNow += delta;
		}
	}

	/// <summary>
	/// Subscribes to all seven lifecycle events of a timer and records publish order.
	/// </summary>
	public class TimerEventLog
	{
		private readonly List<string> log = new List<string>();

		private readonly List<ISubscription> subscriptions =
			new List<ISubscription>();

		public IReadOnlyList<string> Log => log;

		public TimerEventLog(
			ITimer timer,
			ISubscriptionFactory subscriptionFactory)
		{
			Hook(
				timer.OnStart,
				nameof(ITimer.OnStart),
				subscriptionFactory);

			Hook(
				timer.OnStartRepeated,
				nameof(ITimer.OnStartRepeated),
				subscriptionFactory);

			Hook(
				timer.OnPause,
				nameof(ITimer.OnPause),
				subscriptionFactory);

			Hook(
				timer.OnResume,
				nameof(ITimer.OnResume),
				subscriptionFactory);

			Hook(
				timer.OnFinish,
				nameof(ITimer.OnFinish),
				subscriptionFactory);

			Hook(
				timer.OnFinishRepeated,
				nameof(ITimer.OnFinishRepeated),
				subscriptionFactory);

			Hook(
				timer.OnAbort,
				nameof(ITimer.OnAbort),
				subscriptionFactory);
		}

		private void Hook(
			ISubscribableSingleArg<ITimer> subscribable,
			string eventName,
			ISubscriptionFactory subscriptionFactory)
		{
			var subscription = subscriptionFactory
				.BuildSubscriptionSingleArg<ITimer>(
					timer => log.Add(eventName));

			subscribable.Subscribe(
				subscription);

			subscriptions.Add(
				subscription);
		}

		public void Clear()
		{
			log.Clear();
		}
	}

	/// <summary>
	/// Records float deltas received through the synchronization provider pattern.
	/// </summary>
	public class DeltaRecorder
		: ISynchronizableWithDelta<float>,
		  ISynchronizationSubscriber
	{
		private readonly List<float> deltas = new List<float>();

		public IReadOnlyList<float> Deltas => deltas;

		public ISubscription SynchronizationSubscription { get; }

		public DeltaRecorder(
			ISubscriptionFactory subscriptionFactory)
		{
			SynchronizationSubscription = subscriptionFactory
				.BuildSubscriptionSingleArg<float>(
					delta => deltas.Add(delta));
		}

		public void Synchronize(
			float delta)
		{
			deltas.Add(delta);
		}

		public void Clear()
		{
			deltas.Clear();
		}
	}

	/// <summary>
	/// Counts no-arg pulses received through the synchronization provider pattern.
	/// </summary>
	public class TickRecorder
		: ISynchronizable,
		  ISynchronizationSubscriber
	{
		public int Count { get; private set; }

		public ISubscription SynchronizationSubscription { get; }

		public TickRecorder(
			ISubscriptionFactory subscriptionFactory)
		{
			SynchronizationSubscription = subscriptionFactory
				.BuildSubscriptionNoArgs(
					() => Count++);
		}

		public void Synchronize()
		{
			Count++;
		}
	}

	/// <summary>
	/// An <see cref="ISynchronizableWithDelta{TDelta}"/> that is deliberately NOT an
	/// <see cref="ISynchronizationSubscriber"/> — for provider contract tests.
	/// </summary>
	public class PlainSynchronizable
		: ISynchronizableWithDelta<float>
	{
		public void Synchronize(
			float delta) { }
	}
}
