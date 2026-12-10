using NUnit.Framework;

using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers <see cref="TickTimer"/> advance semantics in the uint tick domain.
	/// </summary>
	[TestFixture]
	public class TickTimerTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void Synchronize_AdvancesByOneTick()
		{
			var timer = harness.BuildTickTimer(
				defaultDuration: 10u);

			timer.Start();

			timer.Synchronize();

			timer.Synchronize();

			Assert.AreEqual(
				2u,
				timer.TicksElapsed);
		}

		[Test]
		public void Advance_FinishesExactlyAtDuration()
		{
			var timer = harness.BuildTickTimer();

			timer.Start(
				5u);

			for (int i = 0; i < 4; i++)
			{
				timer.Synchronize();
			}

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				1u,
				timer.Countdown);

			Assert.AreEqual(
				0.8f,
				timer.ProgressNormal,
				0.0001f);

			timer.Synchronize();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);
		}

		[Test]
		public void Repeat_WithCarryover_EmitsPerDurationAndKeepsRemainder()
		{
			var timer = harness.BuildTickTimer();

			timer.Repeat = true;

			timer.Start(
				2u);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			for (int i = 0; i < 5; i++)
			{
				timer.Synchronize();
			}

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated),
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnStartRepeated)
				},
				events.Log,
				"5 ticks over duration 2 must cycle exactly twice (ticks 2 and 4)");

			Assert.AreEqual(
				1u,
				timer.TicksElapsed);
		}

		[Test]
		public void Accumulate_NeverFinishesAndProgressStaysZero()
		{
			var timer = harness.BuildTickTimer();

			timer.Accumulate = true;

			timer.Start(
				1u);

			for (int i = 0; i < 5; i++)
			{
				timer.Synchronize();
			}

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				5u,
				timer.TicksElapsed);

			Assert.AreEqual(
				0f,
				timer.ProgressNormal);
		}

		[Test]
		public void ZeroDuration_Repeat_EmitsExactlyOneCyclePerAdvance()
		{
			var timer = harness.BuildTickTimer();

			timer.Repeat = true;

			timer.Start(
				0u);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			// Must terminate (guard against the unbounded carryover loop — V1's
			// tick timer could hang here).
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
		public void ZeroDuration_NonRepeat_FinishesOnFirstAdvance()
		{
			var timer = harness.BuildTickTimer();

			timer.Start(
				0u);

			timer.Synchronize();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);
		}
	}
}
