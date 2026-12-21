using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.VideoPlayer.Factories;

namespace HereticalSolutions.VideoPlayer.Tests
{
	/// <summary>
	/// LibVLC backend smoke tests. Capability-gated: when native LibVLC libraries
	/// are absent, every test skips itself with a message (the suite must pass
	/// on machines without VLC).
	///
	/// The test clip is generated once per run via ffmpeg (H.264 + AAC). When
	/// ffmpeg is unavailable the playback tests skip as well.
	/// </summary>
	[TestFixture]
	public sealed class LibVLCBackendSmokeTests
	{
		private const string ClipPath = "/tmp/kilo/vpv2_media/test_clip.mp4";

		private static bool? hasLibVLC;

		private static string unavailableReason;

		private static bool HasLibVLC()
		{
			if (hasLibVLC.HasValue)
				return hasLibVLC.Value;

			var capabilities = LibVLCBackendFactory.ProbeCapabilities();

			hasLibVLC = capabilities.CanDecode;

			unavailableReason = capabilities.UnavailableReason;

			return hasLibVLC.Value;
		}

		private static void RequireLibVLC()
		{
			if (!HasLibVLC())
				Assert.Ignore($"LibVLC not available on this machine: {unavailableReason}");
		}

		private static void RequireClip()
		{
			if (!File.Exists(ClipPath))
				Assert.Ignore($"Test clip not found at {ClipPath} (generate via ffmpeg)");
		}

		[Test]
		public void Capabilities_Probe_ReportsBackendName()
		{
			RequireLibVLC();

			var capabilities = LibVLCBackendFactory.ProbeCapabilities();

			Assert.IsTrue(capabilities.CanDecode);
			Assert.IsTrue(capabilities.CanStreamNetwork);
			StringAssert.StartsWith("LibVLC", capabilities.BackendName);
			Assert.IsNull(capabilities.UnavailableReason);

			TestContext.Out.WriteLine($"Backend: {capabilities.BackendName}");
		}

		[Test]
		public async Task Backend_OpenParse_ReportsDimensionsAndDuration()
		{
			RequireLibVLC();
			RequireClip();

			var backend = LibVLCBackendFactory.CreateBackend();

			backend.Initialize();

			var parsed = new TaskCompletionSource<bool>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			backend.BackendMediaParsed += (sender, args) => parsed.TrySetResult(true);

			backend.BackendError += (sender, args) =>
				parsed.TrySetException(new Exception(args.Message));

			backend.Open(VideoSource.FromPath(ClipPath));

			// Parse is async inside VLC; allow generous time on slow machines.
			var completed = await Task.WhenAny(parsed.Task, Task.Delay(15_000));

			Assert.AreSame(parsed.Task, completed, "Parse timed out");

			Assert.AreEqual(320, backend.VideoWidth);
			Assert.AreEqual(240, backend.VideoHeight);
			Assert.Greater(backend.GetLength(), 0);

			backend.Dispose();
		}

		[Test]
		public async Task Backend_Play_DeliversFramesToRing()
		{
			RequireLibVLC();
			RequireClip();

			var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());

			await player.InitializeAsync();
			await player.LoadAsync(VideoSource.FromPath(ClipPath));

			Assert.AreEqual(EVideoPlayerState.Ready, player.State);
			Assert.AreEqual(320, player.VideoWidth);
			Assert.AreEqual(240, player.VideoHeight);

			player.Play();

			// Pump until frames arrive (2 s wall clock cap).
			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);

			while (player.FrameNumber == 0 && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			Assert.Greater(player.FrameNumber, 0, "No frames presented within 2 s of playback");

			// Frame copy-out must succeed and produce a full RGBA frame.
			byte[] frame = new byte[320 * 240 * 4];

			Assert.IsTrue(player.TryCopyCurrentFrame(frame));

			// The testsrc pattern is not all-black; verify some non-zero pixels.
			bool anyNonZero = false;

			for (int i = 0; i < frame.Length && !anyNonZero; i += 4096)
			{
				if (frame[i] != 0)
					anyNonZero = true;
			}

			Assert.IsTrue(anyNonZero, "Decoded frame is all zeros");

			await player.DisposeAsync();
		}

		[Test]
		public async Task Backend_TrackEnumeration_AndSelection()
		{
			RequireLibVLC();
			RequireClip();

			var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());

			await player.InitializeAsync();
			await player.LoadAsync(VideoSource.FromPath(ClipPath));

			// The generated clip has one audio track and no subtitles.
			Assert.GreaterOrEqual(player.AudioTracks.Count, 1, "Expected at least one audio track");

			player.Play();

			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(1);

			while (player.State != EVideoPlayerState.Playing && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			// Selection round-trip must not throw and must be reflected.
			player.SelectedAudioTrackIndex = 0;

			Assert.AreEqual(0, player.SelectedAudioTrackIndex);

			player.SelectedSubtitleTrackIndex = -1; // disable (no-op without spu)

			Assert.AreEqual(-1, player.SelectedSubtitleTrackIndex);

			await player.DisposeAsync();
		}

		[Test]
		public async Task Backend_Loop_RestartsPlayback()
		{
			RequireLibVLC();
			RequireClip();

			var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());

			await player.InitializeAsync();
			await player.LoadAsync(VideoSource.FromPath(ClipPath));

			player.IsLooping = true;

			int endReachedCount = 0;

			player.EndReached += (sender, args) => endReachedCount++;

			player.Play();

			// Seek near the end, then pump until EndReached fires (5 s cap).
			player.Seek(TimeSpan.FromMilliseconds(player.Duration.TotalMilliseconds - 300));

			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

			while (endReachedCount == 0 && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			Assert.AreEqual(1, endReachedCount, "EndReached did not fire");

			// Looping restarts instead of stopping: still playing after the event.
			while (player.State == EVideoPlayerState.Playing && player.Position.TotalMilliseconds < 50 && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			Assert.AreEqual(EVideoPlayerState.Playing, player.State, "Player did not keep playing after loop restart");

			await player.DisposeAsync();
		}

		[Test]
		public async Task Backend_ReloadWhilePlaying_DoesNotCrash_AndPlaysSecondClip()
		{
			RequireLibVLC();
			RequireClip();

			var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());

			await player.InitializeAsync();
			await player.LoadAsync(VideoSource.FromPath(ClipPath));

			player.Play();

			// Let the first clip decode real frames.
			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);

			while (player.FrameNumber < 3 && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			Assert.GreaterOrEqual(player.FrameNumber, 3, "First clip did not decode frames");

			// The crash path: load a second clip while the first is playing.
			await player.LoadAsync(VideoSource.FromPath(ClipPath));

			player.Play();

			// The second clip must decode fresh frames after the reload.
			long framesBefore = player.FrameNumber;

			deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);

			while (player.FrameNumber < framesBefore + 3 && DateTime.UtcNow < deadline)
			{
				player.Pump();

				await Task.Delay(16);
			}

			Assert.GreaterOrEqual(
				player.FrameNumber,
				framesBefore + 3,
				"Second clip did not decode frames after reload");

			await player.DisposeAsync();
		}

		[Test]
		public async Task Backend_PlayAfterFailedLoad_DoesNotCrash()
		{
			RequireLibVLC();

			var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());

			await player.InitializeAsync();

			// Load a nonexistent file — must fail into Failed, not crash.
			try
			{
				await player.LoadAsync(VideoSource.FromPath("/tmp/kilo/vpv2_media/does_not_exist.mp4"));
			}
			catch (VideoLoadException)
			{
				// expected
			}

			Assert.AreEqual(EVideoPlayerState.Failed, player.State);

			// Play from Failed is an invalid-op (not a crash).
			Assert.Throws<InvalidOperationException>(() => player.Play());

			await player.DisposeAsync();
		}
	}
}
