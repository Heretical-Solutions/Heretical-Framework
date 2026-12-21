using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests
{
	/// <summary>
	/// Guard-path tests for the Resonance Audio driver: the full uninitialized
	/// surface, foreign-contract rejection, and the host-tolerant Initialize
	/// path. The test project deploys the tracked linux-x64 native next to the
	/// test assembly when present in this checkout; an audio device may or may
	/// not exist on the host, so Initialize is asserted for consistency and
	/// safety rather than for one specific outcome (the native/device-present
	/// playback behaviour lives in ResonanceAudioDriverDeviceTests, which
	/// clean-skips without the native or a device).
	/// </summary>
	public class ResonanceAudioDriverGuardTests
	{
		private static AudioSettings Settings() => new AudioSettings
		{
			SampleRate = 44100,
			BufferSize = 1024
		};

		[Test]
		public void Uninitialized_BufferCreation_IsRejected()
		{
			var driver = new ResonanceAudioDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 4 };
			var ex = Assert.Throws<InvalidOperationException>(
				() => driver.CreateBuffer(new byte[4], format));
			StringAssert.Contains("not initialized", ex.Message);
			Assert.Throws<InvalidOperationException>(() => driver.CreateBufferFromFile("missing.wav"));
			Assert.Throws<InvalidOperationException>(() => driver.CreateStreamingBuffer("missing.ogg"));
		}

		[Test]
		public void Uninitialized_Play_RejectsNullAndForeignSources()
		{
			var driver = new ResonanceAudioDriver();
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
			Assert.Throws<ArgumentNullException>(() => driver.PlayAt(null, Vector3.Zero));
			var foreign = Assert.Throws<ArgumentException>(() => driver.Play(new ForeignSource()));
			StringAssert.Contains("Not a Resonance source", foreign.Message);
			Assert.Throws<ArgumentException>(() => driver.PlayAt(new ForeignSource(), Vector3.One));
		}

		[Test]
		public void Uninitialized_CountsAndNoOps_AreSafe()
		{
			var driver = new ResonanceAudioDriver();
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.AreEqual(64, driver.MaxVoiceCount);
			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.DoesNotThrow(() => driver.DestroyBuffer(null));
			Assert.DoesNotThrow(() => driver.DestroyBuffer(new ForeignBuffer()));
		}

		[Test]
		public void Uninitialized_VolumeSpeedOfSound_HRTF_AreLocalOnly()
		{
			var driver = new ResonanceAudioDriver();
			driver.GlobalVolume = 2f;
			Assert.AreEqual(1f, driver.GlobalVolume);
			driver.GlobalVolume = -1f;
			Assert.AreEqual(0f, driver.GlobalVolume);
			driver.GlobalVolume = 0.5f;
			Assert.AreEqual(0.5f, driver.GlobalVolume);
			driver.SpeedOfSound = 400f;
			Assert.AreEqual(400f, driver.SpeedOfSound);
			driver.GlobalHRTFMode = HRTFMode.Forced;
			Assert.AreEqual(HRTFMode.Forced, driver.GlobalHRTFMode);
			Assert.IsFalse(driver.SupportsCustomHRTF, "Frozen upstream: no custom runtime HRTF");
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Uninitialized_CreateListener_SucceedsWithoutNative()
		{
			var driver = new ResonanceAudioDriver();
			var listener = driver.CreateListener();
			Assert.IsNotNull(listener);
			Assert.AreEqual("Resonance Listener", listener.Name);
			Assert.AreEqual(Vector3.Zero, listener.Position);
			Assert.AreEqual(Vector3.UnitZ, listener.Forward);
			Assert.AreEqual(Vector3.UnitY, listener.Up);
			Assert.DoesNotThrow(listener.Dispose);

			var pose = new Vector3(1f, 2f, 3f);
			var forward = new Vector3(0f, 0f, 1f);
			var up = new Vector3(0f, 1f, 0f);
			var positioned = driver.CreateListener(pose, forward, up);
			Assert.AreEqual(pose, positioned.Position);
			Assert.AreEqual(forward, positioned.Forward);
			Assert.AreEqual(up, positioned.Up);
			Assert.DoesNotThrow(positioned.Dispose);
		}

		[Test]
		public void Uninitialized_CreateSource_RejectsForeignBuffer()
		{
			var driver = new ResonanceAudioDriver();
			var ex = Assert.Throws<ArgumentException>(() => driver.CreateSource(new ForeignBuffer()));
			StringAssert.Contains("another driver", ex.Message);
		}

		[Test]
		public void Uninitialized_SpatialSetters_RejectForeignVoice()
		{
			var driver = new ResonanceAudioDriver();
			var voice = new ForeignVoice();
			var ex = Assert.Throws<ArgumentException>(
				() => driver.Set3DSourcePosition(voice, Vector3.One));
			StringAssert.Contains("not a Resonance voice", ex.Message);
			Assert.Throws<ArgumentException>(() => driver.Set3DSourceVelocity(voice, Vector3.One));
			// Frozen-upstream no-ops: attenuation/min-max/distance/per-voice HRTF are
			// accepted for any voice (source behavior, preserved) and never touch the native.
			Assert.DoesNotThrow(() => driver.Set3DSourceAttenuation(voice, DistanceModel.Inverse, 1f));
			Assert.DoesNotThrow(() => driver.Set3DSourceMinMaxDistance(voice, 1f, 100f));
			Assert.DoesNotThrow(() => driver.Set3DSourceDoppler(voice, 1f));
			Assert.DoesNotThrow(() => driver.SetVoiceHRTF(voice, HRTFMode.Auto));
			Assert.DoesNotThrow(() => driver.SetVoiceHRTFParams(voice, new HRTFParams()));
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(null), "A null listener is an early no-op");
		}

		[Test]
		public void Uninitialized_EnumerateDevices_ReturnsSdlSinkDescriptor()
		{
			var driver = new ResonanceAudioDriver();
			var devices = driver.EnumerateDevices();
			Assert.AreEqual(1, devices.Count);
			Assert.AreEqual("resonance-sdl-sink", devices[0].Id);
			Assert.AreEqual("Resonance Audio (SDL2 sink)", devices[0].Name);
			Assert.IsTrue(devices[0].IsDefault);
		}

		[Test]
		public void Uninitialized_GetCapability_SurfaceIsTruthful()
		{
			var driver = new ResonanceAudioDriver();
			Assert.IsNotNull(driver.GetCapability<IAudioDriver>());
			Assert.IsNotNull(driver.GetCapability<IAudioPlaybackDriver>());
			Assert.IsNotNull(driver.GetCapability<ISpatialAudioDriver>());
			Assert.IsNotNull(driver.GetCapability<IHRTFDriver>());
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "Frozen upstream: no occlusion support");
			Assert.IsNull(driver.GetCapability<string>());
		}

		[Test]
		public void Initialize_IsSafeAndConsistent_OnAnyHost()
		{
			var logger = new RecordingLogger();
			var driver = new ResonanceAudioDriver(logger);
			bool initialized = false;
			Assert.DoesNotThrow(() => { initialized = driver.Initialize(Settings()); });
			Assert.AreEqual(initialized, driver.IsInitialized);
			Assert.IsNotEmpty(logger.Messages, "Every Initialize path logs diagnostics");
			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.IsFalse(driver.IsInitialized);
			Assert.DoesNotThrow(() => driver.Initialize(Settings()), "Retry after shutdown is safe");
			driver.Shutdown();
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.IsFalse(driver.IsInitialized);
		}
	}
}