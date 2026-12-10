using System;
using System.Linq;

using HereticalSolutions.Delegates;
using HereticalSolutions.Synchronization;
using HereticalSolutions.Synchronization.Time.Timers;

using NUnit.Framework;

namespace HereticalSolutions.Synchronization.Tests
{
	[TestFixture]
	public class SynchronizationContractTests
	{
		[Test]
		public void ETimerState_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)ETimerState.INACTIVE);
			Assert.AreEqual(1, (int)ETimerState.STARTED);
			Assert.AreEqual(2, (int)ETimerState.PAUSED);
			Assert.AreEqual(3, (int)ETimerState.FINISHED);
		}

		[Test]
		public void RootContracts_AreInterfacesInTheRootContractAssembly()
		{
			var contracts = new[]
			{
				typeof(ISynchronizable),
				typeof(ISynchronizableWithDelta<float>),
				typeof(ISynchronizationProvider),
				typeof(ISynchronizationWithDeltaProvider<float>),
				typeof(ISynchronizationSubscriber)
			};

			foreach (var contract in contracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(
					"HereticalSolutions.Synchronization.Interfaces",
					contract.Assembly.GetName().Name,
					contract.FullName);
			}
		}

		[Test]
		public void TimerContracts_AreInterfacesOrEnumInTheTimerContractAssembly()
		{
			var contracts = new[]
			{
				typeof(ITimer),
				typeof(IValueTimer<float>),
				typeof(IFloatTimer),
				typeof(ITickTimer),
				typeof(IWallClockTimer),
				typeof(ITimerValueMath<float>),
				typeof(IDateTimeProvider)
			};

			foreach (var contract in contracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(
					"HereticalSolutions.Synchronization.Time.Timers.Interfaces",
					contract.Assembly.GetName().Name,
					contract.FullName);
			}

			Assert.IsTrue(typeof(ETimerState).IsEnum);
			Assert.AreEqual(
				"HereticalSolutions.Synchronization.Time.Timers.Interfaces",
				typeof(ETimerState).Assembly.GetName().Name);
		}

		[Test]
		public void SynchronizationSubscriber_RetargetsToAcceptedV2Subscription()
		{
			var property = typeof(ISynchronizationSubscriber).GetProperty("SynchronizationSubscription");

			Assert.IsNotNull(property);
			Assert.AreEqual(typeof(ISubscription), property.PropertyType);
			Assert.AreEqual("HereticalSolutions.Delegates", typeof(ISubscription).Namespace);
		}

		[Test]
		public void SynchronizableContracts_ExposeSynchronizePulses()
		{
			var synchronize = typeof(ISynchronizable).GetMethod("Synchronize");
			Assert.IsNotNull(synchronize);
			Assert.AreEqual(typeof(void), synchronize.ReturnType);
			Assert.AreEqual(0, synchronize.GetParameters().Length);

			var deltaSynchronize = typeof(ISynchronizableWithDelta<float>).GetMethod("Synchronize");
			Assert.IsNotNull(deltaSynchronize);
			Assert.AreEqual(typeof(void), deltaSynchronize.ReturnType);
			Assert.AreEqual(1, deltaSynchronize.GetParameters().Length);
			Assert.AreEqual(typeof(float), deltaSynchronize.GetParameters()[0].ParameterType);
		}

		[Test]
		public void ProviderContracts_ExposeSubscribeUnsubscribeAndClear()
		{
			var provider = typeof(ISynchronizationProvider);
			Assert.AreEqual(typeof(void), provider.GetMethod("Subscribe").ReturnType);
			Assert.AreEqual(typeof(ISynchronizable), provider.GetMethod("Subscribe").GetParameters()[0].ParameterType);
			Assert.AreEqual(typeof(void), provider.GetMethod("Unsubscribe").ReturnType);
			Assert.AreEqual(typeof(void), provider.GetMethod("UnsubscribeAll").ReturnType);
			Assert.AreEqual(0, provider.GetMethod("UnsubscribeAll").GetParameters().Length);

			var deltaProvider = typeof(ISynchronizationWithDeltaProvider<float>);
			Assert.AreEqual(
				typeof(ISynchronizableWithDelta<float>),
				deltaProvider.GetMethod("Subscribe").GetParameters()[0].ParameterType);
			Assert.AreEqual(typeof(void), deltaProvider.GetMethod("UnsubscribeAll").ReturnType);
		}

		[Test]
		public void TimerContracts_RetargetOnEventsToAcceptedV2Subscribable()
		{
			var eventNames = new[]
			{
				"OnStart",
				"OnStartRepeated",
				"OnPause",
				"OnResume",
				"OnFinish",
				"OnFinishRepeated",
				"OnAbort"
			};

			foreach (var name in eventNames)
			{
				var property = typeof(ITimer).GetProperty(name);
				Assert.IsNotNull(property, name);
				Assert.AreEqual(typeof(ISubscribableSingleArg<ITimer>), property.PropertyType, name);
			}
		}

		[Test]
		public void TimerDerivations_MatchTheSourceHierarchy()
		{
			Assert.AreEqual(0, typeof(ITimer).GetInterfaces().Length);

			var valueTimer = typeof(IValueTimer<float>).GetInterfaces();
			Assert.IsTrue(valueTimer.Contains(typeof(ITimer)));

			var floatTimer = typeof(IFloatTimer).GetInterfaces();
			Assert.IsTrue(floatTimer.Contains(typeof(IValueTimer<float>)));
			Assert.IsTrue(floatTimer.Contains(typeof(ISynchronizableWithDelta<float>)));
			Assert.IsTrue(floatTimer.Contains(typeof(ISynchronizationSubscriber)));
			Assert.IsTrue(floatTimer.Contains(typeof(ITimer)));

			var tickTimer = typeof(ITickTimer).GetInterfaces();
			Assert.IsTrue(tickTimer.Contains(typeof(IValueTimer<uint>)));
			Assert.IsTrue(tickTimer.Contains(typeof(ISynchronizable)));
			Assert.IsTrue(tickTimer.Contains(typeof(ISynchronizationSubscriber)));
			Assert.IsNotNull(typeof(ITickTimer).GetProperty("TicksElapsed"));
			Assert.AreEqual(typeof(uint), typeof(ITickTimer).GetProperty("TicksElapsed").PropertyType);

			var wallClockTimer = typeof(IWallClockTimer).GetInterfaces();
			Assert.IsTrue(wallClockTimer.Contains(typeof(ITimer)));
			Assert.IsTrue(wallClockTimer.Contains(typeof(ISynchronizable)));
			Assert.IsTrue(wallClockTimer.Contains(typeof(ISynchronizationSubscriber)));
		}

		[Test]
		public void RootContracts_AreImplementable()
		{
			ISynchronizable simple = new SynchronizableStub();
			simple.Synchronize();

			var withDelta = new SynchronizableWithDeltaStub();
			((ISynchronizableWithDelta<float>)withDelta).Synchronize(2.5f);

			Assert.AreEqual(1, ((SynchronizableStub)simple).Ticks);
			Assert.AreEqual(2.5f, withDelta.Total);

			ISynchronizationProvider provider = new PlainProviderStub();
			provider.Subscribe(simple);
			Assert.AreEqual(1, ((PlainProviderStub)provider).Count);
			provider.Unsubscribe(simple);
			Assert.AreEqual(0, ((PlainProviderStub)provider).Count);

			ISynchronizationWithDeltaProvider<float> deltaProvider = new DeltaProviderStub();
			deltaProvider.Subscribe(withDelta);
			Assert.AreEqual(1, ((DeltaProviderStub)deltaProvider).Count);
			deltaProvider.UnsubscribeAll();
			Assert.AreEqual(0, ((DeltaProviderStub)deltaProvider).Count);

			ISynchronizationSubscriber subscriber = new SubscriberStub();
			Assert.IsNotNull(subscriber.SynchronizationSubscription);
		}

		[Test]
		public void TimerContracts_AreImplementable()
		{
			IFloatTimer floatTimer = new FloatTimerStub();
			floatTimer.Start(5f);
			floatTimer.Synchronize(2f);

			Assert.AreEqual(ETimerState.STARTED, floatTimer.State);
			Assert.AreEqual(2f, floatTimer.TimeElapsed);
			Assert.AreEqual(5f, floatTimer.CurrentDuration);
			Assert.IsNotNull(floatTimer.SynchronizationSubscription);

			floatTimer.Pause();
			Assert.AreEqual(ETimerState.PAUSED, floatTimer.State);

			floatTimer.Resume(4f);
			Assert.AreEqual(ETimerState.STARTED, floatTimer.State);

			floatTimer.Abort();
			Assert.AreEqual(ETimerState.INACTIVE, floatTimer.State);

			ITickTimer tickTimer = new TickTimerStub();
			tickTimer.Start(3u);
			((ISynchronizable)tickTimer).Synchronize();

			Assert.AreEqual(ETimerState.STARTED, tickTimer.State);
			Assert.AreEqual(1u, tickTimer.TimeElapsed);
			Assert.AreEqual(1u, tickTimer.TicksElapsed);

			IWallClockTimer wallClockTimer = new WallClockTimerStub();
			wallClockTimer.Start(TimeSpan.FromSeconds(5));

			Assert.AreEqual(ETimerState.STARTED, wallClockTimer.State);
			Assert.AreEqual(TimeSpan.FromSeconds(5), wallClockTimer.CurrentDuration);
		}

		[Test]
		public void ContractNamespaces_AreNormalizedWithoutGenerationSuffix()
		{
			Assert.AreEqual("HereticalSolutions.Synchronization", typeof(ISynchronizable).Namespace);
			Assert.AreEqual(
				"HereticalSolutions.Synchronization.Time.Timers",
				typeof(ITimer).Namespace);

			Assert.AreEqual(
				"HereticalSolutions.Synchronization.Interfaces",
				typeof(ISynchronizable).Assembly.GetName().Name);
			Assert.AreEqual(
				"HereticalSolutions.Synchronization.Time.Timers.Interfaces",
				typeof(ITimer).Assembly.GetName().Name);
		}

		private sealed class SynchronizableStub : ISynchronizable
		{
			public int Ticks;

			public void Synchronize() => Ticks++;
		}

		private sealed class SynchronizableWithDeltaStub : ISynchronizableWithDelta<float>
		{
			public float Total;

			public void Synchronize(float delta) => Total += delta;
		}

		private sealed class PlainProviderStub : ISynchronizationProvider
		{
			private readonly System.Collections.Generic.List<ISynchronizable> items = new System.Collections.Generic.List<ISynchronizable>();

			public int Count => items.Count;

			public void Subscribe(ISynchronizable synchronizable) => items.Add(synchronizable);

			public void Unsubscribe(ISynchronizable synchronizable) => items.Remove(synchronizable);

			public void UnsubscribeAll() => items.Clear();
		}

		private sealed class DeltaProviderStub : ISynchronizationWithDeltaProvider<float>
		{
			private readonly System.Collections.Generic.List<ISynchronizableWithDelta<float>> items = new System.Collections.Generic.List<ISynchronizableWithDelta<float>>();

			public int Count => items.Count;

			public void Subscribe(ISynchronizableWithDelta<float> synchronizable) => items.Add(synchronizable);

			public void Unsubscribe(ISynchronizableWithDelta<float> synchronizable) => items.Remove(synchronizable);

			public void UnsubscribeAll() => items.Clear();
		}

		private sealed class SubscriberStub : ISynchronizationSubscriber
		{
			private readonly ISubscription subscription = new SubscriptionStub();

			public ISubscription SynchronizationSubscription => subscription;
		}

		private sealed class FloatTimerStub : IFloatTimer
		{
			public string ID => "float";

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

			public ISubscribableSingleArg<ITimer> OnFinish => null;

			public ISubscribableSingleArg<ITimer> OnFinishRepeated => null;

			public ISubscribableSingleArg<ITimer> OnAbort => null;

			public ISubscription SynchronizationSubscription => new SubscriptionStub();

			public void Reset() { TimeElapsed = 0f; CurrentDuration = 0f; State = ETimerState.INACTIVE; }

			public void Reset(float duration) { TimeElapsed = 0f; CurrentDuration = duration; State = ETimerState.INACTIVE; }

			public void Start() => State = ETimerState.STARTED;

			public void Start(float duration) { CurrentDuration = duration; TimeElapsed = 0f; State = ETimerState.STARTED; }

			public void Pause() => State = ETimerState.PAUSED;

			public void Resume() => State = ETimerState.STARTED;

			public void Resume(float duration) { if (State == ETimerState.PAUSED) { CurrentDuration = duration; State = ETimerState.STARTED; } }

			public void Abort() { TimeElapsed = 0f; State = ETimerState.INACTIVE; }

			public void Finish() => State = ETimerState.FINISHED;

			public void Synchronize(float delta) => TimeElapsed += delta;
		}

		private sealed class TickTimerStub : ITickTimer
		{
			public string ID => "tick";

			public ETimerState State { get; private set; } = ETimerState.INACTIVE;

			public float ProgressNormal => 0f;

			public bool Accumulate { get; set; }

			public bool Repeat { get; set; }

			public bool FlushTimeElapsedOnRepeat { get; set; }

			public bool FireRepeatCallbackOnFinish { get; set; }

			public uint TimeElapsed { get; private set; }

			public uint TicksElapsed => TimeElapsed;

			public uint Countdown => 0u;

			public uint CurrentDuration { get; private set; }

			public uint DefaultDuration => 0u;

			public ISubscribableSingleArg<ITimer> OnStart => null;

			public ISubscribableSingleArg<ITimer> OnStartRepeated => null;

			public ISubscribableSingleArg<ITimer> OnPause => null;

			public ISubscribableSingleArg<ITimer> OnResume => null;

			public ISubscribableSingleArg<ITimer> OnFinish => null;

			public ISubscribableSingleArg<ITimer> OnFinishRepeated => null;

			public ISubscribableSingleArg<ITimer> OnAbort => null;

			public ISubscription SynchronizationSubscription => new SubscriptionStub();

			public void Reset() { TimeElapsed = 0u; CurrentDuration = 0u; State = ETimerState.INACTIVE; }

			public void Reset(uint duration) { TimeElapsed = 0u; CurrentDuration = duration; State = ETimerState.INACTIVE; }

			public void Start() => State = ETimerState.STARTED;

			public void Start(uint duration) { CurrentDuration = duration; TimeElapsed = 0u; State = ETimerState.STARTED; }

			public void Pause() => State = ETimerState.PAUSED;

			public void Resume() => State = ETimerState.STARTED;

			public void Resume(uint duration) { if (State == ETimerState.PAUSED) { CurrentDuration = duration; State = ETimerState.STARTED; } }

			public void Abort() { TimeElapsed = 0u; State = ETimerState.INACTIVE; }

			public void Finish() => State = ETimerState.FINISHED;

			public void Synchronize() => TimeElapsed++;
		}

		private sealed class WallClockTimerStub : IWallClockTimer
		{
			public string ID => "wallclock";

			public ETimerState State { get; private set; } = ETimerState.INACTIVE;

			public float ProgressNormal => 0f;

			public bool Accumulate { get; set; }

			public bool Repeat { get; set; }

			public bool FlushTimeElapsedOnRepeat { get; set; }

			public bool FireRepeatCallbackOnFinish { get; set; }

			public DateTime StartTimeUtc { get; private set; }

			public DateTime EstimatedFinishTimeUtc { get; private set; }

			public TimeSpan TimeElapsed { get; private set; }

			public TimeSpan Countdown => CurrentDuration - TimeElapsed;

			public TimeSpan CurrentDuration { get; private set; }

			public TimeSpan DefaultDuration => TimeSpan.Zero;

			public ISubscribableSingleArg<ITimer> OnStart => null;

			public ISubscribableSingleArg<ITimer> OnStartRepeated => null;

			public ISubscribableSingleArg<ITimer> OnPause => null;

			public ISubscribableSingleArg<ITimer> OnResume => null;

			public ISubscribableSingleArg<ITimer> OnFinish => null;

			public ISubscribableSingleArg<ITimer> OnFinishRepeated => null;

			public ISubscribableSingleArg<ITimer> OnAbort => null;

			public ISubscription SynchronizationSubscription => new SubscriptionStub();

			public void Reset() { TimeElapsed = TimeSpan.Zero; CurrentDuration = TimeSpan.Zero; State = ETimerState.INACTIVE; }

			public void Reset(TimeSpan duration) { TimeElapsed = TimeSpan.Zero; CurrentDuration = duration; State = ETimerState.INACTIVE; }

			public void Start() => State = ETimerState.STARTED;

			public void Start(TimeSpan duration) { StartTimeUtc = DateTime.UtcNow; EstimatedFinishTimeUtc = StartTimeUtc + duration; CurrentDuration = duration; State = ETimerState.STARTED; }

			public void Pause() => State = ETimerState.PAUSED;

			public void Resume() => State = ETimerState.STARTED;

			public void Abort() { TimeElapsed = TimeSpan.Zero; State = ETimerState.INACTIVE; }

			public void Finish() => State = ETimerState.FINISHED;

			public void Synchronize() { }
		}

		private sealed class SubscriptionStub : ISubscription
		{
			public bool Active => true;

			public bool Unsubscribe() => true;

			public void Cleanup() { }

			public void Dispose() { }
		}
	}
}
