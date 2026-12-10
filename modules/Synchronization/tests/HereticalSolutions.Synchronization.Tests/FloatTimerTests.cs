using NUnit.Framework;

using HereticalSolutions.Delegates;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers <see cref="FloatTimer"/> advance semantics: finish edge, repeat with
	/// carryover, flush repeat, accumulate mode, duration overloads and the
	/// zero-duration guard.
	/// </summary>
	[TestFixture]
	public class FloatTimerTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void Advance_FinishesExactlyAtDuration()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Synchronize(
				1f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State,
				"Unified finish edge: elapsed >= duration");
		}

		[Test]
		public void Advance_BelowDuration_KeepsRunning()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Synchronize(
				0.9999f);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);
		}

		[Test]
		public void Repeat_WithCarryover_EmitsPerDurationAndKeepsRemainder()
		{
			var timer = harness.BuildFloatTimer();

			timer.Repeat = true;

			timer.Start(
				1f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Synchronize(
				2.5f);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated),
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated)
				},
				events.Log);

			Assert.AreEqual(
				0.5f,
				timer.TimeElapsed,
				0.0001f,
				"2.5 elapsed over 1.0 duration must carry over a 0.5 remainder");
		}

		[Test]
		public void Repeat_WithFlush_DiscardsCarryover()
		{
			var timer = harness.BuildFloatTimer();

			timer.Repeat = true;

			timer.FlushTimeElapsedOnRepeat = true;

			timer.Start(
				1f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Synchronize(
				2.5f);

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated)
				},
				events.Log);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed,
				"Flush must discard the 0.5 remainder");
		}

		[Test]
		public void Accumulate_NeverFinishesAndProgressStaysZero()
		{
			var timer = harness.BuildFloatTimer();

			timer.Accumulate = true;

			timer.Start(
				1f);

			timer.Synchronize(
				5f);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				5f,
				timer.TimeElapsed);

			Assert.AreEqual(
				0f,
				timer.ProgressNormal,
				"Specified semantics: no normalized progress in accumulate mode");
		}

		[Test]
		public void Countdown_AfterOvertimeFinish_IsUnclamped()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Synchronize(
				2f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				-1f,
				timer.Countdown,
				0.0001f,
				"V1 parity: countdown is unclamped between finish edge and readout");
		}

		[Test]
		public void ZeroDuration_NonRepeat_FinishesOnFirstAdvance()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				0f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Synchronize(
				0.5f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnFinish) },
				events.Log);
		}

		[Test]
		public void ZeroDuration_Repeat_EmitsExactlyOneCyclePerAdvance()
		{
			var timer = harness.BuildFloatTimer();

			timer.Repeat = true;

			timer.Start(
				0f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			// Must terminate (guard against the unbounded carryover loop).
			timer.Synchronize(
				0.5f);

			timer.Synchronize(
				0.5f);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated),
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated)
				},
				events.Log);
		}

		[Test]
		public void DurationOverloads_ApplyOnlyWithTheirBaseOperation()
		{
			var timer = harness.BuildFloatTimer(
				defaultDuration: 7f);

			timer.Reset(
				3f);

			Assert.AreEqual(
				3f,
				timer.CurrentDuration);

			timer.Start(
				2f);

			Assert.AreEqual(
				2f,
				timer.CurrentDuration);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			timer.Pause();

			timer.Resume(
				4f);

			Assert.AreEqual(
				4f,
				timer.CurrentDuration);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			// Resume(duration) outside PAUSED is a no-op.
			timer.Resume(
				9f);

			Assert.AreEqual(
				4f,
				timer.CurrentDuration);

			timer.Reset();

			Assert.AreEqual(
				7f,
				timer.CurrentDuration,
				"Reset() must restore the default duration");
		}

		[Test]
		public void Subscription_SubscribedToDeltaSource_ReceivesDeltas()
		{
			// Verifies the subscriber-carries-subscription pattern end to end:
			// the timer's SynchronizationSubscription hooks into any float delta
			// broadcaster (this is how updaters drive timers in production).
			var deltaSource = harness.PublisherFactory
				.BuildBroadcasterSingleArg<float>();

			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			deltaSource.Subscribe(
				(ISubscriptionSingleArg<float>)timer.SynchronizationSubscription);

			deltaSource.Publish(
				0.5f);

			Assert.AreEqual(
				0.5f,
				timer.TimeElapsed,
				0.0001f);

			deltaSource.Publish(
				0.5f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);
		}
	}
}
