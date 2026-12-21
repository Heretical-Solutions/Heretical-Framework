using System;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio;
using UnityEngine;

namespace HereticalSolutions.SpatialAudio.Unity
{
	/// <summary>
	/// Scene-level owner of the spatial audio façade. Builds an <see cref="AudioEngine"/>
	/// from the serialized settings and injects it into a <see cref="SpatialAudioEngine"/>,
	/// ticks the façade each frame, and disposes it on destroy.
	///
	/// Drivers are never constructed or owned here. Register the desired driver types
	/// (for example the Null driver's registration call) from project code before this
	/// component initializes; the driver catalog ships empty by design and this assembly
	/// references no driver package.
	/// </summary>
	public class SpatialAudioUnityBootstrap : MonoBehaviour
	{
		[Header("Audio Settings")]

		[SerializeField]
		private string preferredDriverName = string.Empty;

		[SerializeField]
		private int maxVoices = 64;

		[SerializeField]
		private int sampleRate = 44100;

		[SerializeField]
		private int bufferSize = 512;

		[SerializeField]
		private bool requireHRTF = false;

		[SerializeField]
		private bool requireOcclusion = false;

		[SerializeField]
		private bool requireStreaming = false;

		[SerializeField]
		private bool requireNativeDecoding = false;

		[Header("Lifecycle")]

		[SerializeField]
		private bool autoInitializeOnAwake = true;

		private SpatialAudioEngine engine;

		private AudioEngine coreEngine;

		private HereticalSolutions.Logging.ILogger logger;

		/// <summary>
		/// The spatial audio façade, or null before initialization / after disposal.
		/// </summary>
		public SpatialAudioEngine Engine => engine;

		/// <summary>
		/// The underlying audio engine (driver selection, voice pool, buffer cache),
		/// or null before initialization / after disposal.
		/// </summary>
		public AudioEngine CoreEngine => coreEngine;

		/// <summary>
		/// The currently active backend driver, or null before initialization / after disposal.
		/// </summary>
		public IAudioDriver ActiveDriver => engine?.ActiveDriver;

		/// <summary>
		/// True once the façade is constructed and until it is disposed.
		/// </summary>
		public bool IsInitialized => engine != null;

		/// <summary>
		/// Optional logger passed to both engines at construction. Assign from project
		/// code before initialization (for example from an earlier-executing component);
		/// logger interfaces are not assignable in the Unity inspector.
		/// </summary>
		public HereticalSolutions.Logging.ILogger Logger
		{
			get => logger;
			set => logger = value;
		}

		private void Awake()
		{
			if (!autoInitializeOnAwake)
				return;

			if (DriverCatalog.RegisteredDriverTypes.Count == 0)
			{
				Debug.LogWarning(
					"SpatialAudioUnityBootstrap: no audio driver types are registered in the driver catalog. " +
					"Register the desired driver type(s) from project code before initializing; " +
					"this adapter references no driver assembly.");
				return;
			}

			Initialize();
		}

		/// <summary>
		/// Builds an <see cref="AudioEngine"/> from the serialized settings and wraps it
		/// in a <see cref="SpatialAudioEngine"/>. No-op once initialized. An empty
		/// preferred driver name auto-selects the best initialized driver by capability
		/// score; a non-empty name pins that driver.
		/// </summary>
		public void Initialize()
		{
			if (engine != null)
				return;

			var settings = new HereticalSolutions.Audio.AudioSettings
			{
				PreferredDriverName = string.IsNullOrEmpty(preferredDriverName) ? null : preferredDriverName,
				MaxVoices = maxVoices,
				SampleRate = sampleRate,
				BufferSize = bufferSize,
				RequireHRTF = requireHRTF,
				RequireOcclusion = requireOcclusion,
				RequireStreaming = requireStreaming,
				RequireNativeDecoding = requireNativeDecoding,
			};

			Initialize(new AudioEngine(settings, logger));
		}

		/// <summary>
		/// Wraps a preconstructed <see cref="AudioEngine"/> (full consumer control over
		/// driver selection, settings, and driver hot-swap) in a
		/// <see cref="SpatialAudioEngine"/>. No-op once initialized.
		/// </summary>
		public void Initialize(AudioEngine preconstructedEngine)
		{
			if (engine != null)
				return;

			if (preconstructedEngine == null)
				throw new ArgumentNullException(nameof(preconstructedEngine));

			coreEngine = preconstructedEngine;
			engine = new SpatialAudioEngine(coreEngine, logger);
		}

		private void Update()
		{
			engine?.Update(Time.deltaTime);
		}

		private void OnDestroy()
		{
			Dispose();
		}

		private void OnApplicationQuit()
		{
			Dispose();
		}

		/// <summary>
		/// Disposes the façade (live sources, listeners, then the audio engine and all
		/// discovered drivers). Idempotent.
		///
		/// Editor caveat: on a domain reload without a play-mode exit, OnDestroy may not
		/// run, so a disposed engine is not guaranteed across editor recompiles; exit play
		/// mode to dispose deterministically.
		/// </summary>
		public void Dispose()
		{
			if (engine == null)
				return;

			engine.Dispose();
			engine = null;
			coreEngine = null;
		}
	}
}