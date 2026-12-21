using System;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlayerConfigTests
	{
		[Test]
		public void DefaultConfiguration_IsValid()
		{
			Assert.DoesNotThrow(() => VideoPlayerConfiguration.Default());
		}

		[Test]
		public void MaxFrameBuffers_BelowTwo_Throws()
		{
			var config = new VideoPlayerConfiguration { MaxFrameBuffers = 1 };

			Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
		}

		[Test]
		public void MaxFrameBuffers_AboveEight_Throws()
		{
			var config = new VideoPlayerConfiguration { MaxFrameBuffers = 9 };

			Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
		}

		[Test]
		public void NetworkCaching_Negative_Throws()
		{
			var config = new VideoPlayerConfiguration { NetworkCachingMs = -1 };

			Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
		}

		[Test]
		public void ReconnectMaxAttempts_AboveSixteen_Throws()
		{
			var config = new VideoPlayerConfiguration { ReconnectMaxAttempts = 17 };

			Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
		}

		[Test]
		public void VideoSource_SniffsNetworkKinds()
		{
			Assert.IsTrue(VideoSource.FromUri("https://example.com/x.mp4").IsNetwork);
			Assert.IsTrue(VideoSource.FromUri("rtsp://camera.local/feed").IsNetwork);
			Assert.IsTrue(VideoSource.FromUri("rtmp://ingest/live").IsNetwork);
			Assert.IsFalse(VideoSource.FromPath("/tmp/local.mp4").IsNetwork);
			Assert.AreEqual(EVideoSourceKind.LocalFile, VideoSource.FromUri("C:\\videos\\x.mp4").Kind);
		}
	}
}
