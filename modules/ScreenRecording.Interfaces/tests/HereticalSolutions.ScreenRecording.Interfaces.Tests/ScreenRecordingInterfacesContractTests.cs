using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.ScreenRecording;

using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the screen-recording contracts package. The package
	/// carries no implementation, so the surface is pinned by reflection and by the
	/// behavior of the value model.
	/// </summary>
	[TestFixture]
	public class ScreenRecordingInterfacesContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IAudioSource),
			typeof(IAudioBuffer),
			typeof(IAudioSettings),
			typeof(ICaptureSource),
			typeof(IEncoderSettings),
			typeof(IMainThreadPumped),
			typeof(IMuxingEncoder),
			typeof(IMuxingEncoderFactory),
			typeof(IRecordingCapabilities),
			typeof(IRecordingConfiguration),
			typeof(IRecordingStats),
			typeof(IScreenRecorder),
			typeof(IVideoEncoder),
			typeof(IVideoFrame),
			typeof(IVideoSettings),
		};

		private static readonly Type[] ExpectedEnums =
		{
			typeof(AudioCodec),
			typeof(AudioSourceKind),
			typeof(CaptureSourceKind),
			typeof(EncoderPreset),
			typeof(PixelFormat),
			typeof(RecordingMode),
			typeof(RecordingState),
			typeof(VideoCodec),
		};

		private static readonly Type[] ExpectedStructs =
		{
			typeof(AudioDevice),
			typeof(AudioEncoderConfig),
			typeof(CaptureRegion),
			typeof(Display),
			typeof(EncoderConfig),
			typeof(Resolution),
			typeof(TimeBase),
		};

		private static readonly Type[] ExpectedClasses =
		{
			typeof(RecordingCompletedEventArgs),
			typeof(RecordingErrorEventArgs),
			typeof(RecordingResult),
			typeof(RecordingStateChangedEventArgs),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheThirtyFourPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IScreenRecorder).Assembly.GetExportedTypes();

			Assert.AreEqual(34, exported.Length, "The contracts package must expose exactly thirty-four public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.ScreenRecording"),
				"Every public type must live in the namespace HereticalSolutions.ScreenRecording (the generation suffix must be stripped).");
		}

		[Test]
		public void ContractSurface_PartitionsIntoInterfacesEnumsStructsAndClasses()
		{
			Type[] exported = typeof(IScreenRecorder).Assembly.GetExportedTypes();

			Assert.AreEqual(15, exported.Count(type => type.IsInterface), "Expected fifteen interfaces.");
			Assert.AreEqual(8, exported.Count(type => type.IsEnum), "Expected eight enums.");
			Assert.AreEqual(
				7,
				exported.Count(type => type.IsValueType && !type.IsEnum),
				"Expected seven value-type structs.");
			Assert.AreEqual(4, exported.Count(type => type.IsClass), "Expected four classes.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Assert.IsTrue(exported.Contains(expected), $"{expected.Name} must be exported.");
			}

			foreach (Type expected in ExpectedEnums)
			{
				Assert.IsTrue(exported.Contains(expected), $"{expected.Name} must be exported.");
			}

			foreach (Type expected in ExpectedStructs)
			{
				Assert.IsTrue(exported.Contains(expected), $"{expected.Name} must be exported.");
			}

			foreach (Type expected in ExpectedClasses)
			{
				Assert.IsTrue(exported.Contains(expected), $"{expected.Name} must be exported.");
			}
		}

		[Test]
		public void Package_ReferencesNoFirstPartyOrUnityAssemblies()
		{
			AssemblyName[] referenced = typeof(IScreenRecorder).Assembly.GetReferencedAssemblies();

			Assert.IsFalse(
				referenced.Any(name => name.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal)),
				"The contracts package must not reference any first-party assembly.");
			Assert.IsFalse(
				referenced.Any(name => name.Name.StartsWith("Unity", StringComparison.Ordinal)),
				"The contracts package must not reference any Unity assembly.");
			Assert.IsFalse(
				referenced.Any(name => !name.Name.StartsWith("System", StringComparison.Ordinal)),
				"Every referenced assembly must be a BCL System assembly.");
		}

		[Test]
		public void Interfaces_CarryThePinnedBaseInterfaces()
		{
			Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(IScreenRecorder)), "IScreenRecorder must be IAsyncDisposable.");
			Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(ICaptureSource)), "ICaptureSource must be IAsyncDisposable.");
			Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(IAudioSource)), "IAudioSource must be IAsyncDisposable.");
			Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(IVideoEncoder)), "IVideoEncoder must be IAsyncDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IVideoFrame)), "IVideoFrame must be IDisposable.");
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(typeof(IAudioBuffer)), "IAudioBuffer must be IDisposable.");
			Assert.IsTrue(typeof(IVideoEncoder).IsAssignableFrom(typeof(IMuxingEncoder)), "IMuxingEncoder must extend IVideoEncoder.");
		}

		[Test]
		public void IMuxingEncoderFactory_PinsTheSingleCreateMethodReturningAMuxingEncoder()
		{
			MethodInfo[] methods = typeof(IMuxingEncoderFactory).GetMethods();

			Assert.AreEqual(1, methods.Length, "The factory contract must expose exactly one method.");
			Assert.AreEqual("Create", methods[0].Name);
			Assert.AreEqual(typeof(IMuxingEncoder), methods[0].ReturnType);
			ParameterInfo[] parameters = methods[0].GetParameters();
			Assert.AreEqual(1, parameters.Length, "Create must take exactly the output file path.");
			Assert.AreEqual(typeof(string), parameters[0].ParameterType);
			Assert.AreEqual(0, typeof(IMuxingEncoderFactory).GetProperties().Length, "The factory contract must expose no properties.");
		}

		[Test]
		public void Enums_CarryThePinnedMembers()
		{
			Assert.AreEqual(
				new[] { "AAC", "Opus", "MP3", "Vorbis", "PCM", "FLAC" },
				Enum.GetNames(typeof(AudioCodec)));
			Assert.AreEqual(
				new[] { "None", "GameAudio", "Microphone", "SystemLoopback" },
				Enum.GetNames(typeof(AudioSourceKind)));
			Assert.AreEqual(
				new[] { "GameView", "Camera", "RenderTexture", "Region", "Screen" },
				Enum.GetNames(typeof(CaptureSourceKind)));
			Assert.AreEqual(
				new[] { "VerySlow", "Slower", "Slow", "Medium", "Fast", "Faster", "VeryFast", "UltraFast" },
				Enum.GetNames(typeof(EncoderPreset)));
			Assert.AreEqual(
				new[] { "RGB24", "RGBA32", "BGR24", "BGRA32" },
				Enum.GetNames(typeof(PixelFormat)));
			Assert.AreEqual(
				new[] { "VideoOnly", "VideoAudio" },
				Enum.GetNames(typeof(RecordingMode)));
			Assert.AreEqual(
				new[] { "Idle", "Initializing", "Recording", "Paused", "Stopping", "Error" },
				Enum.GetNames(typeof(RecordingState)));
			Assert.AreEqual(
				new[] { "VP9", "AV1", "H264", "VP8", "H265" },
				Enum.GetNames(typeof(VideoCodec)));
		}

		[Test]
		public void IScreenRecorder_PinsTheAsyncLifecycleAndOutPreflightSignatures()
		{
			MethodInfo canRecord = typeof(IScreenRecorder).GetMethod("CanRecord");
			Assert.IsNotNull(canRecord);
			Assert.AreEqual(typeof(bool), canRecord.ReturnType);
			Assert.AreEqual(typeof(IRecordingConfiguration), canRecord.GetParameters()[0].ParameterType);
			ParameterInfo reason = canRecord.GetParameters()[1];
			Assert.IsTrue(reason.IsOut, "CanRecord must report its reason through an out parameter.");
			Assert.AreEqual(typeof(string).MakeByRefType(), reason.ParameterType);

			MethodInfo start = typeof(IScreenRecorder).GetMethod("StartAsync");
			Assert.AreEqual(typeof(ValueTask), start.ReturnType);
			Assert.AreEqual(typeof(IRecordingConfiguration), start.GetParameters()[0].ParameterType);
			Assert.AreEqual(typeof(CancellationToken), start.GetParameters()[1].ParameterType);

			MethodInfo stop = typeof(IScreenRecorder).GetMethod("StopAsync");
			Assert.AreEqual(typeof(ValueTask<RecordingResult>), stop.ReturnType);

			Assert.IsNull(typeof(IScreenRecorder).GetMethod("Finalize"));
		}

		[Test]
		public void FrameAndBufferContracts_PinTheSharedClockAndMemorySurfaces()
		{
			PropertyInfo frameData = typeof(IVideoFrame).GetProperty("Data");
			Assert.AreEqual(typeof(ReadOnlyMemory<byte>), frameData.PropertyType);
			Assert.AreEqual(typeof(long), typeof(IVideoFrame).GetProperty("PtsTicks").PropertyType);
			Assert.AreEqual(typeof(TimeBase), typeof(IVideoFrame).GetProperty("TimeBase").PropertyType);

			PropertyInfo bufferSamples = typeof(IAudioBuffer).GetProperty("Samples");
			Assert.AreEqual(typeof(ReadOnlyMemory<float>), bufferSamples.PropertyType);
			Assert.AreEqual(typeof(long), typeof(IAudioBuffer).GetProperty("PtsTicks").PropertyType);
			Assert.AreEqual(typeof(TimeBase), typeof(IAudioBuffer).GetProperty("TimeBase").PropertyType);
		}

		[Test]
		public void RecordingConfiguration_PinsTheModeAndSectionContracts()
		{
			Assert.AreEqual(typeof(RecordingMode), typeof(IRecordingConfiguration).GetProperty("Mode").PropertyType);
			Assert.AreEqual(typeof(IVideoSettings), typeof(IRecordingConfiguration).GetProperty("Video").PropertyType);
			Assert.AreEqual(typeof(IAudioSettings), typeof(IRecordingConfiguration).GetProperty("Audio").PropertyType);
			Assert.AreEqual(typeof(IEncoderSettings), typeof(IRecordingConfiguration).GetProperty("Encoder").PropertyType);
			Assert.AreEqual(typeof(string), typeof(IRecordingConfiguration).GetProperty("OutputFilePath").PropertyType);
		}

		[Test]
		public void TimeBase_RoundTripsTimeSpansAndNormalizesEquivalentRatios()
		{
			TimeBase standard = TimeBase.Default;
			Assert.AreEqual(1, standard.Numerator);
			Assert.AreEqual(10_000_000, standard.Denominator);

			TimeSpan oneSecond = TimeSpan.FromSeconds(1);
			TimeSpan roundTripped = standard.ToTimeSpan(standard.FromTimeSpan(oneSecond));
			Assert.AreEqual(oneSecond.Ticks, roundTripped.Ticks, "The canonical time base must round-trip TimeSpan without loss.");

			Assert.IsTrue(new TimeBase(1, 30_000).Equals(new TimeBase(2, 60_000)), "Equivalent ratios must compare equal.");
			Assert.IsFalse(new TimeBase(1, 30_000).Equals(new TimeBase(1, 60_000)), "Different ratios must not compare equal.");

			Assert.Throws<ArgumentOutOfRangeException>(() => new TimeBase(1, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new TimeBase(1, -5));
		}

		[Test]
		public void Resolution_GuardsNonPositiveDimensionsAndExposesTheNamedPresets()
		{
			Assert.AreEqual("1920x1080", Resolution.HD1080.ToString());
			Assert.AreEqual("1280x720", Resolution.HD720.ToString());
			Assert.AreEqual("2560x1440", Resolution.QHD.ToString());
			Assert.AreEqual("3840x2160", Resolution.UHD4K.ToString());
			Assert.IsTrue(Resolution.HD1080.Equals(new Resolution(1920, 1080)));
			Assert.IsFalse(Resolution.HD1080 == new Resolution(1280, 720));

			Assert.Throws<ArgumentOutOfRangeException>(() => new Resolution(0, 1080));
			Assert.Throws<ArgumentOutOfRangeException>(() => new Resolution(1920, -1));
		}

		[Test]
		public void CaptureRegion_EnforcesTheSingleFullScreenConvention()
		{
			CaptureRegion full = CaptureRegion.FullScreen;
			Assert.IsTrue(full.IsFullScreen);
			Assert.AreEqual("FullScreen", full.ToString());

			CaptureRegion bounds = CaptureRegion.FromBounds(1, 2, 640, 480);
			Assert.IsFalse(bounds.IsFullScreen);
			Assert.AreEqual("(1,2) 640x480", bounds.ToString());
			Assert.IsTrue(bounds.Equals(CaptureRegion.FromBounds(1, 2, 640, 480)));
			Assert.IsFalse(bounds.Equals(full));

			Assert.Throws<ArgumentOutOfRangeException>(() => CaptureRegion.FromBounds(0, 0, 0, 100));
			Assert.Throws<ArgumentOutOfRangeException>(() => CaptureRegion.FromBounds(0, 0, 100, 0));
		}

		[Test]
		public void AudioDeviceAndDisplay_CompareOnTheirIdentityKeys()
		{
			AudioDevice first = new AudioDevice("Mic A", "device-1", isDefault: true, kind: AudioSourceKind.Microphone);
			AudioDevice sameId = new AudioDevice("Mic B", "device-1", isDefault: false, kind: AudioSourceKind.GameAudio);
			AudioDevice otherId = new AudioDevice("Mic C", "device-2", isDefault: false, kind: AudioSourceKind.Microphone);

			Assert.IsTrue(first == sameId, "Devices with the same Id must compare equal.");
			Assert.IsFalse(first == otherId);
			Assert.AreEqual("Mic A (Default)", first.ToString());
			Assert.AreEqual("Mic C", otherId.ToString());

			Display primary = new Display(0, "Main", Resolution.HD1080, isPrimary: true);
			Display sameIndex = new Display(0, "Other", Resolution.HD720, isPrimary: false);
			Assert.IsTrue(primary == sameIndex, "Displays with the same Index must compare equal.");
			Assert.AreEqual("Main (1920x1080) - Primary", primary.ToString());
			Assert.AreEqual("Other (1280x720)", sameIndex.ToString());
		}

		[Test]
		public void RecordingResult_FactoriesPinTheOutcomeShape()
		{
			DateTime start = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);
			DateTime end = start.AddSeconds(90);

			RecordingResult success = RecordingResult.CreateSuccess("output.mp4", 10 * 1024 * 1024, TimeSpan.FromSeconds(90), start, end);
			Assert.IsTrue(success.Success);
			Assert.AreEqual("output.mp4", success.OutputFilePath);
			Assert.AreEqual(10 * 1024 * 1024, success.FileSizeBytes);
			Assert.IsNull(success.ErrorMessage);
			Assert.AreEqual(start, success.StartTimeUtc);
			Assert.AreEqual(end, success.EndTimeUtc);
			Assert.IsTrue(success.ToString().Contains("Recording successful"));

			RecordingResult failure = RecordingResult.CreateFailure("encoder died", new InvalidOperationException("boom"));
			Assert.IsFalse(failure.Success);
			Assert.IsNull(failure.OutputFilePath);
			Assert.AreEqual(0, failure.FileSizeBytes);
			Assert.AreEqual(TimeSpan.Zero, failure.Duration);
			Assert.AreEqual("encoder died", failure.ErrorMessage);
			Assert.IsNotNull(failure.Exception);
			Assert.IsTrue(failure.ToString().Contains("Recording failed"));
		}

		[Test]
		public void EventArgs_PinTheGuardsAndFatalDefault()
		{
			Assert.Throws<ArgumentNullException>(() => new RecordingCompletedEventArgs(null));

			RecordingErrorEventArgs warning = new RecordingErrorEventArgs("dropped frames", isFatal: false);
			Assert.IsFalse(warning.IsFatal);
			Assert.AreEqual("dropped frames", warning.ErrorMessage);
			Assert.IsNull(warning.Exception);

			RecordingErrorEventArgs fatal = new RecordingErrorEventArgs("encoder died");
			Assert.IsTrue(fatal.IsFatal, "Errors must default to fatal.");

			RecordingStateChangedEventArgs changed = new RecordingStateChangedEventArgs(RecordingState.Idle, RecordingState.Recording);
			Assert.AreEqual(RecordingState.Idle, changed.OldState);
			Assert.AreEqual(RecordingState.Recording, changed.NewState);
		}

		[Test]
		public void ConfigStructs_RoundTripTheirConstructorArguments()
		{
			EncoderConfig video = new EncoderConfig(
				1920, 1080, 60, VideoCodec.VP9, PixelFormat.RGBA32,
				bitrate: 8_000_000, useConstantQuality: false, quality: 0);
			Assert.AreEqual(1920, video.Width);
			Assert.AreEqual(1080, video.Height);
			Assert.AreEqual(60, video.FrameRate);
			Assert.AreEqual(VideoCodec.VP9, video.Codec);
			Assert.AreEqual(PixelFormat.RGBA32, video.PixelFormat);
			Assert.AreEqual(8_000_000, video.Bitrate);
			Assert.IsFalse(video.UseConstantQuality);
			Assert.AreEqual("VP9 1920x1080@60 8000000bps", video.ToString());

			AudioEncoderConfig audio = new AudioEncoderConfig(48_000, 2, AudioCodec.AAC, 192);
			Assert.AreEqual(48_000, audio.SampleRate);
			Assert.AreEqual(2, audio.Channels);
			Assert.AreEqual(AudioCodec.AAC, audio.Codec);
			Assert.AreEqual(192, audio.BitrateKbps);
			Assert.AreEqual("AAC 48000Hz x2 192kbps", audio.ToString());
		}

		[Test]
		public void Contracts_AreImplementableByAForeignCompositionRoot()
		{
			FakeVideoSettings video = new FakeVideoSettings { Codec = VideoCodec.AV1, FrameRate = 30, Resolution = Resolution.HD720 };
			FakeAudioSettings audio = new FakeAudioSettings { Source = AudioSourceKind.SystemLoopback, Codec = AudioCodec.Opus };
			FakeEncoderSettings encoder = new FakeEncoderSettings { Preset = EncoderPreset.Fast, PixelFormat = PixelFormat.BGRA32 };
			FakeConfiguration configuration = new FakeConfiguration(video, audio, encoder);

			Assert.AreEqual(RecordingMode.VideoAudio, configuration.Mode);
			Assert.AreEqual("session.mkv", configuration.OutputFilePath);
			Assert.AreSame(video, configuration.Video);
			Assert.AreSame(audio, configuration.Audio);
			Assert.AreSame(encoder, configuration.Encoder);

			CaptureSourceStub source = new CaptureSourceStub();
			IVideoFrame received = null;
			source.FrameReady += frame => received = frame;
			source.PumpMainThread();
			Assert.IsTrue(source.Pumped, "IMainThreadPumped must be implementable and pumpable.");
			Assert.AreEqual(CaptureSourceKind.Region, source.Kind);
			Assert.IsNotNull(received, "The capture source must push frames through FrameReady.");
			Assert.AreEqual(500, received.PtsTicks);
			Assert.IsTrue(received.TimeBase.Equals(TimeBase.Default));
			Assert.AreEqual(PixelFormat.RGBA32, received.Format);
			Assert.AreEqual(4, received.Data.Length);
		}

		private sealed class FakeVideoSettings : IVideoSettings
		{
			public VideoCodec Codec { get; set; }

			public int FrameRate { get; set; }

			public Resolution Resolution { get; set; }

			public int DisplayIndex { get; set; }

			public bool CaptureCursor { get; set; }

			public CaptureRegion CaptureRegion { get; set; }
		}

		private sealed class FakeAudioSettings : IAudioSettings
		{
			public AudioSourceKind Source { get; set; }

			public AudioCodec Codec { get; set; }

			public int Bitrate { get; set; }

			public int SampleRate { get; set; }

			public int Channels { get; set; }

			public string DeviceName { get; set; }
		}

		private sealed class FakeEncoderSettings : IEncoderSettings
		{
			public EncoderPreset Preset { get; set; }

			public int Bitrate { get; set; }

			public bool UseConstantQuality { get; set; }

			public int Quality { get; set; }

			public PixelFormat PixelFormat { get; set; }
		}

		private sealed class FakeConfiguration : IRecordingConfiguration
		{
			private readonly IVideoSettings video;
			private readonly IAudioSettings audio;
			private readonly IEncoderSettings encoder;

			public FakeConfiguration(IVideoSettings video, IAudioSettings audio, IEncoderSettings encoder)
			{
				this.video = video;
				this.audio = audio;
				this.encoder = encoder;
			}

			public string OutputFilePath => "session.mkv";

			public RecordingMode Mode => RecordingMode.VideoAudio;

			public IVideoSettings Video => video;

			public IAudioSettings Audio => audio;

			public IEncoderSettings Encoder => encoder;
		}

		private sealed class CaptureSourceStub : ICaptureSource, IMainThreadPumped
		{
			public bool Pumped { get; private set; }

			public bool IsAvailable => true;

			public bool IsCapturing => false;

			public CaptureSourceKind Kind => CaptureSourceKind.Region;

			public event Action<IVideoFrame> FrameReady;

			public ValueTask InitializeAsync(IVideoSettings settings, CancellationToken ct) => default;

			public ValueTask StartCaptureAsync(CancellationToken ct) => default;

			public ValueTask StopCaptureAsync(CancellationToken ct) => default;

			public ValueTask DisposeAsync() => default;

			public void PumpMainThread()
			{
				Pumped = true;
				FrameReady?.Invoke(new VideoFrameStub());
			}
		}

		private sealed class VideoFrameStub : IVideoFrame
		{
			public int Width => 1;

			public int Height => 1;

			public PixelFormat Format => PixelFormat.RGBA32;

			public int StrideBytes => 4;

			public long PtsTicks => 500;

			public TimeBase TimeBase => TimeBase.Default;

			public ReadOnlyMemory<byte> Data => new byte[4];

			public void Dispose()
			{
			}
		}
	}
}