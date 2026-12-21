using System;
using System.Numerics;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SDL2.Tests
{
	/// <summary>
	/// SDL2 driver guard/surface tests that require no audio device.
	/// The device-dependent behavior lives in SDL2DriverDeviceTests, which
	/// clean-skips exactly like the source Audio.Tests SDL2 fixture.
	/// </summary>
	[TestFixture]
	public class SDL2DriverTests
	{
		private SDL2Driver driver;

		[SetUp]
		public void Setup()
		{
			driver = new SDL2Driver();
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		private static BufferFormat Stereo16() => new BufferFormat
		{
			SampleRate = 44100,
			Channels = 2,
			BitDepth = 16,
			DataSize = 44100 * 2 * 2 * 2
		};

		private SDL2Buffer NewBuffer(string name = "test") =>
			new SDL2Buffer(driver, new byte[176400], Stereo16(), name);

		private sealed class ForeignBuffer : IBuffer
		{
			public Guid Id { get; } = Guid.NewGuid();
			public string Name => "foreign";
			public IAudioDriver Owner => null;
			public BufferFormat Format => default;
			public BufferState State => BufferState.Ready;
			public TimeSpan Duration => TimeSpan.Zero;
			public int DataSize => 0;
			public bool IsStreaming => false;
			public System.Collections.Generic.IReadOnlyList<float> Samples => Array.Empty<float>();
			public void Dispose() { }
		}

		private sealed class ForeignSource : ISource
		{
			public Guid Id { get; } = Guid.NewGuid();
			public string Name => "foreign";
			public IBuffer Buffer => new ForeignBuffer();
			public float DefaultVolume { get; set; } = 1f;
			public float DefaultPitch { get; set; } = 1f;
			public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;
			public SpatialSettings Spatial { get; set; } = new SpatialSettings();
			public string[] Tags { get; set; } = Array.Empty<string>();
			public IVoice Play(VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
			public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
			public void Dispose() { }
		}

		[Test]
		public void Info_HasExpectedIdentity()
		{
			Assert.AreEqual("SDL2 Audio", driver.Info.Name);
			StringAssert.Contains("Silk.NET.SDL", driver.Info.Description);
			Assert.IsTrue(driver.Info.IsBundled);
			CollectionAssert.AreEqual(
				new[] { "Windows", "macOS", "Linux", "Android", "iOS" },
				driver.Info.SupportedPlatforms);
		}

		[Test]
		public void Capabilities_AdvertisePlaybackAndDeviceEnumOnly()
		{
			var caps = driver.Capabilities;
			Assert.IsTrue((caps & AudioDriverCapabilities.Playback) != 0);
			Assert.IsTrue((caps & AudioDriverCapabilities.DeviceEnum) != 0);
			Assert.IsFalse((caps & AudioDriverCapabilities.Spatial) != 0);
			Assert.IsFalse((caps & AudioDriverCapabilities.HRTF) != 0);
		}

		[Test]
		public void IsInitialized_FalseBeforeInitialize()
		{
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Play_NullSource_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
		}

		[Test]
		public void Play_ForeignSource_Throws()
		{
			var ex = Assert.Throws<ArgumentException>(() => driver.Play(new ForeignSource()));
			Assert.AreEqual("source", ex.ParamName);
			StringAssert.Contains("Not an SDL2 source", ex.Message);
		}

		[Test]
		public void Play_SDL2SourceWhileUninitialized_Throws()
		{
			var source = new SDL2Source(driver, NewBuffer());
			var ex = Assert.Throws<InvalidOperationException>(() => driver.Play(source));
			StringAssert.Contains("not initialized", ex.Message);
		}

		[Test]
		public void PlayAt_SDL2SourceWhileUninitialized_Throws()
		{
			var source = new SDL2Source(driver, NewBuffer());
			Assert.Throws<InvalidOperationException>(
				() => driver.PlayAt(source, Vector3.One));
		}

		[Test]
		public void CreateSource_ForeignBuffer_Throws()
		{
			var ex = Assert.Throws<ArgumentException>(() => driver.CreateSource(new ForeignBuffer()));
			Assert.AreEqual("buffer", ex.ParamName);
		}

		[Test]
		public void CreateSource_SDL2Buffer_WrapsBuffer()
		{
			var buffer = NewBuffer("click");
			var source = driver.CreateSource(buffer);

			Assert.IsInstanceOf<SDL2Source>(source);
			Assert.AreSame(buffer, source.Buffer);
			Assert.AreEqual("click", source.Name);
		}

		[Test]
		public void CreateSource_ExplicitName_OverridesBufferName()
		{
			var source = driver.CreateSource(NewBuffer("buffer-name"), "explicit");
			Assert.AreEqual("explicit", source.Name);
		}

		[Test]
		public void CreateBuffer_FromPcm_ComputesDurationAndState()
		{
			var format = Stereo16();
			var bytes = new byte[format.DataSize];

			IBuffer buffer = driver.CreateBuffer(bytes, format, "test");

			Assert.AreEqual(2.0, buffer.Duration.TotalSeconds, 0.001);
			Assert.AreEqual(BufferState.Ready, buffer.State);
			Assert.AreEqual(format.DataSize, buffer.DataSize);
			Assert.IsFalse(buffer.IsStreaming);
			Assert.AreSame(driver, buffer.Owner);

			driver.DestroyBuffer(buffer);
			Assert.AreEqual(BufferState.Failed, buffer.State);
		}

		[Test]
		public void CreateBuffer_NullName_UsesDefaultName()
		{
			var format = Stereo16();
			IBuffer buffer = driver.CreateBuffer(new byte[format.DataSize], format, null);
			Assert.AreEqual("SDL2Buffer", buffer.Name);
		}

		[Test]
		public void CreateBufferFromFile_MissingFile_ThrowsAudioException()
		{
			Assert.Throws<AudioException>(
				() => driver.CreateBufferFromFile("/nonexistent/sdl2-driver-test.wav"));
		}

		[Test]
		public void CreateListener_DefaultsAndPoseOverload()
		{
			IListener listener = driver.CreateListener();
			Assert.IsInstanceOf<SDL2Listener>(listener);
			Assert.AreEqual("SDL2 Listener", listener.Name);
			Assert.AreEqual(Vector3.Zero, listener.Position);

			var forward = new Vector3(0, 0, 1);
			var up = new Vector3(0, 1, 0);
			IListener posed = driver.CreateListener(new Vector3(1, 2, 3), forward, up);
			Assert.AreEqual(new Vector3(1, 2, 3), posed.Position);
			Assert.AreEqual(forward, posed.Forward);
			Assert.AreEqual(up, posed.Up);
		}

		[Test]
		public void GetCapability_ReturnsSelfForImplementedContracts()
		{
			Assert.IsInstanceOf<IAudioDriver>(driver.GetCapability<IAudioDriver>());
			Assert.IsInstanceOf<IDeviceEnumerationDriver>(driver.GetCapability<IDeviceEnumerationDriver>());
			Assert.IsNull(driver.GetCapability<ILoopbackDriver>());
		}

		[Test]
		public void GlobalVolume_ClampsToUnitRange()
		{
			Assert.AreEqual(1f, driver.GlobalVolume);

			driver.GlobalVolume = 2f;
			Assert.AreEqual(1f, driver.GlobalVolume);

			driver.GlobalVolume = -0.5f;
			Assert.AreEqual(0f, driver.GlobalVolume);

			driver.GlobalVolume = 0.25f;
			Assert.AreEqual(0.25f, driver.GlobalVolume);
		}

		[Test]
		public void SurfaceValues_AndEmptyStateGuards()
		{
			Assert.AreEqual(128, driver.MaxVoiceCount);
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.IsEmpty(driver.EnumerateDevices());

			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.SetDefaultDevice(new AudioDeviceInfo()));
			Assert.DoesNotThrow(() => driver.GetDefaultDevice());
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Initialize_WithoutDevice_ReturnsFalseWithoutThrowing()
		{
			// Environment-dependent by design: a host with an SDL audio backend may
			// open a device. Either honest outcome is valid; the guard is that
			// Initialize never throws and the driver reports its state truthfully.
			bool initialized = driver.Initialize(new AudioSettings());

			Assert.AreEqual(initialized, driver.IsInitialized);
			if (initialized)
			{
				Assert.IsTrue(driver.Initialize(new AudioSettings()), "Second Initialize must be idempotent");
			}
		}
	}
}