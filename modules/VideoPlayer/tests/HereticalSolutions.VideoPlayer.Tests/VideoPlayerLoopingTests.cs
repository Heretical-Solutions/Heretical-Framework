using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlayerLoopingTests
	{
		[Test]
		public async Task EndReached_WithoutLoop_TransitionsToReady()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.IsLooping = false;
			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			bool endReached = false;

			harness.Player.EndReached += (sender, args) => endReached = true;

			harness.Backend.RaiseEndReached();
			harness.Pump();

			Assert.IsTrue(endReached);
			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
		}

		[Test]
		public async Task EndReached_WithLoop_RestartsExactlyOnce_AndStaysPlaying()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.IsLooping = true;
			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			int endReachedCount = 0;

			harness.Player.EndReached += (sender, args) => endReachedCount++;

			harness.Backend.RaiseEndReached();
			harness.Pump();

			// EndReached fires exactly once, before the restart.
			Assert.AreEqual(1, endReachedCount);

			// Single restart path: SetTime(0) + Play(), no state churn.
			Assert.IsTrue(harness.Backend.CallLog.Contains("SetTime:0"));
			Assert.AreEqual(EVideoPlayerState.Playing, harness.Player.State);

			int playCalls = harness.Backend.CallLog.FindAll(c => c == "Play").Count;

			Assert.AreEqual(2, playCalls, "Expected initial Play + one loop restart");
		}

		[Test]
		public async Task EndReached_StaleEvent_InReadyState_IsDropped()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			// Not playing: EndReached must be dropped (stale event guard).
			harness.Backend.RaiseEndReached();
			harness.Pump();

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
			Assert.IsFalse(harness.Backend.CallLog.Contains("SetTime:0"));
		}

		[Test]
		public async Task LoopRestart_SetsLoopRestartedFlag_OnNextPresentedFrame()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.IsLooping = true;
			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			FramePresentedEventArgs observed = null;

			harness.Player.FramePresented += (sender, args) => observed = args;

			harness.Backend.RaiseEndReached();
			harness.Pump();

			harness.Backend.RaiseFrameReady();
			harness.Pump();

			Assert.IsNotNull(observed);
			Assert.IsTrue(observed.LoopRestarted);
		}

		[Test]
		public async Task PollFallback_WhenEnabled_LoopsWithoutBackendEndReached()
		{
			var configuration = VideoPlayerConfiguration.Default();

			configuration.PollBasedLoopFallback = true;
			configuration.LoopEndToleranceMs = 100;

			var harness = new VideoPlayerTestHarness(
				lengthMs: 10_000,
				configuration: configuration);

			await harness.InitializeAndLoadAsync();

			harness.Player.IsLooping = true;
			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			// Simulate position reaching the end with no EndReached event.
			harness.Backend.CurrentTimeMs = 9_950;

			harness.Pump();

			Assert.IsTrue(harness.Backend.CallLog.Contains("SetTime:0"));
		}

		[Test]
		public async Task LoopFlagToggledMidPlay_TakesEffectImmediately()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			harness.Player.IsLooping = true;

			harness.Backend.RaiseEndReached();
			harness.Pump();

			Assert.AreEqual(EVideoPlayerState.Playing, harness.Player.State);

			harness.Player.IsLooping = false;

			harness.Backend.RaiseEndReached();
			harness.Pump();

			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);
		}
	}
}
