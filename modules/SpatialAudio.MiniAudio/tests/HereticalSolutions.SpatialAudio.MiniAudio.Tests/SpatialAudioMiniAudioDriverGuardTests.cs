using System;
using System.Linq;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.SpatialAudio.MiniAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.MiniAudio.Tests
{
	/// <summary>
	/// Driver guard paths without the native library. The test output does
	/// not deploy libminiaudio (the tracked binary lives under lib/miniaudio
	/// in the repository and is consumer-deployed), so Initialize exercises
	/// the DllNotFoundException guard: it must report not-initialized and
	/// log a warning — never a fake success.
	/// </summary>
	[TestFixture]
	public class SpatialAudioMiniAudioDriverGuardTests
	{
		private SpatialAudioMiniAudioDriver driver;

		[SetUp]
		public void Setup()
		{
			driver = new SpatialAudioMiniAudioDriver();
		}

		[TearDown]
		public void TearDown()
		{
			driver.Dispose();
		}

		[Test]
		public void Info_ExposesExpectedSurface()
		{
			Assert.AreEqual("MiniAudio Spatial", driver.Info.Name);
			Assert.AreEqual("miniaudio spatial audio backend (3D sources, listener pose, attenuation + panning)", driver.Info.Description);
			CollectionAssert.Contains(driver.Info.SupportedPlatforms, "Linux");
			CollectionAssert.Contains(driver.Info.SupportedPlatforms, "Windows");
			CollectionAssert.Contains(driver.Info.SupportedPlatforms, "macOS");
			Assert.IsTrue(driver.Info.IsBundled);
		}

		[Test]
		public void Capabilities_PlaybackAndSpatial_WithoutHRTFOrOcclusion()
		{
			var caps = driver.Capabilities;
			Assert.IsTrue((caps & AudioDriverCapabilities.Playback) != 0);
			Assert.IsTrue((caps & AudioDriverCapabilities.Spatial) != 0);
			Assert.IsFalse((caps & AudioDriverCapabilities.HRTF) != 0);
			Assert.IsFalse((caps & AudioDriverCapabilities.Occlusion) != 0);
		}

		[Test]
		public void IsInitialized_FalseBeforeInitialize()
		{
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Initialize_WithoutNativeLibrary_ReturnsFalseStaysUninitializedAndLogsWarning()
		{
			var logger = new RecordingLogger();
			using var probe = new SpatialAudioMiniAudioDriver(logger);

			bool result = probe.Initialize(new AudioSettings());

			Assert.IsFalse(result);
			Assert.IsFalse(probe.IsInitialized);
			Assert.IsTrue(logger.Messages.Any(m => m.Contains("native library not loadable")));
		}

		[Test]
		public void Shutdown_BeforeInitialize_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Play_BeforeInitialize_ThrowsInvalidOperationException()
		{
			var buffer = driver.CreateBuffer(new byte[352800], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 352800
			});
			var source = driver.CreateSource(buffer);

			Assert.Throws<InvalidOperationException>(() => driver.Play(source));
		}

		[Test]
		public void Play_NullSource_ThrowsArgumentNullException()
		{
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
		}

		[Test]
		public void Play_ForeignSource_ThrowsArgumentException()
		{
			Assert.Throws<ArgumentException>(() => driver.Play(new StubSource(new StubBuffer(null, "foreign", default), "foreign")));
		}

		[Test]
		public void GlobalVolume_ClampsToUnitRange()
		{
			driver.GlobalVolume = 2f;
			Assert.AreEqual(1f, driver.GlobalVolume);

			driver.GlobalVolume = -1f;
			Assert.AreEqual(0f, driver.GlobalVolume);
		}

		[Test]
		public void EnumerateDevices_ReturnsSingleDefaultDevice()
		{
			var devices = driver.EnumerateDevices();

			Assert.AreEqual(1, devices.Count);
			Assert.AreEqual("miniaudio-default", devices[0].Id);
			Assert.AreEqual("MiniAudio Default Output", devices[0].Name);
			Assert.IsTrue(devices[0].IsDefault);
		}

		[Test]
		public void GetCapability_ReturnsSelfForDriverContracts_NullForForeignContracts()
		{
			Assert.AreSame(driver, driver.GetCapability<IAudioDriver>());
			Assert.AreSame(driver, driver.GetCapability<ISpatialAudioDriver>());
			Assert.AreSame(driver, driver.GetCapability<SpatialAudioMiniAudioDriver>());
			Assert.IsNull(driver.GetCapability<IVoice>());
		}

		[Test]
		public void VoiceCountAndUpdate_Contract()
		{
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.AreEqual(128, driver.MaxVoiceCount);
			Assert.DoesNotThrow(() => driver.Update(0.016f));
		}

		[Test]
		public void SpeedOfSound_DefaultsAndClamps()
		{
			Assert.AreEqual(343.3f, driver.SpeedOfSound);

			driver.SpeedOfSound = 0f;
			Assert.AreEqual(343.3f, driver.SpeedOfSound);

			driver.SpeedOfSound = 350f;
			Assert.AreEqual(350f, driver.SpeedOfSound);
		}

		[Test]
		public void Set3DSourcePosition_ForeignVoice_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => driver.Set3DSourcePosition(new StubVoice(new StubSource(new StubBuffer(null, "foreign", default), "foreign")), Vector3.One));
		}

		[Test]
		public void Set3DListenerPose_ForeignListener_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(new StubListener()));
		}
	}
}