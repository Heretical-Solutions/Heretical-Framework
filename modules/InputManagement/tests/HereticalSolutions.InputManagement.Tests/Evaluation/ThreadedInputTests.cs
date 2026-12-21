using System.Collections.Generic;
using System.Threading;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Threaded polling: a backend marked SupportsThreadedPolling is pumped
	/// on the input thread, and its events still drive actions on the main
	/// thread via the thread-safe queue.
	/// </summary>
	public class ThreadedInputTests
	{
		private const float DT = 1f / 60f;

		[Test]
		public void ThreadedBackend_FeedsActions_ThreadSafely()
		{
			var manager = new InputManager();

			var backend = new FakeInputBackend();

			backend.SupportsThreadedPolling = true;

			backend.Initialize();

			var keyboard = backend.AddDevice(
				"kbd",
				"Keyboard",
				EDeviceClass.Keyboard,
				("Space", EInputValueKind.Button));

			manager.RegisterBackend(backend);

			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("jump", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("Space", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			var events = new List<ActionEvent>();

			manager.Subscribe(e =>
			{
				lock (events)
				{
					events.Add(e);
				}
			});

			// Enable the input thread.

			manager.SetInputThreading(true, pollRateHz: 500);

			Assert.IsTrue(manager.IsInputThreadRunning);

			// The fake backend's PollEvents is a no-op (events are pushed
			// imperatively), so simulate a threaded producer by pushing events
			// from a worker thread while the main thread drains.

			var producer = new Thread(() =>
			{
				for (int i = 0; i < 20; i++)
				{
					backend.PushEvent(
						keyboard,
						"Space",
						InputValue.FromButton(i % 2 == 0));

					Thread.Sleep(2);
				}
			});

			producer.Start();

			// Main thread: pump Update while the producer runs.

			for (int i = 0; i < 60
				&& producer.IsAlive; i++)
			{
				backend.AdvanceFrame(DT);

				manager.Update(DT);

				Thread.Sleep(1);
			}

			producer.Join(1000);

			// A few more frames to drain any stragglers.

			for (int i = 0; i < 5; i++)
			{
				backend.AdvanceFrame(DT);

				manager.Update(DT);
			}

			manager.SetInputThreading(false);

			Assert.IsFalse(manager.IsInputThreadRunning);

			// We should have seen at least one Started (press) event without
			// any torn state or exceptions.

			int startedCount = 0;

			lock (events)
			{
				foreach (var e in events)
				{
					if (e.Phase == EActionPhase.Started)
					{
						startedCount++;
					}
				}
			}

			Assert.Greater(
				startedCount,
				0,
				"No Started events from threaded producer");

			manager.Dispose();

			backend.Dispose();
		}

		[Test]
		public void SetInputThreading_TogglesCleanly()
		{
			var manager = new InputManager();

			Assert.IsFalse(manager.IsInputThreadRunning);

			manager.SetInputThreading(true);

			Assert.IsTrue(manager.IsInputThreadRunning);

			manager.SetInputThreading(false);

			Assert.IsFalse(manager.IsInputThreadRunning);

			// Idempotent.

			manager.SetInputThreading(false);

			manager.Dispose();
		}
	}
}
