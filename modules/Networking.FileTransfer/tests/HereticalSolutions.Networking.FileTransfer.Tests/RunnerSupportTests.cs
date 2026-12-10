using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// Unit tests for the actor support types: <see cref="SpeedMeter"/>
	/// (sliding window, §4.6), <see cref="SnapshotPublisher"/> (throttle +
	/// transition bypass, §4.7) and <see cref="ChunkWindowScheduler"/>
	/// (retry budget/backoff, §4.5).
	/// </summary>
	[TestFixture]
	public class RunnerSupportTests
	{
		// ------------------------------------------------------------
		// SpeedMeter
		// ------------------------------------------------------------

		[Test]
		public void SpeedMeter_ConstantRate_IsAccurate()
		{
			var meter = new SpeedMeter(TimeSpan.FromSeconds(5), slotCount: 20);

			long total = 0;

			for (int i = 0; i < 40; i++)
			{
				total += 100; // 100 bytes per 250 ms tick = 400 B/s

				meter.Tick(total);
			}

			Assert.AreEqual(400, meter.BytesPerSecond);
		}

		[Test]
		public void SpeedMeter_IdleWindow_DecaysToZero()
		{
			var meter = new SpeedMeter(TimeSpan.FromSeconds(1), slotCount: 4);

			for (int i = 0; i < 4; i++)
				meter.Tick(100 * (i + 1));

			Assert.Greater(meter.BytesPerSecond, 0);

			for (int i = 0; i < 4; i++)
				meter.Tick(400); // no new bytes

			Assert.AreEqual(0, meter.BytesPerSecond);
		}

		[Test]
		public void SpeedMeter_Reset_ClearsWindow()
		{
			var meter = new SpeedMeter();

			for (int i = 0; i < 10; i++)
				meter.Tick(1000 * (i + 1));

			meter.Reset();

			Assert.AreEqual(0, meter.BytesPerSecond);

			// After a reset the rate ramps from the fresh window (paused time
			// is excluded — S7: "speed does not decay toward 0 during pauses").
			meter.Tick(250);

			Assert.AreEqual(1000, meter.BytesPerSecond); // 250 B in the first 250 ms slot
		}

		// ------------------------------------------------------------
		// SnapshotPublisher
		// ------------------------------------------------------------

		[Test]
		public void Publisher_TransitionBypassesThrottle_NonTransitionThrottled()
		{
			var now = DateTime.UtcNow;

			var publisher = new SnapshotPublisher(
				TimeSpan.FromMilliseconds(250),
				() => now);

			var raised = new List<TransferSnapshot>();

			publisher.SnapshotChanged += s => raised.Add(s);

			publisher.Publish(Snapshot(1), isTransition: false); // first: raised

			publisher.Publish(Snapshot(2), isTransition: false); // throttled

			publisher.Publish(Snapshot(3), isTransition: true);  // transition: raised

			Assert.AreEqual(2, raised.Count);

			Assert.AreEqual(1, raised[0].BytesDownloaded);

			Assert.AreEqual(3, raised[1].BytesDownloaded);

			// Latest is always updated, throttled or not.
			Assert.AreEqual(3, publisher.Latest.BytesDownloaded);

			now = now.AddMilliseconds(300);

			publisher.Publish(Snapshot(4), isTransition: false); // interval elapsed

			Assert.AreEqual(3, raised.Count);
		}

		[Test]
		public void Publisher_FirstPublish_AlwaysRaised()
		{
			var publisher = new SnapshotPublisher();

			TransferSnapshot received = null;

			publisher.SnapshotChanged += s => received = s;

			Assert.IsTrue(publisher.Publish(Snapshot(0), isTransition: false));

			Assert.NotNull(received);
		}

		private static TransferSnapshot Snapshot(long bytes)
		{
			return new TransferSnapshot(
				"job",
				"http://x",
				"dst",
				ETransferStatus.Downloading,
				EAcquisitionMode.KnownSize,
				1000,
				bytes,
				0.5f,
				0,
				10,
				5,
				new EChunkState[10],
				true,
				null);
		}

		// ------------------------------------------------------------
		// ChunkWindowScheduler
		// ------------------------------------------------------------

		[Test]
		public async Task Scheduler_RespectsMaxChannels()
		{
			var scheduler = new ChunkWindowScheduler(2, 3, 1000);

			var started = new List<int>();

			var gate = new TaskCompletionSource<bool>();

			for (int i = 0; i < 3; i++)
			{
				int chunk = i;

				bool dispatched = scheduler.TryDispatch(
					chunk,
					async ct =>
					{
						lock (started) started.Add(chunk);

						await gate.Task;
					},
					default);

				if (i < 2)
					Assert.IsTrue(dispatched, $"chunk {i} should dispatch");
				else
					Assert.IsFalse(dispatched, "chunk 2 exceeds the channel budget");
			}

			Assert.AreEqual(2, scheduler.InFlightCount);

			gate.SetResult(true);

			for (int i = 0; i < 2; i++)
			{
				var completion = await scheduler.WaitForCompletionAsync(default);

				scheduler.Complete(completion.Chunk, EChunkCompletionKind.Success, null, out _);
			}

			Assert.AreEqual(0, scheduler.InFlightCount);
		}

		[Test]
		public async Task Scheduler_RetryableFailure_ReschedulesThenExhausts()
		{
			var scheduler = new ChunkWindowScheduler(4, maxRetries: 2, maxRetryDelayMs: 1000);

			scheduler.TryDispatch("a", ct => throw new Exception("boom"), default);

			// First failure: retry scheduled.
			var first = await scheduler.WaitForCompletionAsync(default);

			bool failed = scheduler.Complete(
				first.Chunk,
				EChunkCompletionKind.RetryableFailure,
				first.Error,
				out bool retry1);

			Assert.IsFalse(failed);

			Assert.IsTrue(retry1);

			Assert.AreEqual(1, scheduler.GetAttempts("a"));

			scheduler.RetryLater("a", default);

			// Second failure: retry scheduled.
			var second = await scheduler.WaitForCompletionAsync(default);

			failed = scheduler.Complete(
				second.Chunk,
				EChunkCompletionKind.RetryableFailure,
				second.Error,
				out bool retry2);

			Assert.IsFalse(failed);

			Assert.IsTrue(retry2);

			scheduler.RetryLater("a", default);

			// Third failure: budget exhausted -> job fails.
			var third = await scheduler.WaitForCompletionAsync(default);

			failed = scheduler.Complete(
				third.Chunk,
				EChunkCompletionKind.RetryableFailure,
				third.Error,
				out bool retry3);

			Assert.IsTrue(failed, "retry budget exhausted must fail the job (§4.5)");

			Assert.IsFalse(retry3);
		}

		[Test]
		public async Task Scheduler_FatalFailure_FailsImmediately()
		{
			var scheduler = new ChunkWindowScheduler(4, 3, 1000);

			scheduler.TryDispatch("a", ct => throw new Exception("boom"), default);

			var completion = await scheduler.WaitForCompletionAsync(default);

			bool failed = scheduler.Complete(
				completion.Chunk,
				EChunkCompletionKind.FatalFailure,
				completion.Error,
				out bool retryScheduled);

			Assert.IsTrue(failed);

			Assert.IsFalse(retryScheduled);
		}
	}
}
