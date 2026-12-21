using System;
using System.Numerics;
using HereticalSolutions.Audio;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SteamAudio.Tests
{
	/// <summary>
	/// Device-dependent Steam Audio driver behavior. Clean-skips exactly like the
	/// landed SDL2 driver fixture when the driver cannot initialize (no phonon
	/// native for the RID, or no audio device — the CI image is headless), so the
	/// suite stays deterministic everywhere. The phonon native resolves from the
	/// declared SteamAudio.NET.Natives package runtimes asset through the module's
	/// native resolver; on a device-present host this fixture also covers the
	/// buffer conversion paths (bit-depth decode, mono downmix, 44.1 kHz resample)
	/// and the spatial/HRTF surface on a played voice.
	/// </summary>
	[TestFixture]
	public class SteamAudioDriverDeviceTests
	{
		private SteamAudioDriver driver;

		private static AudioSettings Settings() => new AudioSettings
		{
			SampleRate = 44100,
			BufferSize = 1024
		};

		[SetUp]
		public void Setup()
		{
			SteamAudioDriverRegistration.Register();
			driver = new SteamAudioDriver();
			if (!driver.Initialize(Settings()))
			{
				driver = null;
				Assert.Pass("No phonon native or audio device available — skipping");
			}
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		[Test]
		public void Play_ReturnsPlayingVoice_StopStopsIt()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			var bytes = new byte[format.DataSize];
			IBuffer buffer = driver.CreateBuffer(bytes, format, "test");
			Assert.AreEqual("test", buffer.Name);
			Assert.AreEqual(BufferState.Ready, buffer.State);
			Assert.IsFalse(buffer.IsStreaming);

			ISource source = driver.CreateSource(buffer, "test");
			IVoice voice = driver.Play(source, null);
			Assert.IsTrue(voice.IsPlaying);
			Assert.AreEqual(1, driver.ActiveVoiceCount);

			voice.Stop();
			Assert.IsTrue(voice.IsStopped);
			driver.Update(0.016f);
			Assert.AreEqual(0, driver.ActiveVoiceCount, "Stopped voices are reaped on the next update");

			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void PlayAt_SetsVoicePosition()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			IBuffer buffer = driver.CreateBuffer(new byte[format.DataSize], format, "test");
			ISource source = driver.CreateSource(buffer, "test");

			var position = new Vector3(1f, 2f, 3f);
			IVoice voice = driver.PlayAt(source, position, null);
			Assert.AreEqual(position, voice.Position);

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void SpatialAndHRTF_Setters_OnPlayedVoice()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			IBuffer buffer = driver.CreateBuffer(new byte[format.DataSize], format, "test");
			ISource source = driver.CreateSource(buffer, "test");
			IVoice voice = driver.Play(source, null);

			var position = new Vector3(1f, 2f, 3f);
			var velocity = new Vector3(0.5f, 0f, 0f);
			driver.Set3DSourcePosition(voice, position);
			driver.Set3DSourceVelocity(voice, velocity);
			Assert.AreEqual(position, voice.Position);
			Assert.AreEqual(velocity, voice.Velocity);

			Assert.DoesNotThrow(() => driver.Set3DSourceAttenuation(voice, DistanceModel.Linear, 2f));
			Assert.DoesNotThrow(() => driver.Set3DSourceMinMaxDistance(voice, 0.5f, 50f));
			Assert.DoesNotThrow(() => driver.Set3DSourceDoppler(voice, 1.5f));

			var listener = driver.CreateListener();
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(listener));
			listener.Dispose();

			driver.GlobalHRTFMode = HRTFMode.Off;
			Assert.AreEqual(HRTFMode.Off, driver.GlobalHRTFMode);
			Assert.DoesNotThrow(() => driver.SetVoiceHRTF(voice, HRTFMode.Forced));
			Assert.DoesNotThrow(() => driver.SetVoiceHRTFParams(voice, new HRTFParams { EnableElevation = true }));

			driver.SpeedOfSound = 343f;
			Assert.AreEqual(343f, driver.SpeedOfSound);

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void VoiceVolumeAndPitch_AreClamped()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			IBuffer buffer = driver.CreateBuffer(new byte[format.DataSize], format, "test");
			ISource source = driver.CreateSource(buffer, "test");
			IVoice voice = driver.Play(source, null);

			voice.Volume = 2f;
			Assert.AreEqual(1f, voice.Volume);
			voice.Volume = -1f;
			Assert.AreEqual(0f, voice.Volume);
			voice.Volume = 0.5f;
			Assert.AreEqual(0.5f, voice.Volume);

			voice.Pitch = 0f;
			Assert.AreEqual(0.01f, voice.Pitch);
			voice.Pitch = 2f;
			Assert.AreEqual(2f, voice.Pitch);

			Assert.AreEqual(1.0, voice.TotalDuration, 0.001, "One second of stereo 16-bit PCM downsamples to one second of mono");

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Update_RendersFramesAndSyncsStates()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			IBuffer buffer = driver.CreateBuffer(new byte[format.DataSize], format, "test");
			ISource source = driver.CreateSource(buffer, "test");
			IVoice voice = driver.Play(source, null);

			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.AreEqual(1, driver.ActiveVoiceCount);
			Assert.Greater(voice.ElapsedTime, 0f);

			voice.Stop();
			driver.Update(0.016f);
			Assert.AreEqual(0, driver.ActiveVoiceCount);

			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Buffer_ConversionPaths_DownmixResampleAndBitDepths()
		{
			// 16-bit stereo, one second: downmix to mono keeps the duration.
			var stereo16 = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			var b1 = driver.CreateBuffer(new byte[stereo16.DataSize], stereo16, "stereo16");
			Assert.AreEqual(1.0, b1.Duration.TotalSeconds, 0.001);

			// 8-bit mono, one second of unsigned bytes.
			var mono8 = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 8, DataSize = 44100 };
			var b2 = driver.CreateBuffer(new byte[mono8.DataSize], mono8, "mono8");
			Assert.AreEqual(1.0, b2.Duration.TotalSeconds, 0.001);

			// 32-bit float stereo, one second.
			var float32 = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 32, DataSize = 44100 * 2 * 4 };
			var b3 = driver.CreateBuffer(new byte[float32.DataSize], float32, "float32");
			Assert.AreEqual(1.0, b3.Duration.TotalSeconds, 0.001);

			// 48 kHz stereo, two seconds: linear resample to 44.1 kHz keeps the
			// wall-clock duration (2.0 s); without resampling it would be 2.1768 s.
			var resampled = new BufferFormat { SampleRate = 48000, Channels = 2, BitDepth = 16, DataSize = 96000 * 2 * 2 };
			var b4 = driver.CreateBuffer(new byte[resampled.DataSize], resampled, "resampled");
			Assert.AreEqual(2.0, b4.Duration.TotalSeconds, 0.001);

			// Empty input: zero-duration buffer, no throw.
			var empty = driver.CreateBuffer(Array.Empty<byte>(), new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 0 }, "empty");
			Assert.AreEqual(0.0, empty.Duration.TotalSeconds);

			driver.DestroyBuffer(b1);
			driver.DestroyBuffer(b2);
			driver.DestroyBuffer(b3);
			driver.DestroyBuffer(b4);
			driver.DestroyBuffer(empty);
		}
	}
}