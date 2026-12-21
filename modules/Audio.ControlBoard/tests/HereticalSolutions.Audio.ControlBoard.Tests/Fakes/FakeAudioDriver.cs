using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>
	/// In-memory audio driver used to construct a real AudioEngine and exercise
	/// the control board without native audio.
	/// </summary>
	public class FakeAudioDriver : IAudioDriver
	{
		public bool SupportsExternalVoices { get; set; }

		public int ActiveVoiceCountValue { get; set; }

		public int MaxVoiceCountValue { get; set; } = 128;

		public int InitializeCalls { get; private set; }

		public bool InitializeResult { get; set; } = true;

		public int UpdateCalls { get; private set; }

		public bool DisposeCalled { get; private set; }

		public readonly List<FakeBuffer> CreatedBuffers = new List<FakeBuffer>();

		public readonly List<IBuffer> DestroyedBuffers = new List<IBuffer>();

		public readonly List<FakeVoice> PlayedVoices = new List<FakeVoice>();

		public readonly List<string> CreatedFileBuffers = new List<string>();

		public FakeAudioDriver()
		{
		}

		public AudioDriverInfo Info => new AudioDriverInfo
		{
			Name = "Fake",
			Description = "In-memory test driver",
			SupportedPlatforms = new[] { "test" },
			IsBundled = false
		};

		public AudioDriverCapabilities Capabilities => AudioDriverCapabilities.Playback;

		public bool IsInitialized => InitializeCalls > 0 && InitializeResult;

		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices() => new List<AudioDeviceInfo>();

		public bool Initialize(AudioSettings settings)
		{
			InitializeCalls++;
			return InitializeResult;
		}

		public void Shutdown()
		{
		}

		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (SupportsExternalVoices && typeof(TCapability) == typeof(IExternalVoiceSourceDriver))
				return new FakeExternalVoiceSourceDriver() as TCapability;
			return null;
		}

		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			var buffer = new FakeBuffer(name, format, audioData, this);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			CreatedFileBuffers.Add(filePath);
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 2 };
			return CreateBuffer(new byte[] { 0, 0 }, format, name ?? filePath);
		}

		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			CreatedFileBuffers.Add(filePath);
			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 2 };
			return CreateBuffer(new byte[] { 0, 0 }, format, name ?? filePath);
		}

		public void DestroyBuffer(IBuffer buffer)
		{
			DestroyedBuffers.Add(buffer);
		}

		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			return new FakeSource { Name = name ?? "FakeSource", Buffer = buffer };
		}

		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			var voice = new FakeVoice { Source = source };
			if (overrides.HasValue)
			{
				voice.Volume = overrides.Value.Volume;
				voice.Pitch = overrides.Value.Pitch;
			}
			PlayedVoices.Add(voice);
			return voice;
		}

		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		public IListener CreateListener() => null;

		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) => null;

		public float GlobalVolume { get; set; } = 1f;

		public int ActiveVoiceCount => ActiveVoiceCountValue;

		public int MaxVoiceCount => MaxVoiceCountValue;

		public void Update(float deltaTime)
		{
			UpdateCalls++;
		}

		public void Dispose()
		{
			DisposeCalled = true;
		}
	}
}