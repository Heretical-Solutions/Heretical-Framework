using System;
using System.Numerics;
using HereticalSolutions.Audio.Core.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	public class EngineAlphaDriver : TestAudioDriver
	{
		public EngineAlphaDriver()
		{
			DriverName = "EngineAlpha";
			DriverCapabilities = AudioDriverCapabilities.Playback | AudioDriverCapabilities.DeviceEnum;
		}
	}

	public class EngineBetaDriver : TestAudioDriver
	{
		public EngineBetaDriver()
		{
			DriverName = "EngineBeta";
			DriverCapabilities = AudioDriverCapabilities.HRTF | AudioDriverCapabilities.Playback;
		}
	}

	public class EngineFailDriver : TestAudioDriver
	{
		public EngineFailDriver()
		{
			DriverName = "EngineFail";
			InitializeSucceeds = false;
		}
	}

	/// <summary>
	/// Audio engine tests through the real DriverCatalog/DriverSelector path. Every test
	/// pins a unique preferred driver name so selections stay isolated from the catalog's
	/// process-wide accumulated registrations (other fixtures register their own stubs).
	/// The source fixture's two assertions (preferred-driver selection; Update does not
	/// throw) are re-hosted here because the source fixture depends on the unmigrated
	/// Audio.Drivers.Null module.
	/// </summary>
	[TestFixture]
	public class AudioEngineTests
	{
		[OneTimeSetUp]
		public void OneTimeSetUp()
		{
			DriverCatalog.RegisterDriverType(typeof(EngineAlphaDriver));
			DriverCatalog.RegisterDriverType(typeof(EngineBetaDriver));
			DriverCatalog.RegisterDriverType(typeof(EngineFailDriver));
		}

		private static AudioSettings Preferring(string name) => new AudioSettings { PreferredDriverName = name };

		[Test]
		public void Constructor_SelectsPreferredDriverByName_CaseInsensitive()
		{
			// Re-hosts the source fixture's selection assertion.
			using (var engine = new AudioEngine(Preferring("ENGINEALPHA")))
			{
				Assert.That(engine.ActiveDriver, Is.Not.Null);
				Assert.That(engine.ActiveDriver.Info.Name, Is.EqualTo("EngineAlpha"));
				Assert.That(engine.ActiveDriver.Info.IsBundled, Is.False);
				Assert.That(engine.AllDrivers.Count, Is.GreaterThanOrEqualTo(3));
			}
		}

		[Test]
		public void Update_DoesNotThrow_AndTicksTheActiveDriver()
		{
			// Re-hosts the source fixture's update assertion.
			using (var engine = new AudioEngine(Preferring("EngineAlpha")))
			{
				Assert.That(() => engine.Update(1f / 60f), Throws.Nothing);
				Assert.That(engine.ActiveDriver.IsInitialized, Is.True);
			}
		}

		[Test]
		public void Constructor_PreferredDriverNotFoundThrowsDeviceNotFound()
		{
			var ex = Assert.Throws<AudioException>(() => new AudioEngine(Preferring("NoSuchDriver")));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.DeviceNotFound));
			Assert.That(ex.Message, Does.Contain("not found"));
		}

		[Test]
		public void Constructor_PreferredDriverInitFailureThrowsInvalidConfiguration()
		{
			var ex = Assert.Throws<AudioException>(() => new AudioEngine(Preferring("EngineFail")));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.InvalidConfiguration));
			Assert.That(ex.Message, Does.Contain("failed to initialize"));
		}

		[Test]
		public void SwitchDriver_RebindsPoolAndCacheToTheNewDriver()
		{
			using (var engine = new AudioEngine(Preferring("EngineAlpha")))
			{
				var external = new TestAudioDriver { DriverName = "External" };
				engine.SwitchDriver(external);

				Assert.That(ReferenceEquals(engine.ActiveDriver, external), Is.True);

				var voice = engine.Play(new TestSource { Spatial = new SpatialSettings { Is2D = true } });
				Assert.That(external.PlayCount, Is.EqualTo(1), "playback routes through the rebound driver");
				Assert.That(voice, Is.Not.Null);
			}
		}

		[Test]
		public void SwitchDriver_NullThrows()
		{
			using (var engine = new AudioEngine(Preferring("EngineAlpha")))
			{
				var ex = Assert.Throws<ArgumentNullException>(
					() => engine.SwitchDriver(null));
				Assert.That(ex.ParamName, Is.EqualTo("newDriver"));
			}
		}

		[Test]
		public void Play_RoutesThroughTheVoicePoolWithReuse()
		{
			using (var engine = new AudioEngine(Preferring("EngineAlpha")))
			{
				var overrides = new VoicePlaybackSettings { Volume = 0.25f, Pitch = 2f };
				IVoice first = engine.Play(new TestSource { Spatial = new SpatialSettings { Is2D = true } }, overrides);

				Assert.That(first.Volume, Is.EqualTo(0.25f));
				Assert.That(first.Pitch, Is.EqualTo(2f));

				engine.Voices.Return(first);
				IVoice second = engine.Play(new TestSource { Spatial = new SpatialSettings { Is2D = true } });

				Assert.That(ReferenceEquals(second, first), Is.True, "the pool must hand the returned voice back");
			}
		}

		[Test]
		public void Dispose_DisposesPooledVoicesAndDiscoveredDrivers()
		{
			var engine = new AudioEngine(Preferring("EngineAlpha"));
			TestAudioDriver active = (TestAudioDriver)engine.ActiveDriver;
			TestVoice voice = (TestVoice)engine.Play(new TestSource { Spatial = new SpatialSettings { Is2D = true } });
			engine.Voices.Return(voice);

			engine.Dispose();

			Assert.That(voice.DisposeCount, Is.EqualTo(1));
			Assert.That(active.DisposeCount, Is.EqualTo(1));
		}
	}
}