using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlayerLoadTests
	{
		[Test]
		public async Task Load_Success_PopulatesMediaInfo()
		{
			var harness = new VideoPlayerTestHarness(
				width: 1920,
				height: 1080,
				lengthMs: 92_000);

			await harness.Player.InitializeAsync();
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/clip.mp4"));

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
			Assert.AreEqual("/tmp/clip.mp4", harness.Player.CurrentSource);
			Assert.AreEqual(TimeSpan.FromSeconds(92), harness.Player.Duration);
			Assert.AreEqual(1920, harness.Player.VideoWidth);
			Assert.AreEqual(1080, harness.Player.VideoHeight);
			Assert.AreEqual(16f / 9f, harness.Player.AspectRatio, 0.001f);
		}

		[Test]
		public async Task Load_Success_RaisesLoadedEvent()
		{
			var harness = new VideoPlayerTestHarness();

			VideoLoadedEventArgs observed = null;

			await harness.Player.InitializeAsync();

			harness.Player.Loaded += (sender, args) => observed = args;

			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/clip.mp4"));

			Assert.IsNotNull(observed);
			Assert.AreEqual("/tmp/clip.mp4", observed.Source.Uri);
		}

		[Test]
		public async Task Load_BackendFailure_EntersFailed_AndThrowsVideoLoadException()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			harness.Backend.FailNextOpen = true;

			VideoPlayerErrorEventArgs error = null;

			harness.Player.ErrorOccurred += (sender, args) => error = args;

			VideoLoadException thrown = Assert.ThrowsAsync<VideoLoadException>(async () =>
			{
				var loadTask = harness.Player.LoadAsync(VideoSource.FromPath("/tmp/broken.mp4")).AsTask();

				// Guard with a hard timeout so a regression fails fast instead of freezing.
				await Task.WhenAny(loadTask, Task.Delay(5000));

				await loadTask;
			});

			Assert.IsNotNull(thrown);
			Assert.AreEqual(EVideoPlayerState.Failed, harness.Player.State);
			Assert.IsNotNull(error);
			Assert.IsTrue(error.IsFatal);
		}

		[Test]
		public async Task Load_Cancellation_TransitionsToIdle_AndThrows()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			// The backend never parses → the load hangs until cancelled.
			harness.Backend.AutoParseOnOpen = false;

			using (var cts = new CancellationTokenSource())
			{
				var loadTask = harness.Player.LoadAsync(
					VideoSource.FromPath("/tmp/hangs.mp4"),
					cts.Token).AsTask();

				cts.Cancel();

				// Guard with a hard timeout so a cancellation regression fails fast
				// instead of freezing the test runner.
				var winner = await Task.WhenAny(loadTask, Task.Delay(5000));

				Assert.AreSame(loadTask, winner, "LoadAsync did not observe cancellation within 5 s");

				// By now loadTask is completed, so this await is synchronous —
				// no SynchronizationContext marshal, no deadlock.
				Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), async () => await loadTask);
			}

			Assert.AreEqual(EVideoPlayerState.Idle, harness.Player.State);
		}

		[Test]
		public async Task Load_FromFailed_IsAllowed()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			harness.Backend.FailNextOpen = true;

			var failedLoad = harness.Player.LoadAsync(VideoSource.FromPath("/tmp/broken.mp4")).AsTask();

			// Guard with a hard timeout; the error path completes the task directly.
			await Task.WhenAny(failedLoad, Task.Delay(5000));

			Assert.ThrowsAsync<VideoLoadException>(async () => await failedLoad);
			Assert.AreEqual(EVideoPlayerState.Failed, harness.Player.State);

			// A fresh load from Failed must succeed.
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/works.mp4"));

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
			Assert.AreEqual("/tmp/works.mp4", harness.Player.CurrentSource);
		}

		[Test]
		public async Task Load_WhilePlaying_ClosesPriorMedia_AndResetsPosition()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			harness.Backend.CurrentTimeMs = 5_000;

			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/next.mp4"));

			Assert.IsTrue(harness.Backend.CallLog.Contains("Close"));
			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
			Assert.AreEqual("/tmp/next.mp4", harness.Player.CurrentSource);
			Assert.AreEqual(TimeSpan.Zero, harness.Player.Position);
		}

		[Test]
		public async Task Load_PreservesVolumeLoopingAndRate()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Volume = 0.3f;
			harness.Player.IsLooping = true;
			harness.Player.PlaybackRate = 2f;

			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/next.mp4"));

			Assert.AreEqual(0.3f, harness.Player.Volume, 0.001f);
			Assert.IsTrue(harness.Player.IsLooping);
			Assert.AreEqual(2f, harness.Player.PlaybackRate, 0.001f);

			// And they were re-applied to the backend after the new load.
			Assert.AreEqual(30, harness.Backend.VolumePercent);
			Assert.AreEqual(2f, harness.Backend.Rate, 0.001f);
		}

		[Test]
		public async Task Load_WhilePlaying_ResetsFrameNumber_AndFiresLoaded()
		{
			// Regression for the "stale frame on new load" bug: adapters key their
			// upload watermark off the player's FrameNumber, so a new load must
			// reset it to 0 and fire Loaded (the signal adapters use to reset).
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();

			// Simulate some frames presented on the first video.
			for (int i = 0; i < 5; i++)
			{
				harness.Backend.RaiseFrameReady();
				harness.Pump();
			}

			Assert.AreEqual(5, harness.Player.FrameNumber);

			bool loadedFired = false;

			harness.Player.Loaded += (s, e) => loadedFired = true;

			// Load a second video while the first is mid-play.
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/second.mp4"));

			Assert.IsTrue(loadedFired, "Loaded must fire on the new load (adapters reset on it)");
			Assert.AreEqual(0, harness.Player.FrameNumber, "FrameNumber must reset to 0 on new load");
		}
	}
}
