using System;

using HereticalSolutions.VideoPlayer;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the <see cref="TrackInfo"/> carrier and the
	/// frame-layout carriers <see cref="VideoFrameInfo"/> and
	/// <see cref="VideoFrameHandle"/>.
	/// </summary>
	[TestFixture]
	public sealed class TrackAndFrameTests
	{
		[Test]
		public void TrackInfoCoalescesNullTextToEmpty()
		{
			TrackInfo track = new TrackInfo(7, null, null);

			Assert.That(track.BackendId, Is.EqualTo(7));
			Assert.That(track.Language, Is.EqualTo(string.Empty));
			Assert.That(track.Label, Is.EqualTo(string.Empty));
		}

		[Test]
		public void TrackInfoToStringPrefersLabelWithLanguage()
		{
			Assert.That(
				new TrackInfo(1, "eng", "Audio 1").ToString(),
				Is.EqualTo("Audio 1 (eng)"));

			Assert.That(
				new TrackInfo(2, null, "Subtitles").ToString(),
				Is.EqualTo("Subtitles"));

			Assert.That(
				new TrackInfo(3, string.Empty, string.Empty).ToString(),
				Is.EqualTo(string.Empty));
		}

		[Test]
		public void VideoFrameInfoCarriesTheLayoutAndByteCount()
		{
			VideoFrameInfo info = new VideoFrameInfo(
				1920,
				1080,
				7680,
				42,
				EVideoPixelFormat.RGBA32);

			Assert.That(info.Width, Is.EqualTo(1920));
			Assert.That(info.Height, Is.EqualTo(1080));
			Assert.That(info.StrideBytes, Is.EqualTo(7680));
			Assert.That(info.FrameNumber, Is.EqualTo(42L));
			Assert.That(info.Format, Is.EqualTo(EVideoPixelFormat.RGBA32));
			Assert.That(info.ByteCount, Is.EqualTo(7680 * 1080));
		}

		[Test]
		public void VideoFrameHandleCarriesTheTokenAndByteCount()
		{
			VideoFrameHandle handle = new VideoFrameHandle(3, 640, 480, 2560);

			Assert.That(handle.Token, Is.EqualTo(3));
			Assert.That(handle.Width, Is.EqualTo(640));
			Assert.That(handle.Height, Is.EqualTo(480));
			Assert.That(handle.StrideBytes, Is.EqualTo(2560));
			Assert.That(handle.ByteCount, Is.EqualTo(2560 * 480));
		}

		[Test]
		public void EnumsPinTheirDocumentedMemberSets()
		{
			Assert.That(
				Enum.GetNames(typeof(EVideoPlayerState)),
				Is.EqualTo(new[]
				{
					"Uninitialized",
					"Idle",
					"Loading",
					"Ready",
					"Opening",
					"Playing",
					"Paused",
					"Buffering",
					"Failed",
					"Disposed",
				}));

			Assert.That(
				Enum.GetNames(typeof(EVideoSourceKind)),
				Is.EqualTo(new[]
				{
					"LocalFile",
					"Http",
					"Rtsp",
					"Rtmp",
				}));

			Assert.That(
				Enum.GetNames(typeof(EVideoPixelFormat)),
				Is.EqualTo(new[]
				{
					"RGBA32",
				}));
		}
	}
}