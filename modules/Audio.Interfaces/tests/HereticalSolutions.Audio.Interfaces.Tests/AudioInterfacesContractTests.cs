using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Audio;

using NUnit.Framework;

namespace HereticalSolutions.Audio.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the audio contracts package. The package carries
	/// no implementation, so the surface is pinned by reflection over the exported
	/// type set and by the declared enum values.
	/// </summary>
	[TestFixture]
	public class AudioInterfacesContractTests
	{
		private static readonly string[] ExpectedInterfaces =
		{
			"IAudioDriver",
			"IAudioPlaybackDriver",
			"ISpatialAudioDriver",
			"IHRTFDriver",
			"ICustomHRTFDriver",
			"IOcclusionDriver",
			"IEnvironmentalDriver",
			"IAmbisonicsDriver",
			"IStreamingDriver",
			"IDecodingDriver",
			"IAnalysisDriver",
			"IMixingGraphDriver",
			"IMultiChannelDriver",
			"IDeviceEnumerationDriver",
			"ILoopbackDriver",
			"IExternalVoiceSource",
			"IExternalVoiceSourceDriver",
			"IBuffer",
			"IStreamingBuffer",
			"IAmbisonicBuffer",
			"ICaptureStream",
			"ISource",
			"IVoice",
			"IListener",
			"IHRTF",
			"IHRTFLoadResult",
			"IReverbZone",
			"IAcousticSpace",
			"IFFTAnalyzer",
			"IWaveformAnalyzer",
			"IMixerNode",
			"IEffectNode",
		};

		private static readonly string[] ExpectedEnums =
		{
			"AudioDriverCapabilities",
			"DistanceModel",
			"HRTFMode",
			"PlaybackMode",
			"AudioPlaybackState",
			"VoiceState",
			"BufferState",
			"AudioFormat",
			"AudioBackend",
			"EffectType",
			"AmbisonicOrder",
		};

		private static readonly string[] ExpectedStructs =
		{
			"AudioDriverInfo",
			"AudioSettings",
			"BufferFormat",
			"VoicePlaybackSettings",
			"AudioDeviceInfo",
			"StreamingStats",
			"StreamingSettings",
			"ChannelConfiguration",
			"ReverbSettings",
			"MeshGeometry",
			"HRTFParams",
			"SpatialSettings",
		};

		[Test]
		public void ContractSurface_ExposesExactlyFiftySixPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IAudioDriver).Assembly.GetExportedTypes();

			Assert.AreEqual(56, exported.Length, "The contracts package must expose exactly 56 public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.Audio"),
				"Every public type must live in the namespace HereticalSolutions.Audio.");
		}

		[Test]
		public void ContractSurface_ExposesEveryExpectedInterface()
		{
			Type[] exported = typeof(IAudioDriver).Assembly.GetExportedTypes();
			var byName = exported.ToDictionary(type => type.Name);

			foreach (string name in ExpectedInterfaces)
			{
				Assert.IsTrue(byName.ContainsKey(name), $"{name} must be part of the contract surface.");
				Assert.IsTrue(byName[name].IsInterface, $"{name} must be an interface.");
			}

			Assert.AreEqual(32, ExpectedInterfaces.Length, "Expected-interface inventory drift.");
			Assert.AreEqual(
				ExpectedInterfaces.Length,
				exported.Count(type => type.IsInterface),
				"The exported interface count must match the pinned inventory.");
		}

		[Test]
		public void ContractSurface_ExposesEveryExpectedEnum()
		{
			Type[] exported = typeof(IAudioDriver).Assembly.GetExportedTypes();
			var byName = exported.ToDictionary(type => type.Name);

			foreach (string name in ExpectedEnums)
			{
				Assert.IsTrue(byName.ContainsKey(name), $"{name} must be part of the contract surface.");
				Assert.IsTrue(byName[name].IsEnum, $"{name} must be an enum.");
			}

			Assert.AreEqual(11, ExpectedEnums.Length, "Expected-enum inventory drift.");
			Assert.AreEqual(
				ExpectedEnums.Length,
				exported.Count(type => type.IsEnum),
				"The exported enum count must match the pinned inventory.");
		}

		[Test]
		public void ContractSurface_ExposesEveryExpectedStruct()
		{
			Type[] exported = typeof(IAudioDriver).Assembly.GetExportedTypes();
			var byName = exported.ToDictionary(type => type.Name);

			foreach (string name in ExpectedStructs)
			{
				Assert.IsTrue(byName.ContainsKey(name), $"{name} must be part of the contract surface.");
				Assert.IsTrue(byName[name].IsValueType && !byName[name].IsEnum, $"{name} must be a value type (struct).");
			}

			Assert.AreEqual(12, ExpectedStructs.Length, "Expected-struct inventory drift.");
			Assert.AreEqual(
				ExpectedStructs.Length,
				exported.Count(type => type.IsValueType && !type.IsEnum),
				"The exported struct count must match the pinned inventory.");
		}

		[Test]
		public void ContractSurface_ExposesTheDeviceChangedEventArgsClass()
		{
			Type[] exported = typeof(IAudioDriver).Assembly.GetExportedTypes();
			Type eventArgs = exported.Single(type => type.Name == "AudioDevicesChangedEventArgs");

			Assert.IsTrue(eventArgs.IsClass, "AudioDevicesChangedEventArgs must be a class.");
			Assert.IsTrue(
				typeof(EventArgs).IsAssignableFrom(eventArgs),
				"AudioDevicesChangedEventArgs must derive from EventArgs.");
			Assert.AreEqual(
				1,
				exported.Count(type => type.IsClass),
				"AudioDevicesChangedEventArgs must be the only exported class.");
		}

		[Test]
		public void ContractSurface_HasNoExternalAssemblyReferences()
		{
			AssemblyName[] referenced = typeof(IAudioDriver).Assembly.GetReferencedAssemblies();

			Assert.IsFalse(
				referenced.Any(name => name.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal)),
				"The contracts package must not reference any first-party assembly.");
			Assert.IsFalse(
				referenced.Any(name => name.Name.StartsWith("UnityEngine", StringComparison.Ordinal) || name.Name.StartsWith("Unity", StringComparison.Ordinal)),
				"The contracts package must not reference any Unity assembly.");
			Assert.IsTrue(
				referenced.All(name => name.Name == "System.Runtime" || name.Name == "System.Collections" || name.Name == "System.Numerics.Vectors" || name.Name == "netstandard" || name.Name == "System.Core" || name.Name == "mscorlib" || name.Name == "System"),
				"The contracts package must reference only BCL assemblies.");
		}

		[Test]
		public void CoreInterfaces_InheritTheExpectedContracts()
		{
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IAudioDriver)), "IAudioDriver must derive from IDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IBuffer)), "IBuffer must derive from IDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(ISource)), "ISource must derive from IDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IVoice)), "IVoice must derive from IDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IListener)), "IListener must derive from IDisposable.");
			Assert.IsTrue(typeof(IBuffer).IsAssignableFrom(typeof(IStreamingBuffer)), "IStreamingBuffer must derive from IBuffer.");
			Assert.IsTrue(typeof(IBuffer).IsAssignableFrom(typeof(IAmbisonicBuffer)), "IAmbisonicBuffer must derive from IBuffer.");
			Assert.IsTrue(typeof(IAudioDriver).IsAssignableFrom(typeof(IAudioPlaybackDriver)), "IAudioPlaybackDriver must derive from IAudioDriver.");
			Assert.IsTrue(typeof(IAudioPlaybackDriver).IsAssignableFrom(typeof(ISpatialAudioDriver)), "ISpatialAudioDriver must derive from IAudioPlaybackDriver.");
			Assert.IsTrue(typeof(ISpatialAudioDriver).IsAssignableFrom(typeof(IHRTFDriver)), "IHRTFDriver must derive from ISpatialAudioDriver.");
			Assert.IsTrue(typeof(IHRTFDriver).IsAssignableFrom(typeof(ICustomHRTFDriver)), "ICustomHRTFDriver must derive from IHRTFDriver.");
			Assert.IsTrue(typeof(ISource).IsAssignableFrom(typeof(IExternalVoiceSource)), "IExternalVoiceSource must derive from ISource.");
		}

		[Test]
		public void EnumValues_PinTheUnderlyingConstants()
		{
			Assert.AreEqual(0, (int)DistanceModel.None);
			Assert.AreEqual(1, (int)DistanceModel.Inverse);
			Assert.AreEqual(2, (int)DistanceModel.Linear);
			Assert.AreEqual(3, (int)DistanceModel.Exponential);

			Assert.AreEqual(0, (int)PlaybackMode.OneShot);
			Assert.AreEqual(1, (int)PlaybackMode.Loop);
			Assert.AreEqual(2, (int)PlaybackMode.PingPong);

			Assert.AreEqual(0, (int)BufferState.Loading);
			Assert.AreEqual(1, (int)BufferState.Ready);
			Assert.AreEqual(2, (int)BufferState.Failed);

			Assert.AreEqual(0, (int)VoiceState.Stopped);
			Assert.AreEqual(1, (int)VoiceState.Paused);
			Assert.AreEqual(2, (int)VoiceState.Playing);

			Assert.AreEqual(0, (ulong)AudioDriverCapabilities.None);
			Assert.AreEqual(1UL << 0, (ulong)AudioDriverCapabilities.Playback);
			Assert.AreEqual(1UL << 14, (ulong)AudioDriverCapabilities.ExternalVoice);
			Assert.AreEqual(
				typeof(ulong),
				Enum.GetUnderlyingType(typeof(AudioDriverCapabilities)),
				"AudioDriverCapabilities must use a ulong underlying type.");
			Assert.IsTrue(
				typeof(AudioDriverCapabilities).GetCustomAttribute<FlagsAttribute>() != null,
				"AudioDriverCapabilities must be a flags enum.");

			Assert.AreEqual(0, (int)AmbisonicOrder.First);
			Assert.AreEqual(1, (int)AmbisonicOrder.Second);
			Assert.AreEqual(2, (int)AmbisonicOrder.Third);

			Assert.AreEqual(0, (int)EffectType.Reverb);
			Assert.AreEqual(10, (int)EffectType.LFO);
		}

		[Test]
		public void ValueModels_DefaultToZeroAndHoldAssignedValues()
		{
			AudioSettings settings = new AudioSettings();
			Assert.AreEqual(0, settings.MaxVoices);
			Assert.AreEqual(0, settings.SampleRate);
			Assert.IsFalse(settings.RequireHRTF);

			BufferFormat format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 1024 };
			Assert.AreEqual(44100, format.SampleRate);
			Assert.AreEqual(2, format.Channels);
			Assert.AreEqual(16, format.BitDepth);
			Assert.AreEqual(1024, format.DataSize);

			StreamingSettings streaming = new StreamingSettings { ChunkSize = 4096, IsLooping = true, StartTime = 0f, EndTime = 30f };
			Assert.AreEqual(4096, streaming.ChunkSize);
			Assert.IsTrue(streaming.IsLooping);
			Assert.AreEqual(30f, streaming.EndTime);

			SpatialSettings spatial = new SpatialSettings
			{
				MinDistance = 1f,
				MaxDistance = 50f,
				DistanceModel = DistanceModel.Exponential,
				RolloffFactor = 2f,
				DopplerFactor = 1f,
				Is2D = false,
				ConeInnerAngle = 360f,
				ConeOuterAngle = 360f,
				ConeOuterVolume = 0f,
			};
			Assert.AreEqual(DistanceModel.Exponential, spatial.DistanceModel);
			Assert.AreEqual(50f, spatial.MaxDistance);
			Assert.IsFalse(spatial.Is2D);
		}
	}
}