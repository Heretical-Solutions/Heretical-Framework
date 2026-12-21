using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Broad classification of an input device. Used by source paths
	/// (<c>"gamepad:ButtonSouth"</c>) to scope a binding to any device of a
	/// class, and by <see cref="IInputBackend.DeviceClassFilter"/> to decide
	/// which device classes a backend feeds in a given environment
	/// (e.g. Unity captures keyboard/mouse while SDL captures gamepads).
	/// Flags so a filter can combine classes.
	/// </summary>
	[Flags]
	public enum EDeviceClass : byte
	{
		/// <summary>No class (invalid filter value).</summary>
		None = 0,

		/// <summary>Keyboard.</summary>
		Keyboard = 1 << 0,

		/// <summary>Mouse (buttons, position, delta, scroll).</summary>
		Mouse = 1 << 1,

		/// <summary>Gamepad / controller (buttons, triggers, sticks, paddles, trackpads).</summary>
		Gamepad = 1 << 2,

		/// <summary>Touchscreen or touch surface with indexed touch points.</summary>
		Touch = 1 << 3,

		/// <summary>Motion/orientation sensors (gyroscope, accelerometer, magnetometer).</summary>
		Sensor = 1 << 4,

		/// <summary>Every class — a backend feeding the whole input stack.</summary>
		All = Keyboard | Mouse | Gamepad | Touch | Sensor,
	}
}
