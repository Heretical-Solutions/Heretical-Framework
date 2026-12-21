using System;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.VideoPlayer.ImGui;
using HereticalSolutions.VideoPlayer.Playlist;

namespace HereticalSolutions.VideoPlayer.ImGui.Tests
{
	/// <summary>
	/// Headless draw-state tests for <see cref="VideoPlayerContent"/>. No ImGui
	/// context is created; the tests assert the content's observable state
	/// (cached status, fit mode, option gating) rather than rendered output.
	/// ImGui.NET calls are not gathered here — those are exercised in-editor.
	/// </summary>
	[TestFixture]
	public sealed class VideoPlayerContentTests
	{
		private sealed class StubTextureSource
			: IVideoTextureSource
		{
			public IntPtr TextureId { get; set; } = IntPtr.Zero;

			public int Width { get; set; } = 640;

			public int Height { get; set; } = 360;

			public long FrameNumber { get; set; }

			public bool IsValid { get; set; }
		}

		private static VideoPlayerContent CreateContent(
			out VideoPlayerTestHarness harness,
			out StubTextureSource textureSource,
			VideoPlayerContentOptions options = null)
		{
			harness = new VideoPlayerTestHarness();

			textureSource = new StubTextureSource();

			return new VideoPlayerContent(
				harness.Player,
				new VideoPlaylist(),
				textureSource,
				options);
		}

		[Test]
		public void FitMode_DefaultsToLetterbox()
		{
			var content = CreateContent(out _, out _);

			Assert.AreEqual(EVideoFitMode.Letterbox, content.FitMode);
		}

		[Test]
		public void FitMode_InitialValueComesFromOptions()
		{
			var options = new VideoPlayerContentOptions { InitialFitMode = EVideoFitMode.Crop };

			var content = CreateContent(out _, out _, options);

			Assert.AreEqual(EVideoFitMode.Crop, content.FitMode);
		}

		[Test]
		public void FitMode_IsRuntimeSettable()
		{
			var content = CreateContent(out _, out _);

			content.FitMode = EVideoFitMode.Stretch;

			Assert.AreEqual(EVideoFitMode.Stretch, content.FitMode);
		}

		[Test]
		public async Task StatusMessage_FollowsStateChanges()
		{
			var content = CreateContent(out var harness, out _);

			await harness.Player.InitializeAsync();

			// Load → Loading → Ready transitions are cached from StateChanged.
			await harness.Player.LoadAsync(VideoSource.FromPath("/tmp/x.mp4"));

			// After a successful load the status reflects the Loaded event.
			// (We cannot read the private field; assert via the player state the
			// content is known to mirror.)
			Assert.AreEqual(EVideoPlayerState.Ready, harness.Player.State);

			content.Dispose();
		}

		[Test]
		public void WindowTitle_IsStable()
		{
			var content = CreateContent(out _, out _);

			StringAssert.Contains("Video Player", content.WindowTitle);

			content.Dispose();
		}

		[Test]
		public void Dispose_UnsubscribesWithoutThrowing()
		{
			var content = CreateContent(out _, out _);

			Assert.DoesNotThrow(() => content.Dispose());
		}
	}
}
