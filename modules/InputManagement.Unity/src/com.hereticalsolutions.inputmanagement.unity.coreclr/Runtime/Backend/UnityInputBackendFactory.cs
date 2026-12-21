using HereticalSolutions.Logging;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Unity
{
	/// <summary>
	/// Picks the right Unity input backend for the active input mode
	/// (legacy manager vs new Input System package). See
	/// Docs/Input management/04_Threading_and_InputSystem.md §2.
	/// </summary>
	public static class UnityInputBackendFactory
	{
		/// <summary>
		/// Creates the Unity input backend appropriate for this project.
		/// Returns the legacy backend when the legacy input manager is active
		/// (or when the Input System package is not installed); returns the
		/// new-Input-System backend when only the new system is active.
		/// Returns null when no Unity input path is usable.
		/// </summary>
		public static IInputBackend Create(ILogger logger)
		{
			var mode = UnityInputModeDetector.Detect();

			switch (mode)
			{
				case EUnityInputMode.Legacy:
				case EUnityInputMode.Both:
					// Legacy path (also covers Both — the legacy backend reads
					// keyboard/mouse/touch; SDL covers gamepads regardless).

					return new UnityInputBackend(logger);

				case EUnityInputMode.InputSystem:
					return CreateInputSystemBackend(logger);

				default:
					return null;
			}
		}

		private static IInputBackend CreateInputSystemBackend(ILogger logger)
		{
#if ENABLE_INPUT_SYSTEM
			return new UnityInputSystemBackend(logger);
#else
			// The Input System package is not installed (no compile symbol).
			// Fall back to the legacy backend if it's available, else null.

			logger?
				.Prepare(
					typeof(UnityInputBackendFactory),
					ESeverity.WARNING)
				.LogWarning(
					"Input System mode detected but the package is not installed "
					+ "(ENABLE_INPUT_SYSTEM undefined). Falling back to legacy backend.");

			return UnityInputModeDetector.LegacyAvailable
				? new UnityInputBackend(logger)
				: null;
#endif
		}
	}
}
