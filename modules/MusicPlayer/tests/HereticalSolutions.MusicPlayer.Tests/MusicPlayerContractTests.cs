using System;
using System.Linq;
using System.Reflection;
using HereticalSolutions.MusicPlayer.Audio;
using NUnit.Framework;

namespace HereticalSolutions.MusicPlayer.Tests
{
	/// <summary>
	/// Contract and packaging-surface tests: interface implementations, the
	/// public member surface of the contracts and enums, the preserved source
	/// namespace, and the assembly identity. These run on every host without
	/// constructing the OpenAL player (whose constructor loads the native
	/// library).
	/// </summary>
	[TestFixture]
	public class MusicPlayerContractTests
	{
		[Test]
		public void Implementations_SatisfyTheirContracts()
		{
			Assert.That(typeof(IFFTAnalyzer).IsAssignableFrom(typeof(FFTAnalyzer)), Is.True);
			Assert.That(typeof(IAudioPlayer).IsAssignableFrom(typeof(AudioPlayerOpenALSoft)), Is.True);
			Assert.That(typeof(IDisposable).IsAssignableFrom(typeof(AudioPlayerOpenALSoft)), Is.True);
		}

		[Test]
		public void Namespace_IsPreservedFromSource()
		{
			Assert.That(typeof(FFTAnalyzer).Namespace, Is.EqualTo("HereticalSolutions.MusicPlayer.Audio"));
			Assert.That(typeof(AudioDecoder).Namespace, Is.EqualTo("HereticalSolutions.MusicPlayer.Audio"));
			Assert.That(typeof(AudioPlayerOpenALSoft).Namespace, Is.EqualTo("HereticalSolutions.MusicPlayer.Audio"));
			Assert.That(typeof(IAudioPlayer).Namespace, Is.EqualTo("HereticalSolutions.MusicPlayer.Audio"));
		}

		[Test]
		public void Assembly_IdentityMatchesPackageName()
		{
			Assert.That(
				typeof(FFTAnalyzer).Assembly.GetName().Name,
				Is.EqualTo("HereticalSolutions.MusicPlayer"));
		}

		[Test]
		public void IAudioPlayer_ExposesTheFullContractSurface()
		{
			Type contract = typeof(IAudioPlayer);

			string[] expectedProperties = new string[]
			{
				"CurrentPosition",
				"TotalDuration",
				"Volume",
				"IsPlaying",
				"IsPaused",
				"CurrentFilePath",
				"FullWaveformData",
				"FFTData",
				"FFTSize",
			};

			foreach (string name in expectedProperties)
			{
				Assert.That(
					contract.GetProperty(name),
					Is.Not.Null,
					$"IAudioPlayer must expose property {name}");
			}

			string[] expectedMethods = new string[]
			{
				"Initialize",
				"LoadAudioFile",
				"Play",
				"Pause",
				"Stop",
				"SeekTo",
				"UpdateFrequencyData",
				"GetWaveformData",
			};

			foreach (string name in expectedMethods)
			{
				Assert.That(
					contract.GetMethod(name),
					Is.Not.Null,
					$"IAudioPlayer must expose method {name}");
			}
		}

		[Test]
		public void IFFTAnalyzer_ExposesTheAnalysisSurface()
		{
			Type contract = typeof(IFFTAnalyzer);

			Assert.That(contract.GetMethod("CreateSimulatedSpectrum"), Is.Not.Null);
			Assert.That(contract.GetMethod("Analyze", new[] { typeof(float[]) }), Is.Not.Null);
			Assert.That(
				contract.GetMethod("Analyze", new[] { typeof(float[]), typeof(float[]) }),
				Is.Not.Null);
			Assert.That(
				contract.GetMethod("ApplyHannWindow", new[] { typeof(float[]) }),
				Is.Not.Null);
		}

		[Test]
		public void EAudioEngines_ContainsTheSourceEngineSet()
		{
			string[] names = Enum.GetNames(typeof(EAudioEngines));

			Assert.That(
				names,
				Is.EquivalentTo(new string[]
				{
					"OPEN_AL_SOFT",
					"STEAM_AUDIO",
					"SDL_AUDIO",
					"MINI_AUDIO",
					"NAUDIO",
					"SOLOUD",
				}));
		}

		[Test]
		public void AudioFormatInfo_ExposesTheSourceFields()
		{
			Type format = typeof(AudioFormatInfo);

			Assert.That(format.GetField("Channels"), Is.Not.Null);
			Assert.That(format.GetField("BitsPerSample"), Is.Not.Null);
			Assert.That(format.GetField("SampleRate"), Is.Not.Null);
			Assert.That(format.GetField("Format"), Is.Not.Null);
			Assert.That(format.GetField("Data"), Is.Not.Null);
		}

		[Test]
		public void AudioPlayerOpenALSoft_GetWaveformDataSignatureMatchesContract()
		{
			MethodInfo implementation = typeof(AudioPlayerOpenALSoft).GetMethod("GetWaveformData");
			MethodInfo contract = typeof(IAudioPlayer).GetMethod("GetWaveformData");

			Assert.That(implementation, Is.Not.Null);
			Assert.That(
				implementation.GetParameters().Select(p => p.ParameterType),
				Is.EqualTo(contract.GetParameters().Select(p => p.ParameterType)));
		}
	}
}