using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests
{
	/// <summary>
	/// Integration tests for the Resonance Audio (Frozen) driver. Re-hosts the
	/// source fixture (Assets/Scripts/Framework/Audio.Tests/Integration/
	/// SoLoudSteamResonanceTests.cs, ResonanceAudioDriverTests) with its
	/// skip-if-unavailable pattern, extended with authored coverage of the
	/// push-model pipeline, the buffer conversion paths, and the spatial
	/// setters. Skips cleanly when the frozen native binary is not deployed
	/// next to the test output or no audio device exists for the driver's
	/// private SDL2 sink.
	/// </summary>
	[TestFixture]
	public class ResonanceAudioDriverDeviceTests
	{
		private ResonanceAudioDriver driver;

		[SetUp]
		public void Setup()
		{
			ResonanceAudioDriverRegistration.Register();
			driver = new ResonanceAudioDriver();
			if (!driver.Initialize(new AudioSettings()))
			{
				driver = null;
				Assert.Pass("Resonance Audio native library absent (frozen, not shipped) — skipping");
			}
		}

		[TearDown]
		public void TearDown() => driver?.Dispose();

		private void SkipIfNoDriver()
		{
			if (driver == null || !driver.IsInitialized)
				Assert.Pass("Resonance Audio not initialized — skipping");
		}

		private IBuffer OneSecondMono16()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 44100 * 2 };
			return driver.CreateBuffer(new byte[format.DataSize], format, "test");
		}

		// ──────────── Re-hosted source fixture ────────────

		[Test]
		public void Info_HasExpectedName()
		{
			SkipIfNoDriver();
			Assert.AreEqual("Resonance Audio (Frozen)", driver.Info.Name);
		}

		[Test]
		public void Capabilities_HrtfAdvertisedOnlyWhenActive()
		{
			SkipIfNoDriver();
			var caps = driver.Capabilities;
			Assert.IsTrue((caps & AudioDriverCapabilities.HRTF) != 0);
		}

		// ──────────── Buffer conversion paths ────────────

		[Test]
		public void CreateBuffer_RawPcm16_ComputesDuration()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);
			Assert.AreEqual(BufferState.Ready, buffer.State);
			Assert.AreEqual(driver, buffer.Owner);
			Assert.AreEqual("test", buffer.Name);
			Assert.IsFalse(buffer.IsStreaming);
			driver.DestroyBuffer(buffer);
			Assert.AreEqual(BufferState.Failed, buffer.State);
		}

		[Test]
		public void CreateBuffer_RawPcm32_DecodesFloatPath()
		{
			SkipIfNoDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 32, DataSize = 44100 * 4 };
			var pcm = new float[44100];
			for (int i = 0; i < pcm.Length; i++)
				pcm[i] = 0.5f;
			var bytes = new byte[pcm.Length * 4];
			Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
			var buffer = driver.CreateBuffer(bytes, format, "float32");
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_StereoDownmixesToMono()
		{
			SkipIfNoDriver();
			// 44100 stereo frames of 16-bit PCM: the binaural path is mono-in,
			// so the buffer downmixes to 44100 mono samples (1.0 s).
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "stereo");
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_48kResamplesTo44100()
		{
			SkipIfNoDriver();
			// 48000 mono samples at 48 kHz linearly resample to 44100 samples (1.0 s).
			var format = new BufferFormat { SampleRate = 48000, Channels = 1, BitDepth = 16, DataSize = 48000 * 2 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "48k");
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.01);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_EmptyInput_HasZeroDuration()
		{
			SkipIfNoDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 0 };
			var buffer = driver.CreateBuffer(new byte[0], format, "empty");
			Assert.AreEqual(0.0, buffer.Duration.TotalSeconds, 0.001);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_DefaultName_WhenNull()
		{
			SkipIfNoDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 44100 * 2 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, null);
			Assert.AreEqual("ResonanceBuffer", buffer.Name);
			driver.DestroyBuffer(buffer);
		}

		// ──────────── Voice lifecycle ────────────

		[Test]
		public void Play_Pause_Resume_Stop()
		{
			SkipIfNoDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 176400 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "sine");
			var source = driver.CreateSource(buffer, "sine");

			var voice = driver.Play(source, null);
			Assert.IsTrue(voice.IsPlaying);

			voice.Pause();
			Assert.IsTrue(voice.IsPaused);

			voice.Resume();
			Assert.IsTrue(voice.IsPlaying);

			voice.Stop();
			Assert.IsTrue(voice.IsStopped);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Play_RejectsForeignSource()
		{
			SkipIfNoDriver();
			var foreign = new ForeignSource();
			var ex = Assert.Throws<ArgumentException>(() => driver.Play(foreign));
			StringAssert.Contains("Not a Resonance source", ex.Message);
		}

		[Test]
		public void Play_Overrides_ApplyVolumePitchAndLoopMode()
		{
			SkipIfNoDriver();
			// 1024 mono samples = exactly two 512-frame pushes; a loop-mode voice
			// wraps the cursor at buffer end instead of stopping.
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 1024 * 2 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "loop");
			var source = driver.CreateSource(buffer, "src");
			source.DefaultVolume = 0.8f;

			var voice = driver.Play(source, new VoicePlaybackSettings
			{
				Volume = 0.5f,
				Pitch = 1.5f,
				Mode = PlaybackMode.Loop
			});
			Assert.AreEqual(0.5f, voice.Volume, 0.0001f);
			Assert.AreEqual(1.5f, voice.Pitch, 0.0001f);
			Assert.IsTrue(voice.IsPlaying);

			// Pump past one buffer length: OneShot would stop at frame 2; Loop must not.
			for (int i = 0; i < 5; i++)
				driver.Update(1f / 60f);
			Assert.IsTrue(voice.IsPlaying, "A loop-mode voice must wrap at buffer end, not stop");

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void PlayAt_SetsPosition_AndUpdateReapsFinishedVoice()
		{
			SkipIfNoDriver();
			// 1024 mono samples = exactly two 512-frame pushes.
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 1024 * 2 };
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "short");
			var source = driver.CreateSource(buffer, "short");

			var position = new Vector3(2f, 0f, 0f);
			var voice = driver.PlayAt(source, position, null);
			Assert.IsTrue(voice.IsPlaying);
			Assert.IsNotNull(voice.Position);
			Assert.AreEqual(position, voice.Position.Value);

			for (int i = 0; i < 3; i++)
				driver.Update(1f / 60f);

			Assert.AreEqual(0, driver.ActiveVoiceCount, "The finished voice must be reaped by Update");
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Voice_VolumeAndPitch_Clamp()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			var source = driver.CreateSource(buffer, "src");
			var voice = driver.Play(source, null);

			voice.Volume = 5f;
			Assert.AreEqual(1f, voice.Volume, 0.0001f);
			voice.Volume = -5f;
			Assert.AreEqual(0f, voice.Volume, 0.0001f);
			voice.Pitch = 0f;
			Assert.AreEqual(0.01f, voice.Pitch, 0.0001f);
			voice.Pitch = -1f;
			Assert.AreEqual(0.01f, voice.Pitch, 0.0001f);

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Voice_Seek_StopsVoiceRestartsAtOffset()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			var source = driver.CreateSource(buffer, "src");
			var voice = driver.Play(source, null);

			voice.Stop();
			Assert.IsTrue(voice.IsStopped);

			voice.Seek(0.5f);
			Assert.IsTrue(voice.IsPlaying, "Seeking a stopped voice restarts it (source behavior)");
			Assert.Greater(voice.ElapsedTime, 0.4f);
			Assert.Less(voice.ElapsedTime, 0.6f);
			Assert.Greater(voice.NormalizedTime, 0.4f);

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Voice_StopWithFade_IsImmediateStop()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			var source = driver.CreateSource(buffer, "src");
			var voice = driver.Play(source, null);
			voice.Stop(0.25f);
			Assert.IsTrue(voice.IsStopped);
			driver.DestroyBuffer(buffer);
		}

		// ──────────── Spatial surface ────────────

		[Test]
		public void Spatial_SettersOnPlayedVoice_AreSafe()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			var source = driver.CreateSource(buffer, "src");
			var voice = driver.Play(source, null);

			var position = new Vector3(1f, 2f, 3f);
			driver.Set3DSourcePosition(voice, position);
			Assert.AreEqual(position, voice.Position.Value);

			var velocity = new Vector3(0f, 0f, -1f);
			driver.Set3DSourceVelocity(voice, velocity);
			Assert.AreEqual(velocity, voice.Velocity.Value);

			Assert.DoesNotThrow(() => driver.Set3DSourceAttenuation(voice, DistanceModel.Inverse, 2f));
			Assert.DoesNotThrow(() => driver.Set3DSourceMinMaxDistance(voice, 1f, 50f));
			Assert.DoesNotThrow(() => driver.Set3DSourceDoppler(voice, 1.5f));

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void Spatial_ListenerPose_PushesHeadTransform()
		{
			SkipIfNoDriver();
			var listener = driver.CreateListener(
				new Vector3(1f, 2f, 3f),
				new Vector3(0f, 0f, 1f),
				new Vector3(0f, 1f, 0f));
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(listener));
			Assert.AreEqual(new Vector3(1f, 2f, 3f), listener.Position);
			listener.Dispose();
		}

		[Test]
		public void Spatial_GlobalVolume_PushesMasterVolume()
		{
			SkipIfNoDriver();
			driver.GlobalVolume = 0.25f;
			Assert.AreEqual(0.25f, driver.GlobalVolume, 0.0001f);
			driver.GlobalVolume = 1f;
		}

		[Test]
		public void Capability_Surface_OnInitializedDriver()
		{
			SkipIfNoDriver();
			Assert.IsNotNull(driver.GetCapability<IHRTFDriver>());
			Assert.IsNotNull(driver.GetCapability<ISpatialAudioDriver>());
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>());
			Assert.AreEqual(HRTFMode.Auto, driver.GlobalHRTFMode);
			Assert.IsFalse(driver.SupportsCustomHRTF);
			Assert.DoesNotThrow(() => driver.SetVoiceHRTF(null, HRTFMode.Auto));
			Assert.DoesNotThrow(() => driver.SetVoiceHRTFParams(null, new HRTFParams()));
		}

		[Test]
		public void Source_Template_Defaults()
		{
			SkipIfNoDriver();
			var buffer = OneSecondMono16();
			var source = (ResonanceSource)driver.CreateSource(buffer, "src");
			Assert.AreEqual(1f, source.DefaultVolume, 0.0001f);
			Assert.AreEqual(1f, source.DefaultPitch, 0.0001f);
			Assert.AreEqual(PlaybackMode.OneShot, source.DefaultPlaybackMode);
			Assert.AreEqual(1f, source.Spatial.MinDistance, 0.0001f);
			Assert.AreEqual(1000f, source.Spatial.MaxDistance, 0.0001f);
			Assert.AreEqual(DistanceModel.Inverse, source.Spatial.DistanceModel);
			CollectionAssert.IsEmpty(source.Tags);

			var voice = source.Play();
			Assert.IsTrue(voice.IsPlaying);
			voice.Stop();
			driver.DestroyBuffer(buffer);
		}
	}
}