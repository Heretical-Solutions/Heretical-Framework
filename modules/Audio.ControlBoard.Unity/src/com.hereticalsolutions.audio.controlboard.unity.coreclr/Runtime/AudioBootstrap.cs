using UnityEngine;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.ControlBoard;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Audio bootstrap — singleton entrypoint. Optional convenience for single-board
	/// scenarios; projects can instantiate ControlBoard directly instead.
	/// Registers all bundled drivers explicitly at startup (Lego: driver assemblies
	/// self-describe via their registration hooks).
	/// </summary>
	[DefaultExecutionOrder(-10000)]
	public class AudioBootstrap : MonoBehaviour
	{
		/// <summary>Singleton instance.</summary>
		public static AudioBootstrap Instance { get; private set; }

		[Header("Driver selection")]
		[Tooltip("Preferred driver name (e.g. OpenAL-Soft, SDL2 Audio, Steam Audio). Null/empty = capability-scored selection.")]
		[SerializeField] private string preferredDriver = null;

		[Header("Registration")]
		[Tooltip("Register the bundled drivers into the driver catalog on Awake.")]
		[SerializeField] private bool registerBundledDrivers = true;

		private AudioEngine engine;
		private ControlBoard.ControlBoard controlBoard;

		/// <summary>The underlying engine.</summary>
		public AudioEngine Engine => engine;

		/// <summary>The control board (middleware).</summary>
		public IControlBoard ControlBoard => controlBoard;

		/// <summary>True when initialized.</summary>
		public bool IsInitialized => engine != null;

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				Destroy(gameObject);
				return;
			}
			Instance = this;
			DontDestroyOnLoad(gameObject);

			if (registerBundledDrivers)
				RegisterBundledDrivers();

			var settings = new AudioSettings
			{
				PreferredDriverName = string.IsNullOrEmpty(preferredDriver) ? null : preferredDriver
			};

			engine = new AudioEngine(settings);
			controlBoard = new ControlBoard.ControlBoard(engine);

			Debug.Log($"[AudioBootstrap] Initialized with driver '{engine.ActiveDriver.Info.Name}'");
		}

		private static void RegisterBundledDrivers()
		{
			Drivers.Null.NullDriverRegistration.Register();
			Drivers.OpenALSoft.OpenALSoftDriverRegistration.Register();
			Drivers.SDL2.SDL2DriverRegistration.Register();
			Drivers.MiniAudio.MiniAudioDriverRegistration.Register();
			Drivers.SoLoud.SoLoudDriverRegistration.Register();
			Drivers.SteamAudio.SteamAudioDriverRegistration.Register();
			Drivers.ResonanceAudio.Frozen.ResonanceAudioDriverRegistration.Register();
		}

		private void Update()
		{
			if (!IsInitialized) return;
			controlBoard?.Update(Time.deltaTime);
		}

		private void OnDestroy()
		{
			controlBoard?.Dispose();
			engine?.Dispose();

			if (Instance == this)
				Instance = null;
		}
	}
}
