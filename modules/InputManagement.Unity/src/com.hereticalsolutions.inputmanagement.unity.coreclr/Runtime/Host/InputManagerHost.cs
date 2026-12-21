using UnityEngine;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Unity
{
	/// <summary>
	/// MonoBehaviour host that owns the input manager and the Unity
	/// backend, pumps <see cref="InputManager.Update"/> every frame, and
	/// cleans up on destroy. Place one in the scene (or a bootstrap object).
	/// Additional backends (e.g. the Silk SDL backend) are registered
	/// alongside the Unity backend via <see cref="RegisterBackend"/>.
	/// </summary>
	public sealed class InputManagerHost
		: MonoBehaviour
	{
		[Tooltip("Optional: load a built-in preset profile on start (e.g. preset_kbm_wasd). Leave empty to skip.")]
		[SerializeField]
		private string initialPresetId = string.Empty;

		[Tooltip("Also start the Silk SDL backend for gamepads/sensors (joysticks, triggers, gyro, haptics, LED). The Unity backend covers keyboard/mouse/touch; SDL covers the rest.")]
		[SerializeField]
		private bool enableSilkBackend = true;

		[Header("Threading")]
		[Tooltip("Run input capture on a dedicated thread (backends that support it, e.g. SDL). Action evaluation and events stay on the main thread.")]
		[SerializeField]
		private bool enableInputThread = false;

		[Tooltip("Input thread poll rate in Hz.")]
		[SerializeField]
		[Range(60, 1000)]
		private int inputThreadRateHz = 250;

		private InputManager manager;

		private IInputBackend unityBackend;

		private Silk.SilkSDLInputBackend silkBackend;

		private ILogger logger;

		private bool started;

		/// <summary>The live input manager.</summary>
		public InputManager Manager => manager;

		/// <summary>The consumer read API.</summary>
		public IInputActionMap ActionMap => manager;

		private void Awake()
		{
			logger = LoggerFactoryUnity.BuildDefaultUnityLogger(
				GetType());

			manager = new InputManager();

			// Pick the Unity backend for the active input mode (legacy vs new
			// Input System). Null when no Unity input path is usable.

			unityBackend = UnityInputBackendFactory.Create(logger);

			if (unityBackend != null)
			{
				if (unityBackend.Initialize())
				{
					manager.RegisterBackend(unityBackend);
				}
				else
				{
					logger?
						.Prepare(GetType(), ESeverity.WARNING)
						.Log("Unity input backend failed to initialize");

					unityBackend = null;
				}
			}

			// SDL backend for gamepads/sensors. Its class filter defaults to
			// Gamepad | Sensor so it does not double-feed keyboard/mouse that
			// the Unity backend already captures (architecture §12.1).

			if (enableSilkBackend)
			{
				try
				{
					silkBackend = new Silk.SilkSDLInputBackend(logger);

					if (silkBackend.Initialize())
					{
						manager.RegisterBackend(silkBackend);
					}
					else
					{
						logger?
							.Prepare(GetType(), ESeverity.WARNING)
							.Log("Silk SDL input backend failed to initialize");

						silkBackend = null;
					}
				}
				catch (System.Exception ex)
				{
					logger?
						.Prepare(GetType(), ESeverity.WARNING)
						.LogWarning($"Silk SDL backend unavailable: {ex.Message}");

					silkBackend = null;
				}
			}

			// Start the dedicated input thread for backends that support it.

			if (enableInputThread)
			{
				manager.SetInputThreading(true, inputThreadRateHz);
			}

			started = true;
		}

		private void Start()
		{
			if (!string.IsNullOrEmpty(initialPresetId))
			{
				var preset = InputProfilePresets.Create(initialPresetId);

				if (preset != null)
				{
					manager.LoadProfile(preset);
				}
				else
				{
					logger?
						.Prepare(GetType(), ESeverity.WARNING)
						.Log($"Unknown input preset '{initialPresetId}'");
				}
			}
		}

		private void Update()
		{
			if (!started)
			{
				return;
			}

			manager.Update(Time.deltaTime);
		}

		private void OnDestroy()
		{
			if (manager != null)
			{
				manager.Dispose();

				manager = null;
			}

			if (unityBackend != null)
			{
				unityBackend.Dispose();

				unityBackend = null;
			}

			if (silkBackend != null)
			{
				silkBackend.Dispose();

				silkBackend = null;
			}

			started = false;
		}

		/// <summary>
		/// Registers an additional backend (e.g. the Silk SDL backend for
		/// gamepads). The backend must be initialized first.
		/// </summary>
		public void RegisterBackend(IInputBackend backend)
		{
			manager?.RegisterBackend(backend);
		}

		/// <summary>Loads a profile at runtime (rebind, preset switch).</summary>
		public void LoadProfile(DTOs.InputProfileDTO profile)
		{
			manager?.LoadProfile(profile);
		}
	}
}
