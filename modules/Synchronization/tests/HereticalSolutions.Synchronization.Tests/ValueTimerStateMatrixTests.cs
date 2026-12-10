using NUnit.Framework;

using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers the full timer state matrix (plans/synchronization_v2_ARCHITECTURE.md
	/// §3.2): transitions, published events and per-state query semantics, for both
	/// value domains (float and uint).
	/// </summary>
	[TestFixture]
	public class ValueTimerStateMatrixTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		#region From INACTIVE

		[Test]
		public void Inactive_Reset_ZeroesAndStaysInactive()
		{
			var timer = harness.BuildFloatTimer(
				defaultDuration: 3f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Reset();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				3f,
				timer.CurrentDuration);

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Inactive_Start_StartsAndPublishesOnStart()
		{
			var timer = harness.BuildFloatTimer();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Start();

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnStart) },
				events.Log);
		}

		[Test]
		public void Inactive_PauseResumeFinishTick_AreNoOps()
		{
			var timer = harness.BuildFloatTimer(
				defaultDuration: 1f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Pause();

			timer.Resume();

			timer.Finish();

			timer.Synchronize(
				0.5f);

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Inactive_Abort_ZeroesAndPublishesOnAbort()
		{
			var timer = harness.BuildFloatTimer();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			// Ruling 2026-08-02: OnAbort fires from EVERY state.
			Assert.AreEqual(
				new[] { nameof(ITimer.OnAbort) },
				events.Log);
		}

		#endregion

		#region From STARTED

		[Test]
		public void Started_Reset_ZeroesAndGoesInactive()
		{
			var timer = harness.BuildFloatTimer(
				defaultDuration: 5f);

			timer.Start(
				2f);

			timer.Synchronize(
				1f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Reset();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				5f,
				timer.CurrentDuration,
				"Reset must restore the default duration");

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Started_Start_IsFullyIgnored()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Start();

			timer.Start(
				9f);

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				2f,
				timer.CurrentDuration,
				"Start(duration) while STARTED must not change the duration");

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Started_Pause_PausesAndPublishesOnPause()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Pause();

			Assert.AreEqual(
				ETimerState.PAUSED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnPause) },
				events.Log);
		}

		[Test]
		public void Started_Resume_IsNoOp()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Resume();

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Started_Abort_ZeroesGoesInactiveAndPublishesOnAbort()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Synchronize(
				1f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnAbort) },
				events.Log);
		}

		[Test]
		public void Started_Finish_FinishesAndPublishesOnFinish()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Finish();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnFinish) },
				events.Log);
		}

		[Test]
		public void Started_Finish_WithRepeatAndFireFlag_PublishesRepeatedThenFinish()
		{
			var timer = harness.BuildFloatTimer();

			timer.Repeat = true;

			timer.FireRepeatCallbackOnFinish = true;

			timer.Start(
				2f);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Finish();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnFinishRepeated),
					nameof(ITimer.OnFinish)
				},
				events.Log);
		}

		#endregion

		#region From PAUSED

		[Test]
		public void Paused_Tick_PreservesProgress()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Synchronize(
				1f);

			timer.Pause();

			timer.Synchronize(
				1f);

			Assert.AreEqual(
				ETimerState.PAUSED,
				timer.State);

			Assert.AreEqual(
				1f,
				timer.TimeElapsed);
		}

		[Test]
		public void Paused_Start_IsFullyIgnored()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Pause();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Start();

			timer.Start(
				9f);

			Assert.AreEqual(
				ETimerState.PAUSED,
				timer.State);

			Assert.AreEqual(
				2f,
				timer.CurrentDuration);

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Paused_Resume_ResumesAndPublishesOnResume()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Pause();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Resume();

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnResume) },
				events.Log);
		}

		[Test]
		public void Paused_Abort_ZeroesGoesInactiveAndPublishesOnAbort()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Synchronize(
				1f);

			timer.Pause();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnAbort) },
				events.Log);
		}

		[Test]
		public void Paused_Finish_FinishesAndPublishesOnFinish()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				2f);

			timer.Pause();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Finish();

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnFinish) },
				events.Log);
		}

		#endregion

		#region From FINISHED

		[Test]
		public void Finished_Start_RestartsAndPublishesOnStart()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Finish();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Start();

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				new[] { nameof(ITimer.OnStart) },
				events.Log);
		}

		[Test]
		public void Finished_PauseResumeFinishTick_AreNoOps()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Finish();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Pause();

			timer.Resume();

			timer.Finish();

			timer.Synchronize(
				0.5f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				timer.State);

			Assert.IsEmpty(
				events.Log);
		}

		[Test]
		public void Finished_Abort_ZeroesGoesInactiveAndPublishesOnAbort()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				1f);

			timer.Synchronize(
				0.5f);

			timer.Finish();

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			// Ruling 2026-08-02: OnAbort fires from EVERY state, incl. FINISHED.
			Assert.AreEqual(
				new[] { nameof(ITimer.OnAbort) },
				events.Log);
		}

		#endregion

		#region Query semantics per state

		[Test]
		public void Queries_Inactive_ReturnZero()
		{
			var timer = harness.BuildFloatTimer(
				defaultDuration: 2f);

			Assert.AreEqual(
				0f,
				timer.ProgressNormal);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.AreEqual(
				0f,
				timer.Countdown);
		}

		[Test]
		public void Queries_StartedPausedFinished_ReflectProgress()
		{
			var timer = harness.BuildFloatTimer();

			timer.Start(
				4f);

			timer.Synchronize(
				1f);

			Assert.AreEqual(
				0.25f,
				timer.ProgressNormal,
				0.0001f);

			Assert.AreEqual(
				1f,
				timer.TimeElapsed);

			Assert.AreEqual(
				3f,
				timer.Countdown);

			timer.Pause();

			Assert.AreEqual(
				0.25f,
				timer.ProgressNormal,
				0.0001f);

			Assert.AreEqual(
				1f,
				timer.TimeElapsed);

			Assert.AreEqual(
				3f,
				timer.Countdown);

			timer.Resume();

			timer.Finish();

			// Finished prematurely: progress so far is still queryable (V1 parity).
			Assert.AreEqual(
				0.25f,
				timer.ProgressNormal,
				0.0001f);

			Assert.AreEqual(
				1f,
				timer.TimeElapsed);

			Assert.AreEqual(
				3f,
				timer.Countdown);
		}

		[Test]
		public void TickTimer_SameMatrix_TickDomain()
		{
			var timer = harness.BuildTickTimer(
				defaultDuration: 5u);

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			// INACTIVE no-ops.
			timer.Pause();

			timer.Resume();

			timer.Finish();

			timer.Synchronize();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			timer.Start();

			Assert.AreEqual(
				ETimerState.STARTED,
				timer.State);

			timer.Pause();

			timer.Synchronize();

			Assert.AreEqual(
				0u,
				timer.TimeElapsed);

			timer.Resume();

			timer.Synchronize();

			timer.Synchronize();

			Assert.AreEqual(
				2u,
				timer.TicksElapsed);

			Assert.AreEqual(
				3u,
				timer.Countdown);

			Assert.AreEqual(
				0.4f,
				timer.ProgressNormal,
				0.0001f);

			timer.Finish();

			timer.Abort();

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				new[]
				{
					nameof(ITimer.OnStart),
					nameof(ITimer.OnPause),
					nameof(ITimer.OnResume),
					nameof(ITimer.OnFinish),
					nameof(ITimer.OnAbort)
				},
				events.Log);
		}

		#endregion
	}
}
