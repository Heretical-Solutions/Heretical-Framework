using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Audio.Core.Tests.Fakes
{
	/// <summary>
	/// Configurable stub audio driver for engine/selector/catalog tests.
	/// Has a public parameterless constructor so DriverCatalog can instantiate it.
	/// </summary>
	public class TestAudioDriver : IAudioDriver
	{
		public string DriverName { get; set; } = "TestDriver";
		public AudioDriverCapabilities DriverCapabilities { get; set; } = AudioDriverCapabilities.Playback;
		public bool InitializeSucceeds { get; set; } = true;

		public int InitializeCount { get; private set; }
		public int UpdateCount { get; private set; }
		public int PlayCount { get; private set; }
		public int DisposeCount { get; private set; }
		public bool IsInitialized { get; private set; }
		public float GlobalVolume { get; set; } = 1f;

		public AudioDriverInfo Info => new AudioDriverInfo { Name = DriverName, IsBundled = false };
		public AudioDriverCapabilities Capabilities => DriverCapabilities;
		public int ActiveVoiceCount => 0;
		public int MaxVoiceCount => 32;

		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices() => Array.Empty<AudioDeviceInfo>();

		public bool Initialize(AudioSettings settings)
		{
			InitializeCount++;
			IsInitialized = InitializeSucceeds;
			return InitializeSucceeds;
		}

		public void Shutdown() => IsInitialized = false;

		public TCapability GetCapability<TCapability>() where TCapability : class => null;

		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null) => null;
		public IBuffer CreateBufferFromFile(string filePath, string name = null) => null;
		public IBuffer CreateStreamingBuffer(string filePath, string name = null) => null;
		public void DestroyBuffer(IBuffer buffer) { }
		public ISource CreateSource(IBuffer buffer, string name = null) => null;

		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			PlayCount++;
			return new TestVoice
			{
				Source = source,
				Volume = overrides.HasValue ? overrides.Value.Volume : 1f,
				Pitch = overrides.HasValue ? overrides.Value.Pitch : 1f,
			};
		}

		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null) => Play(source, overrides);

		public IListener CreateListener() => null;
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) => null;

		public void Update(float deltaTime) => UpdateCount++;

		public void Dispose() => DisposeCount++;
	}

	/// <summary>Stub voice recording playback-property mutations and disposal.</summary>
	public class TestVoice : IVoice
	{
		public Guid Id { get; } = Guid.NewGuid();
		public ISource Source { get; set; }
		public VoiceState State { get; set; } = VoiceState.Stopped;
		public bool IsPlaying => State == VoiceState.Playing;
		public bool IsPaused => State == VoiceState.Paused;
		public bool IsStopped => State == VoiceState.Stopped;
		public float Volume { get; set; } = 1f;
		public float Pitch { get; set; } = 1f;
		public Vector3? Position { get; set; }
		public Vector3? Velocity { get; set; }
		public float ElapsedTime { get; set; }
		public float TotalDuration { get; set; }
		public float NormalizedTime { get; set; }
		public int PauseCount { get; private set; }
		public int ResumeCount { get; private set; }
		public int StopCount { get; private set; }
		public int SeekCount { get; private set; }
		public int DisposeCount { get; private set; }

		public void Pause() { PauseCount++; State = VoiceState.Paused; }
		public void Resume() { ResumeCount++; State = VoiceState.Playing; }
		public void Stop() { StopCount++; State = VoiceState.Stopped; }
		public void Stop(float fadeOutSeconds) { StopCount++; State = VoiceState.Stopped; }
		public void Seek(float seconds) => SeekCount++;
		public void Dispose() => DisposeCount++;
	}

	/// <summary>Stub source template with configurable spatial settings.</summary>
	public class TestSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; set; } = "TestSource";
		public IBuffer Buffer { get; set; }
		public float DefaultVolume { get; set; } = 1f;
		public float DefaultPitch { get; set; } = 1f;
		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;
		public SpatialSettings Spatial { get; set; }
		public string[] Tags { get; set; } = Array.Empty<string>();
		public int PlayCount { get; private set; }
		public int PlayAtCount { get; private set; }
		public int DisposeCount { get; private set; }

		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			PlayCount++;
			return new TestVoice { Source = this };
		}

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			PlayAtCount++;
			return new TestVoice { Source = this, Position = position };
		}

		public void Dispose() => DisposeCount++;
	}

	/// <summary>Stub buffer with a configurable reported DataSize (no real allocation).</summary>
	public class TestBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; set; } = "TestBuffer";
		public IAudioDriver Owner { get; set; }
		public BufferFormat Format { get; set; }
		public BufferState State { get; set; } = BufferState.Ready;
		public TimeSpan Duration { get; set; }
		public int DataSize { get; set; }
		public bool IsStreaming { get; set; }
		public IReadOnlyList<float> Samples { get; set; } = Array.Empty<float>();
		public int DisposeCount { get; private set; }

		public void Dispose() => DisposeCount++;
	}
}