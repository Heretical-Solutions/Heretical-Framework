using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// What a device can physically do. Reported by the backend after
	/// detection; informational for UI and profile validation — the binding
	/// model itself relies on dynamic source enumeration, not a fixed
	/// control taxonomy.
	/// </summary>
	[Serializable]
	public struct DeviceCapabilities
	{
		/// <summary>Number of keys (keyboards).</summary>
		public int KeyCount;

		/// <summary>Number of digital buttons (pads, mice).</summary>
		public int ButtonCount;

		/// <summary>Number of 1D analog axes (triggers, sliders, scroll).</summary>
		public int AxisCount;

		/// <summary>Number of 2D axes (sticks, trackpads, touchpads).</summary>
		public int Axis2DCount;

		/// <summary>Number of simultaneous touch points.</summary>
		public int TouchPointCount;

		/// <summary>Number of back buttons / paddles (Elite, Steam Deck).</summary>
		public int PaddleCount;

		/// <summary>Has a gyroscope.</summary>
		public bool HasGyroscope;

		/// <summary>Has an accelerometer.</summary>
		public bool HasAccelerometer;

		/// <summary>Has a magnetometer.</summary>
		public bool HasMagnetometer;

		/// <summary>Supports rumble / haptic feedback.</summary>
		public bool HasHaptics;

		/// <summary>Has a controllable LED / lightbar.</summary>
		public bool HasLED;

		/// <summary>Has adaptive/dynamic triggers (DualSense).</summary>
		public bool HasAdaptiveTriggers;
	}
}
