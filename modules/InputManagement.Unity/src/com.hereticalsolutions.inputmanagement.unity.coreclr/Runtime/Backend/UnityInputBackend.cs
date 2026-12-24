using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.Logging;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Unity
{
	/// <summary>
	/// Unity legacy input backend. Exposes separate logical devices —
	/// keyboard, mouse, touch — fixing the legacy backend's single fake
	/// device. Feeds the manager via the timestamped event-drain contract. Declares
	/// <see cref="EDeviceClass.Keyboard"/> | <see cref="EDeviceClass.Mouse"/> |
	/// <see cref="EDeviceClass.Touch"/>; gamepads/sensors are the SDL
	/// backend's job (architecture §12.1).
	/// </summary>
	public sealed class UnityInputBackend
		: IInputBackend
	{
		private const int MAX_TOUCH_POINTS = 10;

		private readonly ILogger logger;

		private readonly List<IInputDevice> devices;

		private readonly List<InputSourceEvent> eventBuffer;

		private InputDeviceState keyboardDevice;

		private InputDeviceState mouseDevice;

		private InputDeviceState touchDevice;

		// Keyboard key table: sourceId → KeyCode, built once.

		private readonly Dictionary<string, KeyCode> keyboardKeys;

		private System.Numerics.Vector2 lastMousePosition;

		private bool hasLastMousePosition;

		private bool initialized;

		public UnityInputBackend(ILogger logger)
		{
			this.logger = logger;

			devices = new List<IInputDevice>(3);

			eventBuffer = new List<InputSourceEvent>(256);

			keyboardKeys = new Dictionary<string, KeyCode>(128);

			initialized = false;
		}

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>
		/// Unity's legacy <see cref="Input"/> API is main-thread-only, so this
		/// backend is always polled on the main thread.
		/// </summary>
		public bool SupportsThreadedPolling => false;

		/// <inheritdoc/>
		public EDeviceClass DeviceClassFilter =>
			EDeviceClass.Keyboard | EDeviceClass.Mouse | EDeviceClass.Touch;

		/// <inheritdoc/>
		public IReadOnlyList<IInputDevice> Devices => devices;

		/// <inheritdoc/>
		public event Action<IInputDevice> DeviceConnected;

		/// <inheritdoc/>
		public event Action<IInputDevice> DeviceDisconnected;

		/// <inheritdoc/>
		public bool Initialize()
		{
			if (initialized)
			{
				return true;
			}

			try
			{
				BuildKeyboardDevice();

				BuildMouseDevice();

				if (Input.touchSupported)
				{
					BuildTouchDevice();
				}

				initialized = true;

				logger?
					.Prepare(GetType(), ESeverity.VERBOSE)
					.Log($"Initialized Unity input backend — {devices.Count} devices");

				return true;
			}
			catch (Exception ex)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"Unity input backend init failed: {ex.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			devices.Clear();

			keyboardDevice = null;

			mouseDevice = null;

			touchDevice = null;

			eventBuffer.Clear();

			initialized = false;
		}

		#region Device construction

		private void BuildKeyboardDevice()
		{
			keyboardDevice = new InputDeviceState(
				"unity-keyboard",
				"Keyboard",
				EDeviceClass.Keyboard);

			keyboardDevice.SetCapabilities(new DeviceCapabilities
			{
				KeyCount = 104,
			});

			keyboardDevice.SetMetadata(
				DeviceMetadata.CreateDefault("Unity Keyboard"));

			// Register all KeyCode keys as button sources, with source ids
			// normalized to the "KeyW" / "Space" / "KeyLeftCtrl" convention
			// the presets and bindings use.

			foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
			{
				// Skip joystick buttons — those belong to the SDL backend.

				if (key >= KeyCode.JoystickButton0)
				{
					continue;
				}

				string sourceId = KeyCodeToSourceId(key);

				keyboardDevice.RegisterSource(
					sourceId,
					EInputValueKind.Button);

				keyboardKeys[sourceId] = key;
			}

			keyboardDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			RegisterDevice(keyboardDevice);
		}

		private void BuildMouseDevice()
		{
			mouseDevice = new InputDeviceState(
				"unity-mouse",
				"Mouse",
				EDeviceClass.Mouse);

			mouseDevice.SetCapabilities(new DeviceCapabilities
			{
				ButtonCount = 5,
				AxisCount = 3,
			});

			mouseDevice.SetMetadata(
				DeviceMetadata.CreateDefault("Unity Mouse"));

			mouseDevice.RegisterSource("MouseButton0", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton1", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton2", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton3", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton4", EInputValueKind.Button);

			mouseDevice.RegisterSource("MousePosition", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseDelta", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseScroll", EInputValueKind.Float);

			mouseDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			RegisterDevice(mouseDevice);
		}

		private void BuildTouchDevice()
		{
			touchDevice = new InputDeviceState(
				"unity-touch",
				"Touchscreen",
				EDeviceClass.Touch);

			touchDevice.SetCapabilities(new DeviceCapabilities
			{
				TouchPointCount = MAX_TOUCH_POINTS,
			});

			touchDevice.SetMetadata(
				DeviceMetadata.CreateDefault("Unity Touchscreen"));

			for (int i = 0; i < MAX_TOUCH_POINTS; i++)
			{
				touchDevice.RegisterSource(
					$"Touch{i}",
					EInputValueKind.Vector2);
			}

			touchDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			RegisterDevice(touchDevice);
		}

		private void RegisterDevice(InputDeviceState device)
		{
			devices.Add(device);

			DeviceConnected?.Invoke(device);
		}

		#endregion

		#region Polling

		/// <inheritdoc/>
		public void PollEvents()
		{
			if (!initialized)
			{
				return;
			}

			double time = Time.unscaledTimeAsDouble;

			long frame = Time.frameCount;

			PollKeyboard(time, frame);

			PollMouse(time, frame);

			if (touchDevice != null)
			{
				PollTouch(time, frame);
			}
		}

		private void PollKeyboard(double time, long frame)
		{
			int deviceHandle = keyboardDevice.Handle;

			foreach (var kvp in keyboardKeys)
			{
				bool pressed = Input.GetKey(kvp.Value);

				int sourceHandle = keyboardDevice.GetSourceHandle(kvp.Key);

				bool previous = keyboardDevice
					.ReadSource(sourceHandle)
					.IsActuated();

				if (pressed != previous)
				{
					Enqueue(
						deviceHandle,
						sourceHandle,
						InputValue.FromButton(pressed),
						time,
						frame);
				}
			}
		}

		private void PollMouse(double time, long frame)
		{
			int deviceHandle = mouseDevice.Handle;

			// Buttons.

			for (int i = 0; i < 5; i++)
			{
				bool pressed = Input.GetMouseButton(i);

				int sourceHandle = mouseDevice.GetSourceHandle(
					$"MouseButton{i}");

				bool previous = mouseDevice
					.ReadSource(sourceHandle)
					.IsActuated();

				if (pressed != previous)
				{
					Enqueue(
						deviceHandle,
						sourceHandle,
						InputValue.FromButton(pressed),
						time,
						frame);
				}
			}

			// Position + delta.

			var position = new System.Numerics.Vector2(
				Input.mousePosition.x,
				Input.mousePosition.y);

			EnqueueIfChanged(
				mouseDevice,
				"MousePosition",
				InputValue.FromVector2(position),
				time,
				frame);

			var delta = System.Numerics.Vector2.Zero;

			if (hasLastMousePosition)
			{
				delta = position - lastMousePosition;
			}

			lastMousePosition = position;

			hasLastMousePosition = true;

			EnqueueIfChanged(
				mouseDevice,
				"MouseDelta",
				InputValue.FromVector2(delta),
				time,
				frame);

			// Scroll.

			EnqueueIfChanged(
				mouseDevice,
				"MouseScroll",
				InputValue.FromFloat(Input.mouseScrollDelta.y),
				time,
				frame);
		}

		private void PollTouch(double time, long frame)
		{
			int deviceHandle = touchDevice.Handle;

			int count = System.Math.Min(
				Input.touchCount,
				MAX_TOUCH_POINTS);

			for (int i = 0; i < MAX_TOUCH_POINTS; i++)
			{
				var value = System.Numerics.Vector2.Zero;

				if (i < count)
				{
					var touch = Input.GetTouch(i);

					bool active = touch.phase != TouchPhase.Ended
						&& touch.phase != TouchPhase.Canceled;

					if (active)
					{
						value = new System.Numerics.Vector2(
							touch.position.x,
							touch.position.y);
					}
				}

				EnqueueIfChanged(
					touchDevice,
					$"Touch{i}",
					InputValue.FromVector2(value),
					time,
					frame);
			}
		}

		private void EnqueueIfChanged(
			InputDeviceState device,
			string sourceId,
			InputValue value,
			double time,
			long frame)
		{
			int sourceHandle = device.GetSourceHandle(sourceId);

			var previous = device.ReadSource(sourceHandle);

			if (!previous.Equals(value))
			{
				Enqueue(
					device.Handle,
					sourceHandle,
					value,
					time,
					frame);
			}
		}

		private void Enqueue(
			int deviceHandle,
			int sourceHandle,
			InputValue value,
			double time,
			long frame)
		{
			eventBuffer.Add(new InputSourceEvent(
				deviceHandle,
				sourceHandle,
				value,
				time,
				frame));
		}

		/// <inheritdoc/>
		public int DrainEvents(Span<InputSourceEvent> buffer)
		{
			int count = System.Math.Min(
				eventBuffer.Count,
				buffer.Length);

			for (int i = 0; i < count; i++)
			{
				buffer[i] = eventBuffer[i];
			}

			eventBuffer.RemoveRange(0, count);

			return count;
		}

		#endregion

		#region Key id mapping

		/// <summary>
		/// Maps a Unity <see cref="KeyCode"/> to the source-id convention used
		/// by presets and bindings: letters/digits become "KeyW"/"Key1",
		/// modifiers become "KeyLeftCtrl" etc., and well-known named keys keep
		/// their Unity name ("Space", "Return"→"KeyEnter", arrows…).
		/// </summary>
		private static string KeyCodeToSourceId(KeyCode key)
		{
			string name = key.ToString();

			// Single letters A–Z.

			if (name.Length == 1
				&& name[0] >= 'A'
				&& name[0] <= 'Z')
			{
				return "Key" + name;
			}

			// Alpha row digits 0–9 (KeyCode.Alpha0..Alpha9).

			if (name.StartsWith("Alpha")
				&& name.Length == 6)
			{
				return "Key" + name.Substring(5);
			}

			// Modifiers and other named keys.

			switch (key)
			{
				case KeyCode.LeftControl: return "KeyLeftCtrl";
				case KeyCode.RightControl: return "KeyRightCtrl";
				case KeyCode.LeftShift: return "KeyLeftShift";
				case KeyCode.RightShift: return "KeyRightShift";
				case KeyCode.LeftAlt: return "KeyLeftAlt";
				case KeyCode.RightAlt: return "KeyRightAlt";
				case KeyCode.LeftCommand: return "KeyLeftCommand";
				case KeyCode.RightCommand: return "KeyRightCommand";
				case KeyCode.Return: return "KeyEnter";
				case KeyCode.KeypadEnter: return "KeyKeypadEnter";
				case KeyCode.Space: return "Space";
				case KeyCode.Tab: return "Tab";
				case KeyCode.Escape: return "Escape";
				case KeyCode.Backspace: return "Backspace";
				case KeyCode.UpArrow: return "UpArrow";
				case KeyCode.DownArrow: return "DownArrow";
				case KeyCode.LeftArrow: return "LeftArrow";
				case KeyCode.RightArrow: return "RightArrow";

				default:
					return name;
			}
		}

		#endregion

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();
		}
	}
}
