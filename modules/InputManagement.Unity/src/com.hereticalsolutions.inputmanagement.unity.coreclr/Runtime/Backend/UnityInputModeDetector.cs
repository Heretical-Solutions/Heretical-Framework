using UnityEngine;

namespace HereticalSolutions.InputManagement.Unity
{
	/// <summary>
	/// Which Unity input path is active in this project.
	/// </summary>
	public enum EUnityInputMode
	{
		/// <summary>Legacy input manager only (activeInputHandler = 0).</summary>
		Legacy = 0,

		/// <summary>New Input System package only (activeInputHandler = 1).</summary>
		InputSystem = 1,

		/// <summary>Both enabled (activeInputHandler = 2).</summary>
		Both = 2,
	}

	/// <summary>
	/// Detects whether the project uses Unity's legacy input manager, the new
	/// Input System package, or both. Combines compile-time symbols
	/// (<c>ENABLE_INPUT_SYSTEM</c> / <c>ENABLE_LEGACY_INPUT_MANAGER</c>) with a
	/// runtime fallback so the result is correct whether or not the package is
	/// installed.
	/// </summary>
	public static class UnityInputModeDetector
	{
		/// <summary>
		/// The active input mode, resolved once. Compile-time symbols win;
		/// otherwise we probe for the Input System assembly at runtime.
		/// </summary>
		public static EUnityInputMode Detect()
		{
#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
			return EUnityInputMode.Both;
#elif ENABLE_INPUT_SYSTEM
			return EUnityInputMode.InputSystem;
#elif ENABLE_LEGACY_INPUT_MANAGER
			return EUnityInputMode.Legacy;
#else
			// No compile-time symbols (unusual) — probe at runtime.

			return DetectAtRuntime();
#endif
		}

		/// <summary>True when the legacy input manager is usable.</summary>
		public static bool LegacyAvailable
		{
			get
			{
				var mode = Detect();

				return mode == EUnityInputMode.Legacy
					|| mode == EUnityInputMode.Both;
			}
		}

		/// <summary>True when the new Input System package is usable.</summary>
		public static bool InputSystemAvailable
		{
			get
			{
				var mode = Detect();

				return mode == EUnityInputMode.InputSystem
					|| mode == EUnityInputMode.Both;
			}
		}

		private static EUnityInputMode DetectAtRuntime()
		{
			// Probe for the Input System assembly without a hard reference.

			try
			{
				var type = System.Type.GetType(
					"UnityEngine.InputSystem.InputSystem, Unity.InputSystem");

				if (type != null)
				{
					// Package present. Assume legacy is also available unless
					// the project disabled it (we can't read player settings
					// at runtime without reflection; default to Both).

					return EUnityInputMode.Both;
				}
			}
			catch
			{
				// Fall through to legacy.
			}

			return EUnityInputMode.Legacy;
		}
	}
}
