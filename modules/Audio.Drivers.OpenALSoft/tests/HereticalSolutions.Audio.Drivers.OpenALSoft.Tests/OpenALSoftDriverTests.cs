using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.OpenALSoft.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests
{
	/// <summary>
	/// Headless guard tests for the OpenAL-Soft driver: every path exercised here
	/// runs without an initialized device (the guards fire before any OpenAL call).
	/// Real playback requires a device and is covered by
	/// <see cref="OpenALSoftDriverIntegrationTests"/> (skip-clean when no device).
	/// </summary>
	[TestFixture]
	public class OpenALSoftDriverTests
	{
		private OpenALSoftDriver driver;

		[SetUp]
		public void SetUp()
		{
			driver = new OpenALSoftDriver();
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		[Test]
		public void Info_HasExpectedDetails()
		{
			Assert.That(driver.Info.Name, Is.EqualTo("OpenAL-Soft"));
			Assert.That(driver.Info.Description, Does.Contain("OpenAL-Soft"));
			Assert.That(driver.Info.SupportedPlatforms, Has.Length.EqualTo(4));
			Assert.That(driver.Info.SupportedPlatforms, Does.Contain("Windows"));
			Assert.That(driver.Info.SupportedPlatforms, Does.Contain("Linux"));
		}

		[Test]
		public void Capabilities_WithoutDevice_ReportPlaybackSpatialDeviceEnumWithoutHRTF()
		{
			AudioDriverCapabilities caps = driver.Capabilities;
			AudioDriverCapabilities expected =
				AudioDriverCapabilities.Playback |
				AudioDriverCapabilities.Spatial |
				AudioDriverCapabilities.DeviceEnum;

			Assert.That(caps & expected, Is.EqualTo(expected));
			Assert.That(caps & AudioDriverCapabilities.HRTF, Is.EqualTo(AudioDriverCapabilities.None));
		}

		[Test]
		public void IsInitialized_False_BeforeInitialize()
		{
			Assert.That(driver.IsInitialized, Is.False);
		}

		[Test]
		public void MaxVoiceCount_Is128()
		{
			Assert.That(driver.MaxVoiceCount, Is.EqualTo(128));
		}

		[Test]
		public void SupportsCustomHRTF_IsFalse()
		{
			Assert.That(driver.SupportsCustomHRTF, Is.False);
		}

		[Test]
		public void GlobalHRTFMode_DefaultsToAuto_AndIsSettable()
		{
			Assert.That(driver.GlobalHRTFMode, Is.EqualTo(HRTFMode.Auto));
			driver.GlobalHRTFMode = HRTFMode.Off;
			Assert.That(driver.GlobalHRTFMode, Is.EqualTo(HRTFMode.Off));
		}

		[Test]
		public void CreateBuffer_Uninitialized_Throws()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16 };
			Assert.Throws<InvalidOperationException>(
				() => driver.CreateBuffer(new byte[4], format, "guard"));
		}

		[Test]
		public void CreateBufferFromFile_Uninitialized_Throws()
		{
			Assert.Throws<InvalidOperationException>(
				() => driver.CreateBufferFromFile("missing.wav", "guard"));
		}

		[Test]
		public void CreateStreamingBuffer_Uninitialized_Throws()
		{
			Assert.Throws<InvalidOperationException>(
				() => driver.CreateStreamingBuffer("missing.wav", "guard"));
		}

		[Test]
		public void CreateSource_Uninitialized_Throws()
		{
			Assert.Throws<InvalidOperationException>(
				() => driver.CreateSource(new StubBuffer(), "guard"));
		}

		[Test]
		public void Play_NullSource_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
		}

		[Test]
		public void Play_ForeignSource_Throws()
		{
			Assert.Throws<ArgumentException>(() => driver.Play(new StubSource()));
		}

		[Test]
		public void PlayAt_NullSource_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => driver.PlayAt(null, Vector3.Zero));
		}

		[Test]
		public void Play_OpenALSoftSource_UninitializedDriver_ThrowsApiUnavailable()
		{
			// Voice creation guard: the source type-check passes, but the voice
			// constructor finds no OpenAL API (driver never initialized).
			var source = new OpenALSoftSource(driver, new StubBuffer());
			Assert.Throws<InvalidOperationException>(() => driver.Play(source));
		}

		[Test]
		public void DestroyBuffer_Null_IsNoOp()
		{
			Assert.DoesNotThrow(() => driver.DestroyBuffer(null));
		}

		[Test]
		public void EnumerateDevices_Uninitialized_ReturnsEmpty()
		{
			Assert.That(driver.EnumerateDevices(), Is.Empty);
		}

		[Test]
		public void GetDefaultDevice_Uninitialized_ReturnsDefaultInfo()
		{
			AudioDeviceInfo info = driver.GetDefaultDevice();
			Assert.That(info.Id, Is.Null);
			Assert.That(info.Name, Is.Null);
			Assert.That(info.IsDefault, Is.False);
		}

		[Test]
		public void SetDefaultDevice_Uninitialized_ReturnsFalse()
		{
			Assert.That(driver.SetDefaultDevice(new AudioDeviceInfo()), Is.False);
		}

		[Test]
		public void GlobalVolume_ClampsToUnitRange_WithoutDevice()
		{
			driver.GlobalVolume = 2.0f;
			Assert.That(driver.GlobalVolume, Is.EqualTo(1.0f));

			driver.GlobalVolume = -1.0f;
			Assert.That(driver.GlobalVolume, Is.EqualTo(0.0f));

			driver.GlobalVolume = 0.5f;
			Assert.That(driver.GlobalVolume, Is.EqualTo(0.5f));
		}

		[Test]
		public void SpeedOfSound_PersistsWithoutDevice()
		{
			driver.SpeedOfSound = 350.0f;
			Assert.That(driver.SpeedOfSound, Is.EqualTo(350.0f));
		}

		[Test]
		public void GetCapability_ReturnsSelfForImplementedFacets_AndNullOtherwise()
		{
			Assert.That(driver.GetCapability<ISpatialAudioDriver>(), Is.SameAs(driver));
			Assert.That(driver.GetCapability<IHRTFDriver>(), Is.SameAs(driver));
			Assert.That(driver.GetCapability<IDeviceEnumerationDriver>(), Is.SameAs(driver));
			Assert.That(driver.GetCapability<IOcclusionDriver>(), Is.Null);
		}

		[Test]
		public void CreateListener_Defaults_ToZeroPositionUnitAxes()
		{
			// Listener creation is safe uninitialized: the pose apply returns early.
			using IListener listener = driver.CreateListener();
			Assert.That(listener.Position, Is.EqualTo(Vector3.Zero));
			Assert.That(listener.Forward, Is.EqualTo(Vector3.UnitZ));
			Assert.That(listener.Up, Is.EqualTo(Vector3.UnitY));
			Assert.That(listener.Name, Is.EqualTo("OpenAL-Soft Listener"));
		}

		[Test]
		public void CreateListener_ExplicitPose_IsPreserved()
		{
			var position = new Vector3(1f, 2f, 3f);
			var forward = Vector3.UnitX;
			var up = Vector3.UnitY;

			using IListener listener = driver.CreateListener(position, forward, up);
			Assert.That(listener.Position, Is.EqualTo(position));
			Assert.That(listener.Forward, Is.EqualTo(forward));
			Assert.That(listener.Up, Is.EqualTo(up));
		}

		[Test]
		public void SetVoiceHRTF_Uninitialized_IsNoOp()
		{
			Assert.DoesNotThrow(
				() => driver.SetVoiceHRTF(new StubVoice(), HRTFMode.Auto));
		}

		[Test]
		public void SetVoiceHRTFParams_Uninitialized_IsNoOp()
		{
			Assert.DoesNotThrow(
				() => driver.SetVoiceHRTFParams(
					new StubVoice(), new HRTFParams { EnableElevation = true }));
		}

		[Test]
		public void Update_Uninitialized_IsNoOp()
		{
			Assert.DoesNotThrow(() => driver.Update(0.016f));
		}

		[Test]
		public void Shutdown_Uninitialized_IsNoOp()
		{
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.That(driver.IsInitialized, Is.False);
		}

		[Test]
		public void Initialize_NeverThrows_WhenNoDeviceOrNativeIsAvailable()
		{
			// Graceful-degradation contract: a missing native (DllNotFoundException)
			// or a missing device must surface as false, never as an exception.
			// On a host with OpenAL Soft this returns true and the device is closed
			// again by Dispose.
			bool result;
			try
			{
				result = driver.Initialize(new AudioSettings());
			}
			catch (Exception)
			{
				Assert.Fail("Initialize must degrade gracefully, never throw");
				return;
			}

			Assert.That(driver.IsInitialized, Is.EqualTo(result));
			driver.Dispose();
			Assert.That(driver.IsInitialized, Is.False);
		}
	}
}