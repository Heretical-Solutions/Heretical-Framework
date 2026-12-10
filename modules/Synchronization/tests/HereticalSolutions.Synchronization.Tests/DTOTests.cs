using NUnit.Framework;

using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers DTO capture/restore for float and tick timers.
	/// </summary>
	[TestFixture]
	public class DTOTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void FloatTimer_CaptureRestore_RoundTripsState()
		{
			var source = harness.BuildFloatTimer(
				defaultDuration: 5f,
				id: "round trip");

			source.Accumulate = true;

			source.Repeat = true;

			source.FlushTimeElapsedOnRepeat = true;

			source.FireRepeatCallbackOnFinish = false;

			source.Start(
				4f);

			source.Synchronize(
				1.5f);

			var dto = source.CaptureState();

			Assert.AreEqual(
				"round trip",
				dto.ID);

			Assert.AreEqual(
				ETimerState.STARTED,
				dto.State);

			Assert.AreEqual(
				1.5f,
				dto.CurrentTimeElapsed,
				0.0001f);

			Assert.IsTrue(
				dto.Accumulate);

			Assert.IsTrue(
				dto.Repeat);

			Assert.IsTrue(
				dto.FlushTimeElapsedOnRepeat);

			Assert.IsFalse(
				dto.FireRepeatCallbackOnFinish);

			Assert.AreEqual(
				4f,
				dto.CurrentDuration);

			Assert.AreEqual(
				5f,
				dto.DefaultDuration);

			var target = harness.BuildFloatTimer(
				defaultDuration: 5f);

			var events = new TimerEventLog(
				target,
				harness.SubscriptionFactory);

			target.RestoreState(
				dto);

			Assert.AreEqual(
				"round trip",
				target.ID);

			Assert.AreEqual(
				ETimerState.STARTED,
				target.State);

			Assert.AreEqual(
				1.5f,
				target.TimeElapsed,
				0.0001f);

			Assert.IsTrue(
				target.Accumulate);

			Assert.IsTrue(
				target.Repeat);

			Assert.IsTrue(
				target.FlushTimeElapsedOnRepeat);

			Assert.IsFalse(
				target.FireRepeatCallbackOnFinish);

			Assert.AreEqual(
				4f,
				target.CurrentDuration);

			Assert.IsEmpty(
				events.Log,
				"RestoreState must be silent (no events published)");
		}

		[Test]
		public void TickTimer_CaptureRestore_RoundTripsState()
		{
			var source = harness.BuildTickTimer(
				defaultDuration: 10u,
				id: "tick round trip");

			source.Repeat = true;

			source.Start(
				8u);

			source.Synchronize();

			source.Synchronize();

			var dto = source.CaptureState();

			var target = harness.BuildTickTimer(
				defaultDuration: 10u);

			target.RestoreState(
				dto);

			Assert.AreEqual(
				"tick round trip",
				target.ID);

			Assert.AreEqual(
				ETimerState.STARTED,
				target.State);

			Assert.AreEqual(
				2u,
				target.TicksElapsed);

			Assert.IsTrue(
				target.Repeat);

			Assert.AreEqual(
				8u,
				target.CurrentDuration);

			// The restored timer keeps ticking from the restored progress.
			target.Repeat = false;

			for (int i = 0; i < 6; i++)
			{
				target.Synchronize();
			}

			Assert.AreEqual(
				ETimerState.FINISHED,
				target.State);
		}
	}
}
