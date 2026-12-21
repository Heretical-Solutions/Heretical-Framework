using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class RecordingConfigurationTests
	{
		[Test]
		public void Valid_DefaultVideo_Passes()
		{
			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv");

			Assert.That(cfg.Validate(null, out string reason), Is.True, reason);
		}

		[Test]
		public void EmptyPath_Fails()
		{
			var cfg = RecordingConfiguration.CreateDefault("");

			Assert.That(cfg.Validate(null, out string reason), Is.False);
			Assert.That(reason, Is.Not.Empty);
		}

		[Test]
		public void VideoAudio_RequiresAudioSource()
		{
			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv", RecordingMode.VideoAudio);
			cfg.Audio.Source = AudioSourceKind.None;

			Assert.That(cfg.Validate(null, out string reason), Is.False);
			Assert.That(reason, Does.Contain("Audio source is None"));
		}

		[Test]
		public void VideoAudio_WithAudioSource_Passes()
		{
			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv", RecordingMode.VideoAudio);
			cfg.Audio.Source = AudioSourceKind.GameAudio;

			Assert.That(cfg.Validate(null, out string reason), Is.True, reason);
		}

		[Test]
		public void CapabilityCheck_RejectsUnavailableCodec()
		{
			var caps = new RecordingCapabilities
			{
				IsSupported = true,
				CanCaptureScreen = true,
				Codecs = new[] { VideoCodec.VP9 },
				Modes = new[] { RecordingMode.VideoOnly },
			};

			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv");
			cfg.Video.Codec = VideoCodec.H264; // not in caps

			Assert.That(cfg.Validate(caps, out string reason), Is.False);
			Assert.That(reason, Does.Contain("not available"));
		}

		[Test]
		public void CapabilityCheck_RejectsAudioModeWhenNoAudio()
		{
			var caps = new RecordingCapabilities
			{
				IsSupported = true,
				CanCaptureScreen = true,
				CanCaptureAudio = false,
				Codecs = new[] { VideoCodec.VP9 },
				Modes = new[] { RecordingMode.VideoOnly },
			};

			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv", RecordingMode.VideoAudio);

			Assert.That(cfg.Validate(caps, out string reason), Is.False);
			Assert.That(reason, Does.Contain("audio capture is not available"));
		}

		[Test]
		public void CapabilityCheck_AcceptsMatchingConfig()
		{
			var caps = new RecordingCapabilities
			{
				IsSupported = true,
				CanCaptureScreen = true,
				CanCaptureAudio = true,
				Codecs = new[] { VideoCodec.VP9 },
				Modes = new[] { RecordingMode.VideoOnly, RecordingMode.VideoAudio },
			};

			var cfg = RecordingConfiguration.CreateDefault("/tmp/out.mkv", RecordingMode.VideoAudio);
			cfg.Audio.Source = AudioSourceKind.GameAudio;

			Assert.That(cfg.Validate(caps, out string reason), Is.True, reason);
		}
	}
}
