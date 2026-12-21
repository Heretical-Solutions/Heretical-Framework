using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.SteamAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SteamAudio.Tests
{
	/// <summary>
	/// Guard-path tests for the Steam Audio driver: the full uninitialized surface,
	/// foreign-contract rejection, and the host-tolerant Initialize path. The test
	/// project references the driver as a project reference; the phonon native ships
	/// through the declared SteamAudio.NET.Natives runtimes asset and an audio device
	/// may or may not exist on the host, so Initialize is asserted for consistency
	/// and safety rather than for one specific outcome (the device-present playback
	/// behaviour lives in SteamAudioDriverDeviceTests, which clean-skips without a device).
	/// </summary>
	public class SteamAudioDriverGuardTests
	{
		private static AudioSettings Settings() => new AudioSettings
		{
			SampleRate = 44100,
			BufferSize = 1024
		};

		[Test]
		public void Uninitialized_BufferCreation_IsRejected()
		{
			var driver = new SteamAudioDriver();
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
			var driver = new SteamAudioDriver();
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
			Assert.Throws<ArgumentNullException>(() => driver.PlayAt(null, Vector3.Zero));
			var foreign = Assert.Throws<ArgumentException>(() => driver.Play(new ForeignSource()));
			StringAssert.Contains("Not a SteamAudio source", foreign.Message);
			Assert.Throws<ArgumentException>(() => driver.PlayAt(new ForeignSource(), Vector3.One));
		}

		[Test]
		public void Uninitialized_CountsAndNoOps_AreSafe()
		{
			var driver = new SteamAudioDriver();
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
			var driver = new SteamAudioDriver();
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
			Assert.IsTrue(driver.SupportsCustomHRTF);
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Uninitialized_CreateListener_SucceedsWithoutNative()
		{
			var driver = new SteamAudioDriver();
			var listener = driver.CreateListener();
			Assert.IsNotNull(listener);
			Assert.AreEqual("Steam Audio Listener", listener.Name);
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
			var driver = new SteamAudioDriver();
			var ex = Assert.Throws<ArgumentException>(() => driver.CreateSource(new ForeignBuffer()));
			StringAssert.Contains("another driver", ex.Message);
		}

		[Test]
		public void Uninitialized_SpatialSetters_RejectForeignVoice()
		{
			var driver = new SteamAudioDriver();
			var voice = new ForeignVoice();
			var ex = Assert.Throws<ArgumentException>(
				() => driver.Set3DSourcePosition(voice, Vector3.One));
			StringAssert.Contains("not a SteamAudio voice", ex.Message);
			Assert.Throws<ArgumentException>(() => driver.Set3DSourceVelocity(voice, Vector3.One));
			Assert.Throws<ArgumentException>(() => driver.SetVoiceHRTF(voice, HRTFMode.Auto));
			Assert.Throws<ArgumentException>(() => driver.SetVoiceHRTFParams(voice, new HRTFParams()));
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(null), "A null listener is an early no-op");
		}

		[Test]
		public void Uninitialized_EnumerateDevices_ReturnsSdlSinkDescriptor()
		{
			var driver = new SteamAudioDriver();
			var devices = driver.EnumerateDevices();
			Assert.AreEqual(1, devices.Count);
			Assert.AreEqual("steamaudio-sdl-sink", devices[0].Id);
			Assert.IsTrue(devices[0].IsDefault);
		}

		[Test]
		public void Uninitialized_GetCapability_SurfaceIsTruthful()
		{
			var driver = new SteamAudioDriver();
			Assert.IsNotNull(driver.GetCapability<IAudioDriver>());
			Assert.IsNotNull(driver.GetCapability<IAudioPlaybackDriver>());
			Assert.IsNotNull(driver.GetCapability<ISpatialAudioDriver>());
			Assert.IsNotNull(driver.GetCapability<IHRTFDriver>());
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "No occlusion support (Simulator integration is future work)");
			Assert.IsNull(driver.GetCapability<string>());
		}

		[Test]
		public void Initialize_IsSafeAndConsistent_OnAnyHost()
		{
			var logger = new RecordingLogger();
			var driver = new SteamAudioDriver(logger);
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