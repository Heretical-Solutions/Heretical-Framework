using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	/// <summary>
	/// Exercises every cell of the normative state matrix
	/// (plans/video_player_v2_ARCHITECTURE.md §3).
	/// </summary>
	[TestFixture]
	public sealed class VideoPlayerStateMatrixTests
	{
		[Test]
		public async Task Initialize_FromUninitialized_TransitionsToIdle()
		{
			var harness = new VideoPlayerTestHarness();

			Assert.AreEqual(EVideoPlayerState.Uninitialized, harness.Player.State);

			await harness.Player.InitializeAsync();

			Assert.AreEqual(EVideoPlayerState.Idle, harness.Player.State);
			Assert.IsTrue(harness.Backend.Initialized);
		}

		[Test]
		public async Task Initialize_WhenAlreadyInitialized_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();
			await harness.Player.InitializeAsync(); // second call: documented no-op

			Assert.AreEqual(EVideoPlayerState.Idle, harness.Player.State);
			Assert.AreEqual(1, harness.Backend.CallLog.FindAll(c => c == "Initialize").Count);
		}

		[Test]
		public async Task Load_FromUninitialized_AutoInitializes()
		{
			var harness = new VideoPlayerTestHarness();

			Assert.AreEqual(EVideoPlayerState.Uninitialized, harness.Player.State);

			// LoadAsync from Uninitialized auto-initializes (the documented
			// auto-initialize ergonomics), then loads.
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/x.mp4"));

			Assert.IsTrue(harness.Backend.Initialized);
			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
		}

		[Test]
		public async Task Play_FromReady_TransitionsToOpening()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);

			harness.Player.Play();

			Assert.AreEqual(EVideoPlayerState.Opening, harness.Player.State);

			harness.Backend.RaisePlaying();
			harness.Pump();

			Assert.AreEqual(EVideoPlayerState.Playing, harness.Player.State);
		}

		[Test]
		public async Task Play_FromIdle_Throws()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			Assert.Throws<InvalidOperationException>(() => harness.Player.Play());
		}

		[Test]
		public async Task Pause_FromPlaying_TransitionsToPaused()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			harness.Player.Pause();

			Assert.AreEqual(EVideoPlayerState.Paused, harness.Player.State);
			Assert.IsTrue(harness.Player.IsPaused);
		}

		[Test]
		public async Task Pause_FromPaused_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();
			harness.Player.Pause();

			int pauseCallsBefore = harness.Backend.CallLog.FindAll(c => c == "Pause").Count;

			harness.Player.Pause(); // no-op

			Assert.AreEqual(pauseCallsBefore, harness.Backend.CallLog.FindAll(c => c == "Pause").Count);
		}

		[Test]
		public async Task Stop_FromPlaying_TransitionsToReady()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			harness.Player.Stop();

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
		}

		[Test]
		public async Task Stop_FromReady_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			int stopCallsBefore = harness.Backend.CallLog.FindAll(c => c == "Stop").Count;

			harness.Player.Stop(); // no-op

			Assert.AreEqual(stopCallsBefore, harness.Backend.CallLog.FindAll(c => c == "Stop").Count);
		}

		[Test]
		public async Task Stop_FromUninitialized_Throws()
		{
			var harness = new VideoPlayerTestHarness();

			Assert.Throws<InvalidOperationException>(() => harness.Player.Stop());

			await Task.CompletedTask;
		}

		[Test]
		public async Task Seek_ClampsToDuration()
		{
			var harness = new VideoPlayerTestHarness(lengthMs: 10_000);

			await harness.InitializeAndLoadAsync();

			harness.Player.Seek(TimeSpan.FromSeconds(30)); // beyond 10 s duration

			Assert.AreEqual(10_000, harness.Backend.CurrentTimeMs);

			harness.Player.Seek(TimeSpan.FromSeconds(-5)); // below zero

			Assert.AreEqual(0, harness.Backend.CurrentTimeMs);
		}

		[Test]
		public async Task Seek_FromIdle_Throws()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			Assert.Throws<InvalidOperationException>(() =>
				harness.Player.Seek(TimeSpan.FromSeconds(1)));
		}

		[Test]
		public async Task Reset_FromReady_TransitionsToIdle()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			await harness.Player.ResetAsync();

			Assert.AreEqual(EVideoPlayerState.Idle, harness.Player.State);
			Assert.IsNull(harness.Player.CurrentSource);
			Assert.AreEqual(TimeSpan.Zero, harness.Player.Duration);
		}

		[Test]
		public async Task Reset_FromIdle_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			await harness.Player.ResetAsync(); // no-op

			Assert.AreEqual(EVideoPlayerState.Idle, harness.Player.State);
		}

		[Test]
		public async Task Dispose_FromPlaying_TransitionsToDisposed()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			await harness.Player.DisposeAsync();

			Assert.AreEqual(EVideoPlayerState.Disposed, harness.Player.State);
			Assert.IsTrue(harness.Backend.Disposed);
		}

		[Test]
		public async Task Dispose_WhenAlreadyDisposed_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();
			await harness.Player.DisposeAsync();
			await harness.Player.DisposeAsync(); // no-op

			Assert.AreEqual(EVideoPlayerState.Disposed, harness.Player.State);
		}

		[Test]
		public async Task Play_AfterDispose_Throws()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();
			await harness.Player.DisposeAsync();

			Assert.Throws<ObjectDisposedException>(() => harness.Player.Play());
		}

		[Test]
		public async Task StateChanged_FiresWithPreviousAndNew()
		{
			var harness = new VideoPlayerTestHarness();

			VideoPlayerStateChangedEventArgs observed = null;

			harness.Player.StateChanged += (sender, args) => observed = args;

			await harness.Player.InitializeAsync();

			Assert.IsNotNull(observed);
			Assert.AreEqual(EVideoPlayerState.Uninitialized, observed.PreviousState);
			Assert.AreEqual(EVideoPlayerState.Idle, observed.NewState);
		}
	}
}
