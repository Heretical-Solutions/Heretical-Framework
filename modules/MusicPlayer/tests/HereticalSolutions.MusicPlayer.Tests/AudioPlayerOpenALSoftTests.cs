using System;
using System.IO;
using System.Text;
using HereticalSolutions.MusicPlayer.Audio;
using HereticalSolutions.MusicPlayer.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.MusicPlayer.Tests
{
	/// <summary>
	/// Integration suite for the OpenAL-Soft-backed player. Every test skips
	/// cleanly (Assert.Pass) when the host has no native OpenAL library or no
	/// usable device, so the suite stays green on headless hosts (the pattern
	/// the landed Audio.Drivers.OpenALSoft integration tests use). When a
	/// device is available the full state machine is exercised against a
	/// synthesized WAV payload.
	/// </summary>
	[TestFixture]
	public class AudioPlayerOpenALSoftTests
	{
		private const int SampleRate = 44100;

		private const int Channels = 2;

		private const int OneSecondFrames = SampleRate; // 1 s stereo 16-bit.

		private RecordingLogger logger;

		private AudioPlayerOpenALSoft player;

		private string tempDirectory;

		private string wavPath;

		[SetUp]
		public void Setup()
		{
			logger = new RecordingLogger();

			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"musicplayer-player-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDirectory);

			wavPath = Path.Combine(tempDirectory, "tone.wav");
			WriteOneSecondStereoWav(wavPath);

			// The constructor loads the native OpenAL library; on a host
			// without one it throws — treat that as "skip everything".
			try
			{
				player = new AudioPlayerOpenALSoft(logger);
			}
			catch (Exception)
			{
				player = null;
			}

			if (player != null && !player.Initialize())
			{
				player.Dispose();
				player = null; // Native library present but no usable context/device.
			}
		}

		[TearDown]
		public void TearDown()
		{
			player?.Dispose();

			if (Directory.Exists(tempDirectory))
			{
				Directory.Delete(tempDirectory, true);
			}
		}

		private void SkipIfNoDevice()
		{
			if (player == null)
			{
				Assert.Pass("No native OpenAL library or audio device available — skipping");
			}
		}

		private static void WriteOneSecondStereoWav(string path)
		{
			short[] samples = new short[OneSecondFrames * Channels];

			for (int frame = 0; frame < OneSecondFrames; frame++)
			{
				short sample = (short)(8000 * Math.Sin(2.0 * Math.PI * 440 * frame / SampleRate));

				samples[frame * Channels] = sample;
				samples[frame * Channels + 1] = sample;
			}

			byte[] pcm = new byte[samples.Length * 2];

			for (int i = 0; i < samples.Length; i++)
			{
				pcm[i * 2] = (byte)(samples[i] & 0xFF);
				pcm[i * 2 + 1] = (byte)((samples[i] >> 8) & 0xFF);
			}

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(36 + pcm.Length);
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)1);
				writer.Write((short)Channels);
				writer.Write(SampleRate);
				writer.Write(SampleRate * Channels * 2);
				writer.Write((short)(Channels * 2));
				writer.Write((short)16);

				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(pcm.Length);
				writer.Write(pcm);
			}
		}

		[Test]
		public void InitializedPlayer_StartsInIdleState()
		{
			SkipIfNoDevice();

			Assert.That(player.IsPlaying, Is.False);
			Assert.That(player.IsPaused, Is.False);
			Assert.That(player.CurrentPosition, Is.EqualTo(0f));
			Assert.That(player.TotalDuration, Is.EqualTo(0f));
			Assert.That(player.CurrentFilePath, Is.Null);
			Assert.That(player.FullWaveformData.Length, Is.EqualTo(0));
			Assert.That(player.FFTData.Length, Is.EqualTo(512));
			Assert.That(player.FFTSize, Is.EqualTo(1024));
		}

		[Test]
		public void LoadAudioFile_Wav_SetsDurationPathAndFullWaveform()
		{
			SkipIfNoDevice();

			Assert.That(player.LoadAudioFile(wavPath), Is.True);

			Assert.That(player.CurrentFilePath, Is.EqualTo(wavPath));
			Assert.That(player.TotalDuration, Is.EqualTo(1f).Within(0.01));

			// ExtractFullWaveformData keeps every channel sample: 1 s stereo = 88200.
			Assert.That(player.FullWaveformData.Length, Is.EqualTo(OneSecondFrames * Channels));

			foreach (float value in player.FullWaveformData)
			{
				Assert.That(value, Is.InRange(-1f, 1f));
			}
		}

		[Test]
		public void LoadAudioFile_UnsupportedExtension_ReturnsFalseAndLogs()
		{
			SkipIfNoDevice();

			string textPath = Path.Combine(tempDirectory, "not-audio.txt");
			File.WriteAllText(textPath, "hello");

			Assert.That(player.LoadAudioFile(textPath), Is.False);

			Assert.That(logger.Messages, Has.Some.Contains("Unsupported audio format"));
		}

		[Test]
		public void LoadAudioFile_MissingWavFile_ReturnsFalseAndLogs()
		{
			SkipIfNoDevice();

			string missing = Path.Combine(tempDirectory, "missing.wav");

			Assert.That(player.LoadAudioFile(missing), Is.False);

			Assert.That(logger.Messages, Has.Some.Contains("Error decoding audio file"));
		}

		[Test]
		public void PlayPauseStop_FollowTheContractedStateTransitions()
		{
			SkipIfNoDevice();

			player.LoadAudioFile(wavPath);

			player.Play();

			Assert.That(player.IsPlaying, Is.True);
			Assert.That(player.IsPaused, Is.False);

			player.Pause();

			Assert.That(player.IsPlaying, Is.False);
			Assert.That(player.IsPaused, Is.True);

			player.Stop();

			Assert.That(player.IsPlaying, Is.False);
			Assert.That(player.IsPaused, Is.False);
			Assert.That(player.CurrentPosition, Is.EqualTo(0f));
		}

		[Test]
		public void SeekTo_OnNeverPlayedSource_DoesNotSurfaceInCurrentPosition_QuirkPinned()
		{
			SkipIfNoDevice();

			// Carried source quirk (disclosed in the dossier): the
			// CurrentPosition getter returns the managed stoppedPosition only
			// when the source state is Stopped; a freshly generated source is
			// Initial, and OpenAL Soft reads AL_SEC_OFFSET back as 0 for an
			// unplayed source even after it has been set (verified on the
			// verification host: the property set succeeds without error, but
			// the readback stays 0). SeekTo therefore does not surface through
			// CurrentPosition on a never-played source; the seek offset is
			// applied as the start offset of the next Play (playback timing is
			// host-dependent and not asserted here).
			player.LoadAudioFile(wavPath);

			player.SeekTo(0.5f);

			Assert.That(player.CurrentPosition, Is.EqualTo(0f));
			Assert.That(logger.Messages, Is.Empty);
		}

		[Test]
		public void SeekTo_WithoutLoadedFile_ReturnsEarlyWithoutThrowing()
		{
			SkipIfNoDevice();

			Assert.DoesNotThrow(() => player.SeekTo(0.5f));

			Assert.That(player.CurrentPosition, Is.EqualTo(0f));
		}

		[Test]
		public void Volume_ClampsToUnitInterval()
		{
			SkipIfNoDevice();

			player.Volume = 2.0f;

			Assert.That(player.Volume, Is.EqualTo(1f).Within(0.0001));

			player.Volume = -1.0f;

			Assert.That(player.Volume, Is.EqualTo(0f).Within(0.0001));

			player.Volume = 0.25f;

			Assert.That(player.Volume, Is.EqualTo(0.25f).Within(0.0001));
		}

		[Test]
		public void FFTSize_NonPowerOfTwo_LogsErrorAndKeepsCurrentSize()
		{
			SkipIfNoDevice();

			player.FFTSize = 1000;

			Assert.That(logger.Messages, Has.Some.Contains("FFT size must be a power of 2"));

			Assert.That(player.FFTSize, Is.EqualTo(1024));
			Assert.That(player.FFTData.Length, Is.EqualTo(512));
		}

		[Test]
		public void FFTSize_PowerOfTwo_RebuildsAnalyzerAndSpectrum()
		{
			SkipIfNoDevice();

			player.FFTSize = 2048;

			Assert.That(player.FFTSize, Is.EqualTo(2048));
			Assert.That(player.FFTData.Length, Is.EqualTo(1024));
		}

		[Test]
		public void GetWaveformData_NoLoadedFile_ReturnsNull()
		{
			SkipIfNoDevice();

			Assert.That(player.GetWaveformData(100), Is.Null);
		}

		[Test]
		public void GetWaveformData_LoadedFile_ReturnsRequestedCountInRange()
		{
			SkipIfNoDevice();

			player.LoadAudioFile(wavPath);

			float[] waveform = player.GetWaveformData(100);

			Assert.That(waveform, Is.Not.Null);
			Assert.That(waveform.Length, Is.EqualTo(100));

			foreach (float value in waveform)
			{
				Assert.That(value, Is.InRange(0f, 1f));
			}
		}

		[Test]
		public void UpdateFrequencyData_AfterLoad_ProducesFiniteSpectrum()
		{
			SkipIfNoDevice();

			player.LoadAudioFile(wavPath);
			player.UpdateFrequencyData();

			Assert.That(player.FFTData.Length, Is.EqualTo(512));

			foreach (float value in player.FFTData)
			{
				Assert.That(float.IsNaN(value), Is.False);
				Assert.That(float.IsInfinity(value), Is.False);
				Assert.That(value, Is.InRange(0f, 1f));
			}
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			SkipIfNoDevice();

			player.Dispose();
			player.Dispose();

			Assert.Pass("Double dispose did not throw");
		}
	}
}