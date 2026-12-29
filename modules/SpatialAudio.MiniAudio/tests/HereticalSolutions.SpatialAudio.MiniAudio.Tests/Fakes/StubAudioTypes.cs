using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.SpatialAudio.MiniAudio.Tests.Fakes
{
	/// <summary>
	/// Minimal in-memory buffer for the stub spatial driver: mirrors the
	/// SpatialAudio test-suite stub so the façade's buffer plumbing is
	/// exercised identically.
	/// </summary>
	public class StubBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; }

		public IAudioDriver Owner { get; }

		public BufferFormat Format { get; }

		public BufferState State => BufferState.Ready;

		public TimeSpan Duration => TimeSpan.FromSeconds(1);

		public int DataSize { get; }

		public bool IsStreaming { get; }

		public IReadOnlyList<float> Samples { get; } = new List<float>();

		public bool Disposed { get; private set; }

		public StubBuffer(IAudioDriver owner, string name, BufferFormat format, bool isStreaming = false, int dataSize = 64)
		{
			Owner = owner;
			Name = name;
			Format = format;
			IsStreaming = isStreaming;
			DataSize = dataSize;
		}

		public void Dispose()
		{
			Disposed = true;
		}
	}

	/// <summary>
	/// Minimal voice for the stub spatial driver; state is driven by the test
	/// (playing by default, forceable to stopped for reclamation tests).
	/// </summary>
	public class StubVoice : IVoice
	{
		public Guid Id { get; } = Guid.NewGuid();

		public ISource Source { get; }

		public VoiceState State { get; set; } = VoiceState.Playing;

		public bool IsPlaying => State == VoiceState.Playing;

		public bool IsPaused => State == VoiceState.Paused;

		public bool IsStopped => State == VoiceState.Stopped;

		public float Volume { get; set; } = 1f;

		public float Pitch { get; set; } = 1f;

		public Vector3? Position { get; set; }

		public Vector3? Velocity { get; set; }

		public float ElapsedTime { get; set; }

		public float TotalDuration { get; set; } = 1f;

		public float NormalizedTime => 0f;

		public bool StopCalled { get; private set; }

		public bool Disposed { get; private set; }

		public StubVoice(ISource source)
		{
			Source = source;
		}

		public void ForceStop()
		{
			State = VoiceState.Stopped;
		}

		public void Pause()
		{
			State = VoiceState.Paused;
		}

		public void Resume()
		{
			State = VoiceState.Playing;
		}

		public void Stop()
		{
			StopCalled = true;
			State = VoiceState.Stopped;
		}

		public void Stop(float fadeOutSeconds)
		{
			Stop();
		}

		public void Seek(float seconds)
		{
			ElapsedTime = seconds;
		}

		public void Dispose()
		{
			Disposed = true;
		}
	}

	/// <summary>Minimal source template for the stub spatial driver.</summary>
	public class StubSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; }

		public IBuffer Buffer { get; }

		public float DefaultVolume { get; set; } = 1f;

		public float DefaultPitch { get; set; } = 1f;

		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		public string[] Tags { get; set; } = Array.Empty<string>();

		public SpatialSettings Spatial { get; set; }

		public List<IVoice> SpawnedVoices { get; } = new List<IVoice>();

		public bool Disposed { get; private set; }

		public StubSource(IBuffer buffer, string name)
		{
			Buffer = buffer;
			Name = name;
		}

		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			var voice = new StubVoice(this);
			SpawnedVoices.Add(voice);
			return voice;
		}

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = new StubVoice(this) { Position = position };
			SpawnedVoices.Add(voice);
			return voice;
		}

		public void Dispose()
		{
			Disposed = true;
		}
	}

	/// <summary>Minimal listener for the stub spatial driver.</summary>
	public class StubListener : IListener
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; set; }

		public Vector3 Position { get; set; }

		public Vector3 Forward { get; set; } = Vector3.UnitZ;

		public Vector3 Up { get; set; } = Vector3.UnitY;

		public Vector3 Velocity { get; set; }

		public bool Disposed { get; private set; }

		public void Dispose()
		{
			Disposed = true;
		}
	}

	/// <summary>
	/// Stub spatial driver: the plain driver surface plus the
	/// ISpatialAudioDriver capability, recording every spatialization push the
	/// façade makes. Mirrors the SpatialAudio test-suite stub.
	/// </summary>
	public class StubSpatialAudioDriver : IAudioDriver, ISpatialAudioDriver
	{
		public List<(IVoice Voice, Vector3 Position)> SourcePositionCalls { get; } =
			new List<(IVoice, Vector3)>();

		public List<(IVoice Voice, Vector3 Velocity)> SourceVelocityCalls { get; } =
			new List<(IVoice, Vector3)>();

		public List<IListener> ListenerPoseCalls { get; } = new List<IListener>();

		public List<(IVoice Voice, DistanceModel Model, float RolloffFactor)> AttenuationCalls { get; } =
			new List<(IVoice, DistanceModel, float)>();

		public List<(IVoice Voice, float MinDistance, float MaxDistance)> MinMaxDistanceCalls { get; } =
			new List<(IVoice, float, float)>();

		public List<(IVoice Voice, float DopplerFactor)> DopplerCalls { get; } =
			new List<(IVoice, float)>();

		public List<StubBuffer> CreatedBuffers { get; } = new List<StubBuffer>();

		public List<StubSource> CreatedSources { get; } = new List<StubSource>();

		public List<StubListener> CreatedListeners { get; } = new List<StubListener>();

		public bool Initialized { get; private set; }

		public AudioDriverInfo Info => new AudioDriverInfo
		{
			Name = "StubSpatial",
			Description = "Test stub spatial driver",
			SupportedPlatforms = new[] { "test" },
			IsBundled = false
		};

		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial;

		public bool IsInitialized => Initialized;

		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices() => new List<AudioDeviceInfo>();

		public bool Initialize(AudioSettings settings)
		{
			Initialized = true;
			return true;
		}

		public void Shutdown()
		{
			Initialized = false;
		}

		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (typeof(TCapability).IsInstanceOfType(this))
				return (TCapability)(object)this;
			return null;
		}

		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			var buffer = new StubBuffer(this, name, format, dataSize: audioData?.Length ?? 0);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			var buffer = new StubBuffer(this, name, default);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			var buffer = new StubBuffer(this, name, default, isStreaming: true);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public void DestroyBuffer(IBuffer buffer)
		{
		}

		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			var source = new StubSource(buffer, name);
			CreatedSources.Add(source);
			return source;
		}

		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			return new StubVoice(source);
		}

		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			return new StubVoice(source) { Position = position };
		}

		public IListener CreateListener()
		{
			var listener = new StubListener();
			CreatedListeners.Add(listener);
			return listener;
		}

		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up)
		{
			var listener = new StubListener { Position = position, Forward = forward, Up = up };
			CreatedListeners.Add(listener);
			return listener;
		}

		public float GlobalVolume { get; set; } = 1f;

		public int ActiveVoiceCount => 0;

		public int MaxVoiceCount => 32;

		public void Update(float deltaTime)
		{
		}

		public float SpeedOfSound { get; set; } = 343f;

		public void Set3DSourcePosition(IVoice voice, Vector3 position)
		{
			SourcePositionCalls.Add((voice, position));
		}

		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity)
		{
			SourceVelocityCalls.Add((voice, velocity));
		}

		public void Set3DListenerPose(IListener listener)
		{
			ListenerPoseCalls.Add(listener);
		}

		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor)
		{
			AttenuationCalls.Add((voice, model, rolloffFactor));
		}

		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance)
		{
			MinMaxDistanceCalls.Add((voice, minDistance, maxDistance));
		}

		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor)
		{
			DopplerCalls.Add((voice, dopplerFactor));
		}

		public void Dispose()
		{
		}
	}
}