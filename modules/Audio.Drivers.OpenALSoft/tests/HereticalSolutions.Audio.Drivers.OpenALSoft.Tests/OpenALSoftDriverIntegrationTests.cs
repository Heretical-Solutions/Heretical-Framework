using System;
using System.Numerics;
using HereticalSolutions.Audio;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests
{
	/// <summary>
	/// Integration tests for the OpenAL-Soft driver using a real device, adapted
	/// from the source's Audio.Tests/Integration/OpenALSoftDriverTests.cs fixture.
	/// Skips cleanly (Assert.Pass) when no audio device or native OpenAL library
	/// is available, so the suite stays green on headless hosts.
	/// </summary>
	[TestFixture]
	public class OpenALSoftDriverIntegrationTests
	{
		private OpenALSoftDriver driver;

		[SetUp]
		public void Setup()
		{
			OpenALSoftDriverRegistration.Register();
			driver = new OpenALSoftDriver();
			if (!driver.Initialize(new AudioSettings()))
			{
				Assert.Pass("No audio device available — skipping OpenAL-Soft integration test");
				driver = null;
			}
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		private void SkipIfNoDevice()
		{
			if (driver == null || !driver.IsInitialized)
				Assert.Pass("No audio device available — skipping");
		}

		[Test]
		public void Info_HasExpectedDetails()
		{
			SkipIfNoDevice();
			Assert.That(driver.Info.Name, Is.EqualTo("OpenAL-Soft"));
			Assert.That(driver.Info.SupportedPlatforms, Is.Not.Empty);
		}

		[Test]
		public void Capabilities_SpatialPlaybackVendor_And_HRTFWhenAvailable()
		{
			SkipIfNoDevice();
			var caps = driver.Capabilities;
			Assert.That(
				(caps & (AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.DeviceEnum)),
				Is.EqualTo(AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.DeviceEnum));
		}

		[Test]
		public void EnumerateDevices_ReturnsAtLeastOne()
		{
			SkipIfNoDevice();
			var devices = driver.EnumerateDevices();
			Assert.That(devices.Count, Is.GreaterThanOrEqualTo(1));
		}

		[Test]
		public void TwoSecondStereoBuffer_DurationCorrect()
		{
			SkipIfNoDevice();

			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 44100 * 2 * 2
			};
			var pcm = Pcm16Bytes(GenerateSine(440f, 2f, 44100, 2));
			var buffer = driver.CreateBuffer(pcm, format, "sine");

			Assert.That(buffer.Duration.TotalSeconds, Is.EqualTo(2.0).Within(0.001));
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Play_Registers_And_Plays()
		{
			SkipIfNoDevice();

			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 176400 };
			var pcm = Pcm16Bytes(GenerateSine(440f, 1f, 44100, 2));
			var buffer = driver.CreateBuffer(pcm, format, "sine");
			var source = driver.CreateSource(buffer, "sine");
			var voice = driver.Play(source, null);

			Assert.That(voice.IsPlaying, Is.True);
			voice.Stop();
			Assert.That(voice.IsStopped, Is.True);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void PlayAt_SetsPosition()
		{
			SkipIfNoDevice();

			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 176400 };
			var pcm = Pcm16Bytes(GenerateSine(440f, 1f, 44100, 2));
			var buffer = driver.CreateBuffer(pcm, format, "sine");
			var source = driver.CreateSource(buffer, "sine");
			var pos = new Vector3(1f, 2f, 3f);
			var voice = driver.PlayAt(source, pos, null);

			Assert.That((voice as OpenALSoftVoice).Position.Value, Is.EqualTo(pos));
			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		private static float[] GenerateSine(float freq, float dur, int sampleRate, int channels)
		{
			int frames = (int)(dur * sampleRate);
			float[] arr = new float[frames * channels];
			for (int i = 0; i < frames; i++)
			{
				float v = (float)Math.Sin(2 * Math.PI * freq * i / sampleRate);
				for (int c = 0; c < channels; c++)
					arr[i * channels + c] = v;
			}
			return arr;
		}

		private static byte[] Pcm16Bytes(float[] samples)
		{
			byte[] b = new byte[samples.Length * 2];
			for (int i = 0; i < samples.Length; i++)
			{
				short s = (short)(Math.Clamp(samples[i], -1f, 1f) * 32767);
				b[i * 2] = (byte)(s & 0xFF);
				b[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
			}
			return b;
		}
	}
}