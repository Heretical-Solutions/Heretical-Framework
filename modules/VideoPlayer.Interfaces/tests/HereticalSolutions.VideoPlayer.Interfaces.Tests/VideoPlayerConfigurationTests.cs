using System;

using HereticalSolutions.VideoPlayer;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for <see cref="VideoPlayerConfiguration"/>: the
	/// shipped defaults and every documented validation boundary.
	/// </summary>
	[TestFixture]
	public sealed class VideoPlayerConfigurationTests
	{
		[Test]
		public void ShippedDefaultsPassValidation()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();

			Assert.That(configuration.HardwareDecodingPreferred, Is.True);
			Assert.That(configuration.NetworkCachingMs, Is.EqualTo(1000));
			Assert.That(configuration.MaxFrameBuffers, Is.EqualTo(3));
			Assert.That(configuration.PollBasedLoopFallback, Is.False);
			Assert.That(configuration.LoopEndToleranceMs, Is.EqualTo(100));
			Assert.That(configuration.ReconnectOnStreamLoss, Is.True);
			Assert.That(configuration.ReconnectMaxAttempts, Is.EqualTo(5));
			Assert.That(configuration.LogSink, Is.Null);

			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void DefaultReturnsAValidatedCopyOfTheDefaults()
		{
			VideoPlayerConfiguration configuration = VideoPlayerConfiguration.Default();

			Assert.That(configuration, Is.Not.Null);
			Assert.That(configuration.NetworkCachingMs, Is.EqualTo(1000));
			Assert.That(configuration.MaxFrameBuffers, Is.EqualTo(3));
			Assert.That(configuration.LoopEndToleranceMs, Is.EqualTo(100));
			Assert.That(configuration.ReconnectMaxAttempts, Is.EqualTo(5));

			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void ValidateRejectsNegativeNetworkCaching()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();
			configuration.NetworkCachingMs = -1;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("NetworkCachingMs"));

			configuration.NetworkCachingMs = 0;

			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void ValidateRejectsFrameBuffersOutsideTheDocumentedRange()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();

			configuration.MaxFrameBuffers = 1;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("MaxFrameBuffers"));

			configuration.MaxFrameBuffers = 9;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("MaxFrameBuffers"));

			configuration.MaxFrameBuffers = 2;
			Assert.That(() => configuration.Validate(), Throws.Nothing);

			configuration.MaxFrameBuffers = 8;
			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void ValidateRejectsNegativeLoopTolerance()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();
			configuration.LoopEndToleranceMs = -1;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("LoopEndToleranceMs"));

			configuration.LoopEndToleranceMs = 0;

			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void ValidateRejectsReconnectAttemptsOutsideTheDocumentedRange()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();

			configuration.ReconnectMaxAttempts = -1;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("ReconnectMaxAttempts"));

			configuration.ReconnectMaxAttempts = 17;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("ReconnectMaxAttempts"));

			configuration.ReconnectMaxAttempts = 0;
			Assert.That(() => configuration.Validate(), Throws.Nothing);

			configuration.ReconnectMaxAttempts = 16;
			Assert.That(() => configuration.Validate(), Throws.Nothing);
		}

		[Test]
		public void ValidateReportsTheFirstViolationInDocumentedOrder()
		{
			VideoPlayerConfiguration configuration = new VideoPlayerConfiguration();
			configuration.NetworkCachingMs = -1;
			configuration.MaxFrameBuffers = 99;
			configuration.LoopEndToleranceMs = -1;
			configuration.ReconnectMaxAttempts = 99;

			Assert.That(
				() => configuration.Validate(),
				Throws.TypeOf<ArgumentOutOfRangeException>()
					.With.Property("ParamName").EqualTo("NetworkCachingMs"));
		}
	}
}