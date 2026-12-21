using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Logging;

namespace HereticalSolutions.SpatialAudio
{
	/// <summary>
	/// SpatialAudio module façade. A peer consumer of Audio.Core + drivers —
	/// like Music Player. No ControlBoard required (optional routing via buses later).
	///
	/// Owns an AudioEngine, a primary listener, and the set of live sources.
	/// Per-frame Update() pushes source positions to playing voices, syncs the
	/// listener pose into the driver, and reclaims finished one-shot voices.
	/// </summary>
	public class SpatialAudioEngine : IDisposable
	{
		private readonly AudioEngine engine;
		private readonly ILogger logger;

		private readonly List<SpatialAudioSource> sources = new List<SpatialAudioSource>();
		private readonly List<SpatialAudioListener> listeners = new List<SpatialAudioListener>();

		private SpatialAudioListener primaryListener;

		/// <summary>The underlying engine (driver selection, pools, caches).</summary>
		public AudioEngine Engine => engine;

		/// <summary>The currently active backend driver.</summary>
		public IAudioDriver ActiveDriver => engine.ActiveDriver;

		/// <summary>Primary listener (pose pushed to the driver each Update).</summary>
		public SpatialAudioListener PrimaryListener => primaryListener;

		/// <summary>All registered sources.</summary>
		public IReadOnlyList<SpatialAudioSource> Sources => sources;

		/// <summary>All registered listeners.</summary>
		public IReadOnlyList<SpatialAudioListener> Listeners => listeners;

		/// <summary>Published events (voice started/stopped, driver hot-swap, etc.).</summary>
		public AudioEventHub Events { get; } = new AudioEventHub();

		/// <summary>
		/// Creates the façade around an existing AudioEngine.
		/// </summary>
		public SpatialAudioEngine(AudioEngine engine, ILogger logger = null)
		{
			this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
			this.logger = logger;
		}

		// ──────────────────────────── Listeners ────────────────────────────

		/// <summary>
		/// Creates a spatial listener. The first one created becomes primary.
		/// </summary>
		public SpatialAudioListener CreateListener(string name = null)
		{
			if (ActiveDriver == null)
				throw new InvalidOperationException("SpatialAudioEngine: no active driver");

			var driverListener = ActiveDriver.CreateListener();
			var listener = new SpatialAudioListener(this, driverListener, name ?? "SpatialAudioListener");

			listeners.Add(listener);
			if (primaryListener == null)
				primaryListener = listener;

			return listener;
		}

		/// <summary>
		/// Creates a spatial listener at a specific pose. First one becomes primary.
		/// </summary>
		public SpatialAudioListener CreateListener(Vector3 position, Vector3 forward, Vector3 up, string name = null)
		{
			var listener = CreateListener(name);
			listener.Position = position;
			listener.Forward = forward;
			listener.Up = up;
			listener.Apply();
			return listener;
		}

		/// <summary>Sets which listener drives the backend.</summary>
		public void SetPrimaryListener(SpatialAudioListener listener)
		{
			if (listener == null) throw new ArgumentNullException(nameof(listener));
			if (!listeners.Contains(listener))
				throw new ArgumentException("Listener is not registered with this engine", nameof(listener));
			primaryListener = listener;
		}

		/// <summary>Removes and disposes a listener.</summary>
		public void DestroyListener(SpatialAudioListener listener)
		{
			if (listener == null) return;
			listeners.Remove(listener);
			if (primaryListener == listener)
				primaryListener = listeners.Count > 0 ? listeners[0] : null;
			listener.Dispose();
		}

		// ──────────────────────────── Buffers ────────────────────────────

		/// <summary>
		/// Loads a buffer through the active driver (decoded via Core), cached by path.
		/// </summary>
		public IBuffer LoadBuffer(string filePath, string name = null)
		{
			if (ActiveDriver == null)
				throw new InvalidOperationException("SpatialAudioEngine: no active driver");

			string key = name ?? filePath;
			return engine.Buffers.GetOrAdd(key, () => ActiveDriver.CreateBufferFromFile(filePath, key));
		}

		/// <summary>Creates a buffer from raw PCM.</summary>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name)
		{
			if (ActiveDriver == null)
				throw new InvalidOperationException("SpatialAudioEngine: no active driver");
			return engine.Buffers.GetOrAdd(name, () => ActiveDriver.CreateBuffer(audioData, format, name));
		}

		/// <summary>Releases a cached buffer (ref-counted).</summary>
		public void ReleaseBuffer(string name)
		{
			engine.Buffers.Release(name);
		}

		// ──────────────────────────── Sources ────────────────────────────

		/// <summary>
		/// Creates a spatial source template for a buffer.
		/// </summary>
		public SpatialAudioSource CreateSource(IBuffer buffer, string name = null)
		{
			if (ActiveDriver == null)
				throw new InvalidOperationException("SpatialAudioEngine: no active driver");

			ISource driverSource = ActiveDriver.CreateSource(buffer, name);
			var source = new SpatialAudioSource(this, driverSource);

			sources.Add(source);
			return source;
		}

		/// <summary>Removes and disposes a source and its playing voices.</summary>
		public void DestroySource(SpatialAudioSource source)
		{
			if (source == null) return;
			sources.Remove(source);
			source.Dispose();
		}

		// ──────────────────────────── Convenience play ────────────────────────────

		/// <summary>Plays a buffer as a 2D one-shot.</summary>
		public IVoice Play2D(IBuffer buffer, float volume = 1f, float pitch = 1f)
		{
			var source = CreateSource(buffer, null);
			source.Is2D = true;
			return source.Play(new VoicePlaybackSettings { Volume = volume, Pitch = pitch });
		}

		/// <summary>Plays a buffer at a world position (3D one-shot).</summary>
		public IVoice Play3D(IBuffer buffer, Vector3 position, float volume = 1f, float pitch = 1f)
		{
			var source = CreateSource(buffer, null);
			source.Position = position;
			return source.Play(new VoicePlaybackSettings { Volume = volume, Pitch = pitch });
		}

		// ──────────────────────────── Tick ────────────────────────────

		/// <summary>
		/// Per-frame update: sync listener pose, push source positions to live voices,
		/// reclaim finished one-shot voices, then update the engine.
		/// </summary>
		public void Update(float deltaTime)
		{
			if (primaryListener != null)
			{
				primaryListener.Apply();
				var spatialDriver = ActiveDriver?.GetCapability<ISpatialAudioDriver>();
				spatialDriver?.Set3DListenerPose(primaryListener.DriverListener);
			}

			for (int i = 0; i < sources.Count; i++)
				sources[i].Update(deltaTime);

			engine.Update(deltaTime);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			for (int i = sources.Count - 1; i >= 0; i--)
				sources[i].Dispose();
			sources.Clear();

			for (int i = listeners.Count - 1; i >= 0; i--)
				listeners[i].Dispose();
			listeners.Clear();
			primaryListener = null;

			engine.Dispose();
		}
	}
}
