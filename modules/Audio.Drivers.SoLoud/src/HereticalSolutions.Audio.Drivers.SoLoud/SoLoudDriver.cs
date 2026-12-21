using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// SoLoud backend driver via Sharploud.
	/// Full 3D positional support (SoLoud's play3d / set3dSourceParameters),
	/// Doppler factor, min/max distance, attenuation models.
	/// Truthful capability set: no HRTF (SoLoud has none), no occlusion.
	/// Native binary availability is probe-detected: Sharploud bundles
	/// soloud_x64.dll (Windows x64). On platforms without the native lib,
	/// Initialize() fails cleanly.
	/// </summary>
	public class SoLoudDriver :
		IAudioDriver,
		ISpatialAudioDriver
	{
		private global::SoLoud.Soloud soloud;
		private readonly ILogger logger;
		private bool initialized = false;
		private float globalVolume = 1.0f;
		private float speedOfSound = 343.0f;

		private readonly List<SoLoudVoice> activeVoices = new List<SoLoudVoice>();
		private readonly List<SoLoudBuffer> buffers = new List<SoLoudBuffer>();

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "SoLoud",
			Description = "SoLoud backend via Sharploud (3D positional, no HRTF)",
			SupportedPlatforms = new[] { "Windows", "macOS", "Linux", "Android", "iOS" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback |
			AudioDriverCapabilities.Spatial |
			AudioDriverCapabilities.Streaming;

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>Ctor for catalog discovery.</summary>
		public SoLoudDriver() { }

		/// <summary>Ctor with framework logger.</summary>
		public SoLoudDriver(ILogger logger)
		{
			this.logger = logger;
		}

		internal global::SoLoud.Soloud GetSoloud()
		{
			if (!initialized)
				throw new InvalidOperationException("SoLoud driver not initialized");
			return soloud;
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (initialized)
				return true;

			// Native presence is probed best-effort (dlopen/LoadLibrary) where possible.
			// Inside Unity's Editor/player, plugins resolve via Unity's own loader, not
			// dlopen search paths — so a failed probe is NOT fatal; Sharploud's own
			// DllImport resolution gets the final say. Sharploud's ctor is lazy (its first
			// native call is init()), so a failed attempt throws at init() and the wrapper
			// is suppressed before its native finalizer can crash the process.
			bool? probed = ProbeNativeLibrary();
			if (probed.HasValue && probed.Value == false)
				logger?.Log("SoLoud driver: dlopen probe found no soloud library — attempting managed DllImport resolution (Unity plugin path).");

			try
			{
				soloud = new global::SoLoud.Soloud();

				// flags=0 (default), backend=0 (auto), samplerate=0 (device native),
				// bufferSize=0 (auto), channels=0 (device native)
				int result = soloud.init(0, 0,
					settings.SampleRate > 0 ? (uint)settings.SampleRate : 0u,
					settings.BufferSize > 0 ? (uint)settings.BufferSize : 0u,
					0);
				if (result != 0)
				{
					logger?.LogError($"SoLoud init failed: {soloud.getErrorString(result)}");
					soloud = null;
					return false;
				}

				speedOfSound = 343.0f;
				soloud.set3dSoundSpeed(speedOfSound);

				initialized = true;
				logger?.Log($"SoLoud driver initialized (backend: {soloud.getBackendString()})");
				return true;
			}
			catch (DllNotFoundException)
			{
				logger?.LogWarning("SoLoud driver: soloud native library not loadable — driver inactive. Ship soloud_x64.dll (Win64) / libsoloud.so / libsoloud.dylib in Plugins/Native/soloud/.");
				SafeAbandonSoloud();
				return false;
			}
			catch (EntryPointNotFoundException ex)
			{
				logger?.LogError($"SoLoud driver: native library incompatible: {ex.Message}");
				SafeAbandonSoloud();
				return false;
			}
			catch (Exception ex)
			{
				logger?.LogError($"SoLoud driver init failed: {ex.Message}");
				SafeAbandonSoloud();
				return false;
			}
		}

		// Probes whether the soloud native library is loadable without constructing
		// Sharploud's Soloud (whose ctor/finalizer P/Invoke unconditionally).
		// Returns null when the probe mechanism itself is unavailable (e.g. Mono).
		private static bool? ProbeNativeLibrary()
		{
			// Mono (Unity Editor) doesn't always expose dl/dlopen entry points — detect
			// probe capability first; if absent, report "unknown" and let Sharploud's
			// own DllImport resolution attempt the load.
			bool probeCapable = NativeProbe.IsProbeCapable;
			if (!probeCapable)
				return null;

			string[] candidates = { "soloud_x64", "libsoloud_x64.so", "libsoloud_x64.dll", "soloud_x64.dll", "libsoloud.so", "libsoloud.dylib" };
			foreach (var name in candidates)
			{
				if (NativeProbe.TryLoad(name))
					return true;
			}
			return false;
		}

		private static class NativeProbe
		{
			[System.Runtime.InteropServices.DllImport("dl", EntryPoint = "dlopen")]
			private static extern IntPtr dlopen(string filename, int flags);

			[System.Runtime.InteropServices.DllImport("dl", EntryPoint = "dlclose")]
			private static extern int dlclose(IntPtr handle);

			[System.Runtime.InteropServices.DllImport("kernel32", EntryPoint = "LoadLibrary", SetLastError = true)]
			private static extern IntPtr LoadLibrary(string lpFileName);

			[System.Runtime.InteropServices.DllImport("kernel32", EntryPoint = "FreeLibrary", SetLastError = true)]
			private static extern bool FreeLibrary(IntPtr hModule);

			private static bool? probeCapable;

			/// <summary>True when the dlopen/LoadLibrary entry points resolve on this runtime.</summary>
			internal static bool IsProbeCapable
			{
				get
				{
					if (probeCapable.HasValue) return probeCapable.Value;
					try
					{
						if (Environment.OSVersion.Platform == PlatformID.Unix
							|| Environment.OSVersion.Platform == PlatformID.MacOSX
							|| (int)Environment.OSVersion.Platform == 128)
						{
							IntPtr self = dlopen(null, 1 /* RTLD_LAZY */);
							if (self != IntPtr.Zero) dlclose(self);
							probeCapable = true;
						}
						else
						{
							probeCapable = true;
						}
					}
					catch
					{
						probeCapable = false;
					}
					return probeCapable.Value;
				}
			}

			public static bool TryLoad(string name)
			{
				try
				{
					IntPtr h = IntPtr.Zero;
					if (Environment.OSVersion.Platform == PlatformID.Unix
						|| Environment.OSVersion.Platform == PlatformID.MacOSX
						|| (int)Environment.OSVersion.Platform == 128 /* old Mono Linux */)
					{
						h = dlopen(name, 2 /* RTLD_NOW */);
						if (h != IntPtr.Zero) { dlclose(h); return true; }
					}
					else
					{
						h = LoadLibrary(name);
						if (h != IntPtr.Zero) { FreeLibrary(h); return true; }
					}
				}
				catch (DllNotFoundException) { /* probe target itself missing on this OS */ }
				catch (EntryPointNotFoundException) { }
				catch (Exception) { }
				return false;
			}
		}

		// Sharploud's finalizer P/Invokes Soloud_destroy even after a failed init; when the
		// native library is missing that crashes the process on the finalizer thread.
		// Suppress finalization on any init failure path (and after Shutdown's deinit).
		private void SafeAbandonSoloud()
		{
			if (soloud != null)
			{
				try { System.GC.SuppressFinalize(soloud); } catch { }
				soloud = null;
			}
		}
		/// <inheritdoc/>
		public void Shutdown()
		{
			if (!initialized) return;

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

			try { soloud.deinit(); } catch { }
			try { System.GC.SuppressFinalize(soloud); } catch { }
			soloud = null;
			initialized = false;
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
			// SoLoud's backend hides device enumeration. Report the backend identity.
			return new List<AudioDeviceInfo>
			{
				new AudioDeviceInfo
				{
					Id = "soloud-backend",
					Name = initialized ? soloud.getBackendString() : "SoLoud backend",
					IsDefault = true
				}
			};
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("SoLoud driver not initialized");

			var buffer = new SoLoudBuffer(this, audioData, format, name ?? "SoLoudBuffer");
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("SoLoud driver not initialized");

			var buffer = SoLoudBuffer.FromFile(this, filePath, name ?? filePath);
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("SoLoud driver not initialized");

			var buffer = SoLoudBuffer.FromFileStreaming(this, filePath, name ?? filePath);
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			if (buffer == null) return;
			lock (buffers) buffers.Remove(buffer as SoLoudBuffer);
			(buffer as IDisposable)?.Dispose();
		}

		/// <summary>Creates a source template wrapping a driver-owned buffer.</summary>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is SoLoudBuffer sb))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new SoLoudSource(this, sb, name);
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!(source is SoLoudSource ss))
				throw new ArgumentException("Not a SoLoud source", nameof(source));

			if (!initialized)
				throw new InvalidOperationException("SoLoud driver not initialized");

			var voice = new SoLoudVoice(this, ss)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};

			if (overrides.HasValue && overrides.Value.Mode != PlaybackMode.OneShot)
				voice.SetPlaybackMode(overrides.Value.Mode);

			voice.Play();
			lock (activeVoices) activeVoices.Add(voice);
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (SoLoudVoice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new SoLoudListener(this, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new SoLoudListener(this, position, forward, up);

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set
			{
				globalVolume = Math.Clamp(value, 0.0f, 1.0f);
				if (initialized)
					soloud.setGlobalVolume(globalVolume);
			}
		}

		/// <inheritdoc/>
		public int ActiveVoiceCount => initialized ? (int)soloud.getActiveVoiceCount() : 0;

		/// <inheritdoc/>
		public int MaxVoiceCount => initialized ? (int)soloud.getMaxActiveVoiceCount() : 128;

		// ──────────── ISpatialAudioDriver ────────────

		/// <inheritdoc/>
		public float SpeedOfSound
		{
			get => speedOfSound;
			set
			{
				speedOfSound = value;
				if (initialized)
					soloud.set3dSoundSpeed(value);
			}
		}

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position) =>
			AsSoLoudVoice(voice).Position = position;

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity) =>
			AsSoLoudVoice(voice).Velocity = velocity;

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener)
		{
			if (!initialized || listener == null) return;
			soloud.set3dListenerParameters(
				listener.Position.X, listener.Position.Y, listener.Position.Z,
				listener.Forward.X, listener.Forward.Y, listener.Forward.Z,
				listener.Up.X, listener.Up.Y, listener.Up.Z,
				listener.Velocity.X, listener.Velocity.Y, listener.Velocity.Z);
		}

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor) =>
			AsSoLoudVoice(voice).SetDistanceModel(model, rolloffFactor);

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance) =>
			AsSoLoudVoice(voice).SetMinMaxDistance(minDistance, maxDistance);

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor) =>
			AsSoLoudVoice(voice).SetDoppler(dopplerFactor);

		private SoLoudVoice AsSoLoudVoice(IVoice voice)
		{
			var sv = voice as SoLoudVoice;
			if (sv == null)
				throw new ArgumentException("Voice is not a SoLoud voice", nameof(voice));
			return sv;
		}

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			if (!initialized) return;

			soloud.update3dAudio();

			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					voice.SyncState();
					if (voice.IsStopped)
					{
						voice.Dispose();
						activeVoices.RemoveAt(i);
					}
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}
}
