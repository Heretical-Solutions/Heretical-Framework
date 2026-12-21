using System;

using HereticalSolutions.Logging;

using Silk.NET.SDL;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Silk
{
	/// <summary>
	/// An SDL gamepad device with haptics and LED output. Sources are
	/// enumerated dynamically from SDL's controller model — face/shoulder
	/// buttons, triggers, sticks, paddles, touchpad, gyro/accelerometer —
	/// and any enumerated source is bindable. Output capabilities are
	/// discovered via pattern matching (<c>device is IHapticDevice</c>).
	/// </summary>
	public sealed class SDLGamepadDevice
		: InputDeviceState,
		  IHapticDevice,
		  ILEDDevice
	{
		private readonly Sdl sdl;

		private readonly IntPtr controllerPtr;

		private readonly ILogger logger;

		// One-shot guard so a pad that cannot rumble does not spam the console
		// with a warning on every effect request.

		private bool rumbleFailureLogged;

		public SDLGamepadDevice(
			string deviceId,
			string displayName,
			Sdl sdlApi,
			IntPtr controller,
			ILogger logger)
			: base(
				deviceId,
				displayName,
				EDeviceClass.Gamepad)
		{
			sdl = sdlApi
				?? throw new ArgumentNullException(nameof(sdlApi));

			controllerPtr = controller;

			this.logger = logger;
		}

		/// <summary>The native controller pointer (backend use).</summary>
		public IntPtr ControllerPtr => controllerPtr;

		#region IHapticDevice

		/// <inheritdoc/>
		public bool Rumble(
			float lowFrequency,
			float highFrequency,
			uint durationMs)
		{
			if (controllerPtr == IntPtr.Zero)
			{
				return false;
			}

			ushort low = (ushort)(Clamp01(lowFrequency) * 65535f);

			ushort high = (ushort)(Clamp01(highFrequency) * 65535f);

			try
			{
				unsafe
				{
					var controller = (GameController*)controllerPtr;

					// Primary path: the controller-level rumble API. This is
					// what HIDAPI-backed pads (DualShock/DualSense, and many
					// Xbox pads under the HIDAPI driver) support.

					int result = sdl.GameControllerRumble(
						controller,
						low,
						high,
						durationMs);

					if (result == 0)
					{
						return true;
					}

					// Fallback: some pads expose rumble only through the
					// joystick-level API (evdev force feedback), not the
					// controller API. Try that before giving up.

					var joystick = sdl.GameControllerGetJoystick(controller);

					if (joystick != null
						&& sdl.JoystickHasRumble(joystick) == SdlBool.True)
					{
						int fallbackResult = sdl.JoystickRumble(
							joystick,
							low,
							high,
							durationMs);

						if (fallbackResult == 0)
						{
							return true;
						}
					}

					// Neither path worked. Surface WHY once per device so the
					// console is not spammed every frame by repeated effects,
					// and the reason is actionable (driver limitation vs bug).

					if (!rumbleFailureLogged)
					{
						rumbleFailureLogged = true;

						string error = System
							.Runtime
							.InteropServices
							.Marshal
							.PtrToStringAnsi((IntPtr)sdl.GetError());

						logger?
							.Prepare(GetType(), ESeverity.WARNING)
							.LogWarning(
								$"Rumble unsupported on '{DisplayName}': "
								+ $"GameControllerRumble={result}, SDL error='{error}'. "
								+ "On Linux this usually means the kernel/SDL "
								+ "driver for this pad exposes no force feedback "
								+ "(e.g. GameSir G7 SE over hid-generic); try the "
								+ "xpad/xone driver or a HIDAPI-capable pad.");
					}

					return false;
				}
			}
			catch (Exception ex)
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"Rumble error: {ex.Message}");

				return false;
			}
		}

		/// <summary>
		/// Whether SDL reports that this pad can rumble. Some pads (e.g. the
		/// GameSir G7 SE on Linux over hid-generic) report no rumble because
		/// the active driver exposes no force feedback — the device is still a
		/// valid input device, it just cannot be rumbled through SDL.
		/// </summary>
		public bool SupportsHaptics
		{
			get
			{
				if (controllerPtr == IntPtr.Zero)
				{
					return false;
				}

				try
				{
					unsafe
					{
						var controller = (GameController*)controllerPtr;

						if (sdl.GameControllerHasRumble(controller)
							== SdlBool.True)
						{
							return true;
						}

						var joystick = sdl.GameControllerGetJoystick(
							controller);

						return joystick != null
							&& sdl.JoystickHasRumble(joystick)
								== SdlBool.True;
					}
				}
				catch
				{
					return false;
				}
			}
		}

		private static float Clamp01(float value)
		{
			if (value < 0f)
			{
				return 0f;
			}

			if (value > 1f)
			{
				return 1f;
			}

			return value;
		}

		/// <inheritdoc/>
		public void StopHaptics()
		{
			Rumble(0f, 0f, 0);
		}

		#endregion

		#region ILEDDevice

		/// <inheritdoc/>
		public bool SetLEDColor(
			byte red,
			byte green,
			byte blue)
		{
			if (controllerPtr == IntPtr.Zero)
			{
				return false;
			}

			try
			{
				unsafe
				{
					int result = sdl.GameControllerSetLED(
						(GameController*)controllerPtr,
						red,
						green,
						blue);

					return result == 0;
				}
			}
			catch (Exception ex)
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"SetLED error: {ex.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		public bool SetLEDColor(
			byte red,
			byte green,
			byte blue,
			byte brightness)
		{
			// SDL's SetLED has no separate brightness; scale the color.

			return SetLEDColor(
				(byte)(red * brightness / 255),
				(byte)(green * brightness / 255),
				(byte)(blue * brightness / 255));
		}

		/// <inheritdoc/>
		public void TurnOffLED()
		{
			SetLEDColor(0, 0, 0);
		}

		#endregion
	}
}
