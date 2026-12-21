using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.MiniAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests
{
	/// <summary>
	/// Driver guard paths without the native library. The test output does
	/// not deploy libminiaudio (the tracked binary lives under lib/miniaudio
	/// in the repository and is consumer-deployed), so Initialize exercises
	/// the DllNotFoundException guard: it must report not-initialized and
	/// log a warning — never a fake success.
	/// </summary>
	[TestFixture]
	public class MiniAudioDriverGuardTests
	{
		private MiniAudioDriver driver;

		[SetUp]
		public void Setup()
		{
			driver = new MiniAudioDriver();
		}

		[TearDown]
		public void TearDown()
		{
			driver.Dispose();
		}

		[Test]
		public void Info_ExposesExpectedSurface()
		{
			Assert.AreEqual("MiniAudio", driver.Info.Name);
			Assert.AreEqual("MiniAudio backend (native probe-based)", driver.Info.Description);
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
			using var probe = new MiniAudioDriver(logger);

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
			Assert.Throws<ArgumentException>(() => driver.Play(new StubSource()));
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
			Assert.AreSame(driver, driver.GetCapability<MiniAudioDriver>());
			Assert.IsNull(driver.GetCapability<IVoice>());
		}

		[Test]
		public void VoiceCountAndUpdate_Contract()
		{
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.AreEqual(128, driver.MaxVoiceCount);
			Assert.DoesNotThrow(() => driver.Update(0.016f));
		}
	}
}