using System;
using System.Collections.Generic;
using HereticalSolutions.Audio.Core.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// Behavioral tests for capability-score driver selection: scoring weights, tie order,
	/// uninitialized/null candidate skipping, and the no-suitable-driver error path.
	/// </summary>
	[TestFixture]
	public class DriverSelectorTests
	{
		private static TestAudioDriver Initialized(string name, AudioDriverCapabilities caps)
		{
			var driver = new TestAudioDriver { DriverName = name, DriverCapabilities = caps };
			driver.Initialize(new AudioSettings());
			return driver;
		}

		[Test]
		public void SelectBest_RequiredHRTF_OutscoresLowerCapabilities()
		{
			var hrtf = Initialized("hrtf", AudioDriverCapabilities.HRTF);
			var rich = Initialized("rich", AudioDriverCapabilities.Ambisonics | AudioDriverCapabilities.DeviceEnum | AudioDriverCapabilities.Streaming);

			var best = DriverSelector.SelectBest(
				new List<IAudioDriver> { rich, hrtf },
				new AudioSettings { RequireHRTF = true });

			Assert.That(best.Info.Name, Is.EqualTo("hrtf"));
		}

		[Test]
		public void SelectBest_AmbisonicsOutscoresDeviceEnumAndStreaming()
		{
			var ambisonics = Initialized("ambi", AudioDriverCapabilities.Ambisonics);
			var deviceEnum = Initialized("dev", AudioDriverCapabilities.DeviceEnum);
			var streaming = Initialized("stream", AudioDriverCapabilities.Streaming);

			var best = DriverSelector.SelectBest(
				new List<IAudioDriver> { deviceEnum, streaming, ambisonics },
				new AudioSettings());

			Assert.That(best.Info.Name, Is.EqualTo("ambi"));
		}

		[Test]
		public void SelectBest_DeviceEnumOutscoresStreaming()
		{
			var deviceEnum = Initialized("dev", AudioDriverCapabilities.DeviceEnum);
			var streaming = Initialized("stream", AudioDriverCapabilities.Streaming);

			var best = DriverSelector.SelectBest(
				new List<IAudioDriver> { streaming, deviceEnum },
				new AudioSettings());

			Assert.That(best.Info.Name, Is.EqualTo("dev"));
		}

		[Test]
		public void SelectBest_Tie_KeepsTheFirstCandidate()
		{
			var first = Initialized("first", AudioDriverCapabilities.Playback);
			var second = Initialized("second", AudioDriverCapabilities.Playback);

			var best = DriverSelector.SelectBest(
				new List<IAudioDriver> { first, second },
				new AudioSettings());

			Assert.That(best.Info.Name, Is.EqualTo("first"), "strict > keeps the first on ties");
		}

		[Test]
		public void SelectBest_SkipsUninitializedAndNullCandidates()
		{
			var uninitializedRich = new TestAudioDriver
			{
				DriverName = "uninit",
				DriverCapabilities = AudioDriverCapabilities.HRTF | AudioDriverCapabilities.Ambisonics,
			};
			var initializedPlain = Initialized("plain", AudioDriverCapabilities.Playback);

			var best = DriverSelector.SelectBest(
				new List<IAudioDriver> { null, uninitializedRich, initializedPlain },
				new AudioSettings { RequireHRTF = true });

			Assert.That(best.Info.Name, Is.EqualTo("plain"));
		}

		[Test]
		public void SelectBest_NoInitializedCandidatesThrowsInvalidConfiguration()
		{
			var uninitialized = new TestAudioDriver { DriverName = "uninit" };

			var ex = Assert.Throws<AudioException>(
				() => DriverSelector.SelectBest(new List<IAudioDriver> { uninitialized }, new AudioSettings()));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.InvalidConfiguration));
			Assert.That(ex.Severity, Is.EqualTo(AudioErrorSeverity.Warning));
		}

		[Test]
		public void SelectBest_EmptyCandidateListThrowsInvalidConfiguration()
		{
			var ex = Assert.Throws<AudioException>(
				() => DriverSelector.SelectBest(new List<IAudioDriver>(), new AudioSettings()));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.InvalidConfiguration));
		}

		[Test]
		public void DiscoverDrivers_DelegatesToCatalog()
		{
			Assert.That(DriverSelector.DiscoverDrivers(), Is.Not.Null);
		}
	}
}