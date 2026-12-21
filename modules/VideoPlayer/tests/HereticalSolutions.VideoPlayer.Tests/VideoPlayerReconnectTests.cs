using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlayerReconnectTests
	{
		[Test]
		public async Task FatalError_OnNetworkSource_SchedulesReconnect()
		{
			var configuration = VideoPlayerConfiguration.Default();

			configuration.ReconnectOnStreamLoss = true;
			configuration.ReconnectMaxAttempts = 3;

			var harness = new VideoPlayerTestHarness(configuration: configuration);

			await harness.Player.InitializeAsync();
			await harness.Player.LoadAsync(VideoSource.FromUri("https://example.com/stream"));

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			VideoPlayerErrorEventArgs nonFatalError = null;

			harness.Player.ErrorOccurred += (sender, args) =>
			{
				if (!args.IsFatal)
					nonFatalError = args;
			};

			harness.Backend.RaiseError("connection lost", isFatal: true);
			harness.Pump();

			// Non-fatal notification of the reconnect attempt.
			Assert.IsNotNull(nonFatalError);
			Assert.IsTrue(nonFatalError.Message.Contains("reconnect attempt"));
			Assert.AreEqual(EVideoPlayerState.Failed, harness.Player.State);
		}

		[Test]
		public async Task FatalError_OnLocalFile_FailsImmediately_NoReconnect()
		{
			var configuration = VideoPlayerConfiguration.Default();

			configuration.ReconnectOnStreamLoss = true;

			var harness = new VideoPlayerTestHarness(configuration: configuration);

			await harness.Player.InitializeAsync();
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/local.mp4"));

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			VideoPlayerErrorEventArgs fatalError = null;

			harness.Player.ErrorOccurred += (sender, args) =>
			{
				if (args.IsFatal)
					fatalError = args;
			};

			int opensBefore = harness.Backend.CallLog.FindAll(c => c == "Open").Count;

			harness.Backend.RaiseError("disk error", isFatal: true);
			harness.Pump();

			Assert.IsNotNull(fatalError);
			Assert.AreEqual(EVideoPlayerState.Failed, harness.Player.State);
			Assert.AreEqual(opensBefore, harness.Backend.CallLog.FindAll(c => c == "Open").Count,
				"Local files must not be re-opened");
		}

		[Test]
		public async Task NonFatalError_LeavesStateUnchanged()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.Play();
			harness.Backend.RaisePlaying();
			harness.Pump();

			harness.Backend.RaiseError("subtitle stream dropped", isFatal: false);
			harness.Pump();

			Assert.AreEqual(EVideoPlayerState.Playing, harness.Player.State);
		}
	}
}
