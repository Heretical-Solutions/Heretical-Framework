using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.SpatialAudio.Tests.Fakes
{
	/// <summary>Minimal in-memory buffer for driver stubs.</summary>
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

	/// <summary>Minimal voice for driver stubs; state is driven by the test.</summary>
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

	/// <summary>Minimal source template for driver stubs; records every play call.</summary>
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

		public List<VoicePlaybackSettings?> PlayCalls { get; } = new List<VoicePlaybackSettings?>();

		public List<(Vector3 Position, VoicePlaybackSettings? Overrides)> PlayAtCalls { get; } =
			new List<(Vector3, VoicePlaybackSettings?)>();

		public List<IVoice> SpawnedVoices { get; } = new List<IVoice>();

		public bool Disposed { get; private set; }

		public StubSource(IBuffer buffer, string name)
		{
			Buffer = buffer;
			Name = name;
		}

		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			PlayCalls.Add(overrides);
			var voice = new StubVoice(this);
			SpawnedVoices.Add(voice);
			return voice;
		}

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			PlayAtCalls.Add((position, overrides));
			var voice = new StubVoice(this) { Position = position };
			SpawnedVoices.Add(voice);
			return voice;
		}

		public void Dispose()
		{
			Disposed = true;
		}
	}

	/// <summary>Minimal listener for driver stubs.</summary>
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
	/// Plain driver stub: implements IAudioDriver only (no spatialization capability),
	/// used to exercise the façade's 2D/no-capability fallback paths.
	/// </summary>
	public class StubAudioDriver : IAudioDriver
	{
		public int InitializeCalls { get; private set; }

		public int ShutdownCalls { get; private set; }

		public int CreateBufferCalls { get; private set; }

		public int CreateBufferFromFileCalls { get; private set; }

		public int CreateStreamingBufferCalls { get; private set; }

		public int DestroyBufferCalls { get; private set; }

		public int CreateSourceCalls { get; private set; }

		public int CreateListenerCalls { get; private set; }

		public int UpdateCalls { get; private set; }

		public int DisposeCalls { get; private set; }

		public bool Disposed { get; private set; }

		public List<StubBuffer> CreatedBuffers { get; } = new List<StubBuffer>();

		public List<StubSource> CreatedSources { get; } = new List<StubSource>();

		public List<StubListener> CreatedListeners { get; } = new List<StubListener>();

		public bool Initialized { get; private set; }

		public virtual AudioDriverInfo Info => new AudioDriverInfo
		{
			Name = GetType().Name,
			Description = "Test stub driver",
			SupportedPlatforms = new[] { "test" },
			IsBundled = false
		};

		public virtual AudioDriverCapabilities Capabilities => AudioDriverCapabilities.None;

		public bool IsInitialized => Initialized;

		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices() => new List<AudioDeviceInfo>();

		public bool Initialize(AudioSettings settings)
		{
			InitializeCalls++;
			Initialized = true;
			return true;
		}

		public void Shutdown()
		{
			ShutdownCalls++;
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
			CreateBufferCalls++;
			var buffer = new StubBuffer(this, name, format, dataSize: audioData?.Length ?? 0);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			CreateBufferFromFileCalls++;
			var buffer = new StubBuffer(this, name, default);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			CreateStreamingBufferCalls++;
			var buffer = new StubBuffer(this, name, default, isStreaming: true);
			CreatedBuffers.Add(buffer);
			return buffer;
		}

		public void DestroyBuffer(IBuffer buffer)
		{
			DestroyBufferCalls++;
		}

		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			CreateSourceCalls++;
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
			CreateListenerCalls++;
			var listener = new StubListener();
			CreatedListeners.Add(listener);
			return listener;
		}

		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up)
		{
			CreateListenerCalls++;
			var listener = new StubListener { Position = position, Forward = forward, Up = up };
			CreatedListeners.Add(listener);
			return listener;
		}

		public float GlobalVolume { get; set; } = 1f;

		public int ActiveVoiceCount => 0;

		public int MaxVoiceCount => 32;

		public void Update(float deltaTime)
		{
			UpdateCalls++;
		}

		public void Dispose()
		{
			DisposeCalls++;
			Disposed = true;
		}
	}

	/// <summary>
	/// Spatial driver stub: the plain driver plus the landed ISpatialAudioDriver capability,
	/// recording every spatialization push the façade makes.
	/// </summary>
	public class StubSpatialAudioDriver : StubAudioDriver, ISpatialAudioDriver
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

		public override AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial;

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
	}

	/// <summary>
	/// Shared test plumbing: registers the spatial stub in the landed DriverCatalog (idempotent)
	/// and constructs a real AudioEngine over it, exactly as a consumer would.
	/// </summary>
	public static class StubDriverCatalog
	{
		public static void EnsureRegistered()
		{
			Audio.Core.DriverCatalog.RegisterDriverType(typeof(StubSpatialAudioDriver));
		}

		public static Audio.Core.AudioEngine CreateEngine()
		{
			EnsureRegistered();
			return new Audio.Core.AudioEngine(new AudioSettings());
		}
	}
}