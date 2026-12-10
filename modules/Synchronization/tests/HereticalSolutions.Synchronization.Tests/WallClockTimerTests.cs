using System;

using NUnit.Framework;

using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers <see cref="WallClockTimer"/>: UTC semantics, V1 regression cases
	/// (accumulate first-tick, finish-preserves-estimate), pause/resume rebase,
	/// repeat flush/carry, zero-duration guards and DTO round-trip — all against a
	/// deterministic <see cref="FakeDateTimeProvider"/>.
	/// </summary>
	[TestFixture]
	public class WallClockTimerTests
	{
		private TimerTestHarness harness;

		private FakeDateTimeProvider time;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();

			time = new FakeDateTimeProvider();
		}

		[Test]
		public void Start_SetsTimestampsFromProvider()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			Assert.AreEqual(
				FakeDateTimeProvider.T0,
				timer.StartTimeUtc);

			Assert.AreEqual(
				FakeDateTimeProvider.T0 + TimeSpan.FromSeconds(10),
				timer.EstimatedFinishTimeUtc);
		}

		[Test]
		public void Accumulate_FirstTick_IsNeverNegative()
		{
			// V1 regression: the first accumulate tick after start added
			// (-CurrentDuration) to the saved progress.
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Accumulate = true;

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(5));

			timer.Synchronize();

			Assert.AreEqual(
				TimeSpan.FromSeconds(5),
				timer.TimeElapsed,
				"First accumulate tick must accumulate exactly the elapsed wall time");

			time.Advance(
				TimeSpan.FromSeconds(3));

			timer.Synchronize();

			Assert.AreEqual(
				TimeSpan.FromSeconds(8),
				timer.TimeElapsed);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State,
				"Accumulate mode never finishes by itself");
		}

		[Test]
		public void Accumulate_LiveReadBetweenTicks_IncludesTimeSinceLastTick()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Accumulate = true;

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(5));

			timer.Synchronize();

			time.Advance(
				TimeSpan.FromSeconds(2));

			Assert.AreEqual(
				TimeSpan.FromSeconds(7),
				timer.TimeElapsed,
				"Live read = accumulated total + time since last tick");
		}

		[Test]
		public void Finish_ByOvertime_PreservesEstimatedFinishTime()
		{
			// V1 regression: Finish() overwrote EstimatedFinishTime with Now.
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(11));

			timer.Synchronize();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				FakeDateTimeProvider.T0 + TimeSpan.FromSeconds(10),
				timer.EstimatedFinishTimeUtc);

			Assert.AreEqual(
				TimeSpan.FromSeconds(10),
				timer.TimeElapsed,
				"Elapsed is clamped at the estimate after finish");
		}

		[Test]
		public void Finish_Manual_PreservesTimestamps()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(4));

			timer.Finish();

			Assert.AreEqual(
				FakeDateTimeProvider.T0,
				timer.StartTimeUtc);

			Assert.AreEqual(
				FakeDateTimeProvider.T0 + TimeSpan.FromSeconds(10),
				timer.EstimatedFinishTimeUtc);

			Assert.AreEqual(
				TimeSpan.FromSeconds(4),
				timer.TimeElapsed,
				"Elapsed reflects the actual finish moment");
		}

		[Test]
		public void PauseResume_RebasesProgress()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(3));

			timer.Pause();

			Assert.AreEqual(
				TimeSpan.FromSeconds(3),
				timer.TimeElapsed);

			time.Advance(
				TimeSpan.FromSeconds(100));

			Assert.AreEqual(
				TimeSpan.FromSeconds(3),
				timer.TimeElapsed,
				"Paused progress is frozen");

			timer.Resume();

			time.Advance(
				TimeSpan.FromSeconds(1));

			Assert.AreEqual(
				TimeSpan.FromSeconds(4),
				timer.TimeElapsed);

			Assert.AreEqual(
				TimeSpan.FromSeconds(6),
				timer.Countdown);

			Assert.AreEqual(
				0.4f,
				timer.ProgressNormal,
				0.0001f);
		}

		[Test]
		public void Repeat_WithCarryover_PreservesOvershoot()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Repeat = true;

			timer.Start();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			time.Advance(
				TimeSpan.FromSeconds(25));

			timer.Synchronize();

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
				FakeDateTimeProvider.T0 + TimeSpan.FromSeconds(30),
				timer.EstimatedFinishTimeUtc,
				"Carryover rebases from the estimate, not from now");

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);
		}

		[Test]
		public void Repeat_WithFlush_DiscardsOvershoot()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Repeat = true;

			timer.FlushTimeElapsedOnRepeat = true;

			timer.Start();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			time.Advance(
				TimeSpan.FromSeconds(25));

			timer.Synchronize();

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated)
				},
				events.Log);

			Assert.AreEqual(
				time.UtcNow + TimeSpan.FromSeconds(10),
				timer.EstimatedFinishTimeUtc,
				"Flush rebases from now");
		}

		[Test]
		public void ZeroDuration_NonRepeat_FinishesOnFirstSync()
		{
			var timer = harness.BuildWallClockTimer(
				time);

			timer.Start(
				TimeSpan.Zero);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			time.Advance(
				TimeSpan.FromSeconds(1));

			timer.Synchronize();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnFinish) },
				events.Log);
		}

		[Test]
		public void ZeroDuration_Repeat_EmitsExactlyOneCyclePerSync()
		{
			var timer = harness.BuildWallClockTimer(
				time);

			timer.Repeat = true;

			timer.Start(
				TimeSpan.Zero);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			time.Advance(
				TimeSpan.FromSeconds(1));

			// Must terminate (guard against the unbounded carryover loop).
			timer.Synchronize();

			timer.Synchronize();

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
		public void Abort_FromFinished_PublishesOnAbort()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(11));

			timer.Synchronize();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				TimeSpan.Zero,
				timer.TimeElapsed);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnAbort) },
				events.Log);
		}

		[Test]
		public void DTO_CaptureRestore_RoundTripsState()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10),
				id: "persistent");

			timer.Repeat = true;

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(4));

			timer.Pause();

			var dto = timer.CaptureState();

			Assert.AreEqual(
				"persistent",
				dto.ID);

			Assert.AreEqual(
				ETimerState.PAUSED,
				dto.State);

			Assert.AreEqual(
				FakeDateTimeProvider.T0.Ticks,
				dto.StartTimeUtcTicks);

			Assert.AreEqual(
				TimeSpan.FromSeconds(4).Ticks,
				dto.SavedProgressTicks);

			Assert.AreEqual(
				TimeSpan.FromSeconds(10).Ticks,
				dto.CurrentDurationTicks);

			var restored = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			restored.RestoreState(
				dto);

			Assert.AreEqual(
				ETimerState.PAUSED,
				restored.State);

			Assert.AreEqual(
				TimeSpan.FromSeconds(4),
				restored.TimeElapsed);

			Assert.IsTrue(
				restored.Repeat);

			restored.Repeat = false;

			restored.Resume();

			// Simulates the app being closed for a day, then reopened: the timer
			// finishes on the next synchronization.
			time.Advance(
				TimeSpan.FromDays(1));

			restored.Synchronize();

			Assert.AreEqual(
				ETimerState.FINISHED,
				restored.State);
		}

		[Test]
		public void Countdown_NeverNegative()
		{
			var timer = harness.BuildWallClockTimer(
				time,
				TimeSpan.FromSeconds(10));

			timer.Start();

			time.Advance(
				TimeSpan.FromSeconds(3));

			Assert.AreEqual(
				TimeSpan.FromSeconds(7),
				timer.Countdown);

			time.Advance(
				TimeSpan.FromSeconds(30));

			Assert.AreEqual(
				TimeSpan.Zero,
				timer.Countdown);
		}
	}
}
