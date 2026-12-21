using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlayerTrackSelectionTests
	{
		[Test]
		public async Task Tracks_PopulateOnLoad()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			Assert.AreEqual(2, harness.Player.AudioTracks.Count);
			Assert.AreEqual(2, harness.Player.SubtitleTracks.Count);

			Assert.AreEqual(0, harness.Player.SelectedAudioTrackIndex);
			Assert.AreEqual(-1, harness.Player.SelectedSubtitleTrackIndex, "Subtitles off by default");
		}

		[Test]
		public async Task SelectAudioTrack_MapsIndexToBackendId()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.SelectedAudioTrackIndex = 1;

			Assert.AreEqual(1, harness.Backend.LastAudioTrackId);
		}

		[Test]
		public async Task SelectSubtitleTrack_MinusOne_Disables()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.SelectedSubtitleTrackIndex = 1;
			harness.Player.SelectedSubtitleTrackIndex = -1;

			Assert.AreEqual(-1, harness.Backend.LastSubtitleTrackId);
		}

		[Test]
		public async Task SelectTrack_OutOfRange_Clamps()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			harness.Player.SelectedAudioTrackIndex = 99;

			Assert.AreEqual(1, harness.Player.SelectedAudioTrackIndex);
		}

		[Test]
		public async Task SelectTrack_WithoutMedia_IsNoOp()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.Player.InitializeAsync();

			harness.Player.SelectedAudioTrackIndex = 1;

			Assert.AreEqual(-1, harness.Player.SelectedAudioTrackIndex);
			Assert.AreEqual(-1, harness.Backend.LastAudioTrackId);
		}

		[Test]
		public async Task TrackListChanged_FiresOnBackendNotification()
		{
			var harness = new VideoPlayerTestHarness();

			await harness.InitializeAndLoadAsync();

			bool fired = false;

			harness.Player.TrackListChanged += (sender, args) => fired = true;

			harness.Backend.RaiseTrackListChanged();
			harness.Pump();

			Assert.IsTrue(fired);
		}
	}
}
