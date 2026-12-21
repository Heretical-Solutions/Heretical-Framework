using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	/// <summary>
	/// Headless encoder behaviour: contract-seam conformance, constructor guards,
	/// the loud environment-validation failure when the native wrapper is absent,
	/// and the not-initialized / disposed state machine. The real native encode
	/// path requires the attachable FFmpeg libraries plus the built wrapper and is
	/// owner-gated; see the module dossier.
	/// </summary>
	[TestFixture]
	public sealed class FFmpegVideoEncoderTests
	{
		private static EncoderConfig VideoConfig()
		{
			return new EncoderConfig(1280, 720, 30, VideoCodec.VP9, PixelFormat.RGBA32, 2_000_000, false, 8);
		}

		[Test]
		public void Constructor_RejectsANullOutputPath()
		{
			ArgumentException ex = Assert.Throws<ArgumentException>(
				() => new FFmpegVideoEncoder(null));

			Assert.That(ex.ParamName, Is.EqualTo("outputFilePath"));
		}

		[Test]
		public void Constructor_RejectsAWhitespaceOutputPath()
		{
			ArgumentException ex = Assert.Throws<ArgumentException>(
				() => new FFmpegVideoEncoder("   "));

			Assert.That(ex.ParamName, Is.EqualTo("outputFilePath"));
		}

		[Test]
		public void Constructor_SatisfiesTheMuxingEncoderSeam()
		{
			IMuxingEncoder encoder = new FFmpegVideoEncoder(
				Path.Combine(Path.GetTempPath(), "recording.mkv"));

			Assert.That(encoder, Is.InstanceOf<FFmpegVideoEncoder>());
			Assert.That(encoder, Is.AssignableTo<IVideoEncoder>());
		}

		[Test]
		public void InitializeAsync_FailsLoudly_WhenTheWrapperIsAbsent()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));

			FFmpegEnvironmentException ex = Assert.ThrowsAsync<FFmpegEnvironmentException>(
				() => encoder.InitializeAsync(VideoConfig(), CancellationToken.None).AsTask());

			Assert.That(ex.Message, Does.Contain("could not be loaded"));
		}

		[Test]
		public void InitializeWithAudio_FailsLoudly_WhenTheWrapperIsAbsent()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));
			var audio = new AudioEncoderConfig(48000, 2, AudioCodec.AAC, 192);

			FFmpegEnvironmentException ex = Assert.ThrowsAsync<FFmpegEnvironmentException>(
				() => encoder.InitializeAsync(VideoConfig(), audio, CancellationToken.None).AsTask());

			Assert.That(ex.Message, Does.Contain("could not be loaded"));
		}

		[Test]
		public void EncodeAsync_BeforeInitialize_ThrowsInvalidOperation()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));

			InvalidOperationException ex = Assert.ThrowsAsync<InvalidOperationException>(
				() => encoder.EncodeAsync(null, CancellationToken.None).AsTask());

			Assert.That(ex.Message, Is.EqualTo("Encoder is not initialized."));
		}

		[Test]
		public void EncodeAudioAsync_BeforeInitialize_ThrowsInvalidOperation()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));

			InvalidOperationException ex = Assert.ThrowsAsync<InvalidOperationException>(
				() => encoder.EncodeAudioAsync(null, CancellationToken.None).AsTask());

			Assert.That(ex.Message, Is.EqualTo("Encoder is not initialized."));
		}

		[Test]
		public void FinalizeAsync_BeforeInitialize_CompletesWithoutNative()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));

			Assert.DoesNotThrowAsync(() => encoder.FinalizeAsync(CancellationToken.None).AsTask());
		}

		[Test]
		public void DisposeAsync_IsIdempotent_AndGuardsLaterUse()
		{
			var encoder = new FFmpegVideoEncoder(Path.Combine(Path.GetTempPath(), "recording.mkv"));

			Assert.DoesNotThrowAsync(() => encoder.DisposeAsync().AsTask());
			Assert.DoesNotThrowAsync(() => encoder.DisposeAsync().AsTask());

			Assert.ThrowsAsync<ObjectDisposedException>(
				() => encoder.InitializeAsync(VideoConfig(), CancellationToken.None).AsTask());
			Assert.ThrowsAsync<ObjectDisposedException>(
				() => encoder.EncodeAsync(null, CancellationToken.None).AsTask());
		}
	}
}