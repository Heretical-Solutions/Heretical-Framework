using System;

using NUnit.Framework;

using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers <see cref="TimerManager"/>: attach on start, detach on finish AND abort
	/// (V1 leak fix), reset-for-reuse, handle validity, and foreign/stale handle
	/// rejection.
	/// </summary>
	[TestFixture]
	public class TimerManagerTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void AllocateStart_AttachesTimerToUpdater()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			handle.Timer.Start(
				1f);

			Assert.IsTrue(
				((TimerHandle)handle).Attached);

			manager.TimeUpdater.Synchronize(
				0.5f);

			Assert.AreEqual(
				0.5f,
				handle.Timer.TimeElapsed,
				0.0001f);
		}

		[Test]
		public void Finish_DetachesTimerFromUpdater()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			handle.Timer.Start(
				1f);

			manager.TimeUpdater.Synchronize(
				1f);

			Assert.AreEqual(
				ETimerState.FINISHED,
				handle.Timer.State);

			Assert.IsFalse(
				((TimerHandle)handle).Attached,
				"Finished timers must be detached from the updater");
		}

		[Test]
		public void Abort_DetachesTimerFromUpdater()
		{
			// V1 regression: abort left the timer subscribed (leak).
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			handle.Timer.Start(
				1f);

			Assert.IsTrue(
				((TimerHandle)handle).Attached);

			handle.Timer.Abort();

			Assert.IsFalse(
				((TimerHandle)handle).Attached,
				"Aborted timers must be detached from the updater");
		}

		[Test]
		public void Restart_AfterFinish_Reattaches()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			handle.Timer.Start(
				1f);

			manager.TimeUpdater.Synchronize(
				1f);

			Assert.IsFalse(
				((TimerHandle)handle).Attached);

			// OnStart publishes again → the handle re-attaches the timer.
			handle.Timer.Start(
				1f);

			Assert.IsTrue(
				((TimerHandle)handle).Attached);

			manager.TimeUpdater.Synchronize(
				0.5f);

			Assert.AreEqual(
				0.5f,
				handle.Timer.TimeElapsed,
				0.0001f);
		}

		[Test]
		public void Free_ResetsTimerAndInvalidatesHandle()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			var timer = handle.Timer;

			timer.Repeat = true;

			var events = new TimerEventLog(
				timer,
				harness.SubscriptionFactory);

			timer.Start(
				1f);

			manager.TimeUpdater.Synchronize(
				0.5f);

			manager.FreeTimer(
				handle);

			Assert.IsFalse(
				handle.IsValid);

			Assert.AreEqual(
				ETimerState.INACTIVE,
				timer.State);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed);

			Assert.IsFalse(
				timer.Repeat,
				"Flags must be reset to defaults");

			Assert.IsTrue(
				timer.FireRepeatCallbackOnFinish,
				"FireRepeatCallbackOnFinish default is true");

			events.Clear();

			timer.Abort();

			Assert.IsEmpty(
				events.Log,
				"Freeing must strip all external event subscriptions");
		}

		[Test]
		public void Free_WhileRunning_DetachesBeforeReset()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			var timer = handle.Timer;

			timer.Start(
				10f);

			manager.TimeUpdater.Synchronize(
				1f);

			manager.FreeTimer(
				handle);

			manager.TimeUpdater.Synchronize(
				1f);

			Assert.AreEqual(
				0f,
				timer.TimeElapsed,
				"A freed timer is detached and reset — it must not advance");
		}

		[Test]
		public void Reuse_ReturnedTimerWorksAgain()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle1 = manager.AllocateTimer();

			var timer = handle1.Timer;

			handle1.Timer.Start(
				1f);

			manager.FreeTimer(
				handle1);

			var handle2 = manager.AllocateTimer();

			Assert.AreSame(
				timer,
				handle2.Timer,
				"The freed timer should be reused from the pool");

			handle2.Timer.Start(
				2f);

			manager.TimeUpdater.Synchronize(
				1f);

			Assert.AreEqual(
				1f,
				handle2.Timer.TimeElapsed,
				0.0001f);
		}

		[Test]
		public void FreeTimer_ForeignHandle_Throws()
		{
			var managerA = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager A");

			var managerB = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager B");

			var handle = managerA.AllocateTimer();

			Assert.Throws<ArgumentException>(
				() => managerB.FreeTimer(
					handle));
		}

		[Test]
		public void FreeTimer_StaleHandle_Throws()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handle = manager.AllocateTimer();

			manager.FreeTimer(
				handle);

			Assert.Throws<ArgumentException>(
				() => manager.FreeTimer(
					handle));
		}

		[Test]
		public void FreeTimer_NullHandle_Throws()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			Assert.Throws<ArgumentNullException>(
				() => manager.FreeTimer(
					null));
		}

		[Test]
		public void Pool_GrowsBeyondInitialAllocation()
		{
			var manager = harness.TimerManagerFactory
				.BuildTimerManager(
					"manager");

			var handles = new ITimerHandle[130];

			for (int i = 0; i < handles.Length; i++)
			{
				handles[i] = manager.AllocateTimer();

				handles[i].Timer.Start(
					1f);
			}

			manager.TimeUpdater.Synchronize(
				0.5f);

			for (int i = 0; i < handles.Length; i++)
			{
				Assert.AreEqual(
					0.5f,
					handles[i].Timer.TimeElapsed,
					0.0001f,
					$"Handle {i} (beyond the initial 128) must tick");

				manager.FreeTimer(
					handles[i]);
			}
		}
	}
}
