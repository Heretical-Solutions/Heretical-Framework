using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.MiniAudio
{
	/// <summary>
	/// Registers the MiniAudio driver with the audio driver catalog.
	/// </summary>
	public static class MiniAudioDriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			Core.DriverCatalog.RegisterDriverType(typeof(MiniAudioDriver));
		}
	}

	/// <summary>
	/// MiniAudio backend driver. On Initialize it probes the native library
	/// (miniaudio.dll / libminiaudio.so / libminiaudio.dylib). Playback,
	/// spatial and listener features route through the native miniaudio node
	/// graph (3D).
	/// When the native library is not loadable the driver reports "not
	/// initialized" (not a fake success).
	/// </summary>
	public class MiniAudioDriver : IAudioDriver
	{
		private MiniAudioEngineHandle engine;
		private readonly ILogger logger;
		private float globalVolume = 1.0f;

		private readonly List<MiniAudioVoice> activeVoices = new List<MiniAudioVoice>();
		private readonly List<MiniAudioBuffer> buffers = new List<MiniAudioBuffer>();

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "MiniAudio",
			Description = "MiniAudio backend (native probe-based)",
			SupportedPlatforms = new[] { "Windows", "macOS", "Linux", "Android", "iOS", "WebGL" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial;

	/// <inheritdoc/>
	public bool IsInitialized => engine != null && engine.IsEngineAlive;

		/// <summary>Parameterless ctor for catalog discovery.</summary>
		public MiniAudioDriver() { }

		/// <summary>Ctor with framework logger.</summary>
		public MiniAudioDriver(ILogger logger)
		{
			this.logger = logger;
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (IsInitialized)
				return true;

			try
			{
				engine = new MiniAudioEngineHandle();
				engine.EnsureInitialized();
			}
			catch (DllNotFoundException)
			{
				engine?.Dispose();
				engine = null;
				logger?.LogWarning("MiniAudio driver: native library not loadable — driver inactive. Ship miniaudio.dll / libminiaudio.so / libminiaudio.dylib in Plugins/Native/miniaudio/.");
				return false;
			}
			catch (EntryPointNotFoundException)
			{
				engine?.Dispose();
				engine = null;
				logger?.LogError("MiniAudio driver: native library found but exports not compatible.");
				return false;
			}
			catch (Exception ex)
			{
				engine?.Dispose();
				engine = null;
				logger?.LogError($"MiniAudio driver init failed: {ex.Message}");
				return false;
			}

			logger?.Log("MiniAudio driver initialized");
			return true;
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			lock (activeVoices)
			{
				foreach (var voice in activeVoices)
					voice.Dispose();
				activeVoices.Clear();
			}

			lock (buffers)
			{
				foreach (var buf in buffers)
					buf.Dispose();
				buffers.Clear();
			}

			engine?.Dispose();
			engine = null;
		}

		internal MiniAudioEngineHandle GetEngine()
		{
			if (!IsInitialized)
				throw new InvalidOperationException("MiniAudio driver not initialized");
			return engine;
		}

		/// <inheritdoc/>
		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (typeof(TCapability).IsAssignableFrom(GetType()))
				return this as TCapability;
			return null;
		}

		/// <inheritdoc/>
		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices()
		{
			return new List<AudioDeviceInfo>
			{
				new AudioDeviceInfo
				{
					Id = "miniaudio-default",
					Name = "MiniAudio Default Output",
					IsDefault = true
				}
			};
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			var buffer = new MiniAudioBuffer(this, audioData, format, name ?? "MiniAudioBuffer");
			buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			// The native side decodes via file path. Keep a path-forward buffer.
			var buffer = new MiniAudioSourceBuffer(this, filePath, name ?? System.IO.Path.GetFileName(filePath));
			buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			return CreateBufferFromFile(filePath, name);
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			if (buffer == null) return;
			buffers.Remove(buffer as MiniAudioBuffer);
			(buffer as IDisposable)?.Dispose();
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!(source is MiniAudioSource))
				throw new ArgumentException("Not a MiniAudio source", nameof(source));

			if (!IsInitialized)
				throw new InvalidOperationException("MiniAudio driver not initialized");

			var voice = new MiniAudioVoice(this, (MiniAudioSource)source)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};
			voice.Play();
			lock (activeVoices)
				activeVoices.Add(voice);
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (MiniAudioVoice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new MiniAudioListener(this, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new MiniAudioListener(this, position, forward, up);

		/// <summary>
		/// Creates a MiniAudio source template wrapping a driver-owned buffer.
		/// </summary>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is MiniAudioBuffer mpb))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new MiniAudioSource(this, mpb, name);
		}

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set
			{
				globalVolume = Math.Clamp(value, 0.0f, 1.0f);
				if (IsInitialized)
				{
					unsafe
					{
						MiniAudioNative.ma_engine_set_volume((void*)engine.EnginePtr, globalVolume);
					}
				}
			}
		}

		/// <inheritdoc/>
		public int ActiveVoiceCount
		{
			get
			{
				lock (activeVoices)
				{
					int count = 0;
					foreach (var v in activeVoices)
						if (v.State == VoiceState.Playing)
							count++;
					return count;
				}
			}
		}

		/// <inheritdoc/>
		public int MaxVoiceCount => 128;

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					if (!voice.IsStopped)
						continue;
					voice.Dispose();
					activeVoices.RemoveAt(i);
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}

	/// <summary>Buffer implementation wrapping PCM bytes.</summary>
	public class MiniAudioBuffer : IBuffer
	{
		private readonly MiniAudioDriver driver;
		private readonly byte[] data;
		private readonly TimeSpan duration;
		private bool disposed;

		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; }
		public IAudioDriver Owner => driver;
		public BufferFormat Format { get; }
		public BufferState State => disposed ? BufferState.Failed : BufferState.Ready;
		public TimeSpan Duration => duration;
		public int DataSize => data?.Length ?? 0;
		public bool IsStreaming => false;
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		internal byte[] RawData => data;

		public MiniAudioBuffer(MiniAudioDriver driver, byte[] data, BufferFormat format, string name)
		{
			this.driver = driver;
			this.data = data;
			Format = format;
			Name = name;

			int bytesPerFrame = Math.Max(1, format.BitDepth / 8) * Math.Max(1, format.Channels);
			duration = format.SampleRate > 0 && data != null
				? TimeSpan.FromSeconds(DataSize / (double)(format.SampleRate * bytesPerFrame))
				: TimeSpan.Zero;
		}

		public void Dispose() => disposed = true;
	}

	/// <summary>Buffer that holds a file path (deferring actual upload to the native side).</summary>
	public class MiniAudioSourceBuffer : MiniAudioBuffer
	{
		public string FilePath { get; }

		public MiniAudioSourceBuffer(MiniAudioDriver driver, string filePath, string name)
			: base(driver, new byte[0], new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 0 }, name)
		{
			FilePath = filePath;
		}
	}
}
