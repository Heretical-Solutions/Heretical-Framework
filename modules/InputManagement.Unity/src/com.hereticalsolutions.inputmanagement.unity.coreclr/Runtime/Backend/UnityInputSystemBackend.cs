#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

using UnityEngine.InputSystem;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Unity
{
	/// <summary>
	/// Unity new Input System backend. Compiled only when the
	/// Input System package is installed (ENABLE_INPUT_SYSTEM). Reads
	/// Keyboard/Mouse/Gamepad current-state each poll and emits timestamped
	/// <see cref="InputSourceEvent"/>s into the shared pipeline — the same
	/// source-id conventions as the legacy and SDL backends, so profiles and
	/// bindings are backend-agnostic. Supports threaded polling (the new
	/// Input System is built for event-driven capture).
	/// </summary>
	public sealed class UnityInputSystemBackend
		: IInputBackend
	{
		private readonly ILogger logger;

		private readonly List<IInputDevice> devices;

		private readonly ConcurrentEventQueue eventQueue;

		private InputDeviceState keyboardDevice;

		private InputDeviceState mouseDevice;

		private bool initialized;

		public UnityInputSystemBackend(ILogger logger)
		{
			this.logger = logger;

			devices = new List<IInputDevice>(4);

			eventQueue = new ConcurrentEventQueue(256);

			initialized = false;
		}

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>The new Input System supports threaded/event capture.</summary>
		public bool SupportsThreadedPolling => true;

		/// <inheritdoc/>
		public EDeviceClass DeviceClassFilter =>
			EDeviceClass.Keyboard | EDeviceClass.Mouse | EDeviceClass.Gamepad;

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
				BuildKeyboard();

				BuildMouse();

				initialized = true;

				return true;
			}
			catch (Exception ex)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"Input System backend init failed: {ex.Message}");

				return false;
			}
		}

		private void BuildKeyboard()
		{
			keyboardDevice = new InputDeviceState(
				"inputsystem-keyboard",
				"Keyboard (Input System)",
				EDeviceClass.Keyboard);

			// Register the well-known keys. Source ids match the legacy
			// backend's convention (KeyW, Space, KeyLeftCtrl…).

			foreach (var key in Enum.GetValues(typeof(Key)))
			{
				var k = (Key)key;

				if (k == Key.None)
				{
					continue;
				}

				keyboardDevice.RegisterSource(
					MapKey(k),
					EInputValueKind.Button);
			}

			keyboardDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			devices.Add(keyboardDevice);

			DeviceConnected?.Invoke(keyboardDevice);
		}

		private void BuildMouse()
		{
			mouseDevice = new InputDeviceState(
				"inputsystem-mouse",
				"Mouse (Input System)",
				EDeviceClass.Mouse);

			mouseDevice.RegisterSource("MouseButton0", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton1", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton2", EInputValueKind.Button);

			mouseDevice.RegisterSource("MousePosition", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseDelta", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseScroll", EInputValueKind.Float);

			mouseDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			devices.Add(mouseDevice);

			DeviceConnected?.Invoke(mouseDevice);
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			devices.Clear();

			keyboardDevice = null;

			mouseDevice = null;

			eventQueue.Clear();

			initialized = false;
		}

		/// <inheritdoc/>
		public void PollEvents()
		{
			if (!initialized)
			{
				return;
			}

			double time = UnityEngine.Time.unscaledTimeAsDouble;

			long frame = UnityEngine.Time.frameCount;

			PollKeyboard(time, frame);

			PollMouse(time, frame);
		}

		private void PollKeyboard(double time, long frame)
		{
			var keyboard = Keyboard.current;

			if (keyboard == null)
			{
				return;
			}

			foreach (var key in keyboard.allKeys)
			{
				string sourceId = MapKey(key.keyCode);

				int sourceHandle = keyboardDevice.GetSourceHandle(sourceId);

				if (sourceHandle < 0)
				{
					continue;
				}

				bool pressed = key.isPressed;

				bool previous = keyboardDevice
					.ReadSource(sourceHandle)
					.IsActuated();

				if (pressed != previous)
				{
					eventQueue.Enqueue(new InputSourceEvent(
						keyboardDevice.Handle,
						sourceHandle,
						InputValue.FromButton(pressed),
						time,
						frame));
				}
			}
		}

		private void PollMouse(double time, long frame)
		{
			var mouse = Mouse.current;

			if (mouse == null)
			{
				return;
			}

			PollButton(mouseDevice, "MouseButton0", mouse.leftButton.isPressed, time, frame);

			PollButton(mouseDevice, "MouseButton1", mouse.rightButton.isPressed, time, frame);

			PollButton(mouseDevice, "MouseButton2", mouse.middleButton.isPressed, time, frame);

			var pos = mouse.position.ReadValue();

			EnqueueIfChanged(
				mouseDevice,
				"MousePosition",
				InputValue.FromVector2(
					new System.Numerics.Vector2(pos.x, pos.y)),
				time,
				frame);

			var delta = mouse.delta.ReadValue();

			EnqueueIfChanged(
				mouseDevice,
				"MouseDelta",
				InputValue.FromVector2(
					new System.Numerics.Vector2(delta.x, delta.y)),
				time,
				frame);

			var scroll = mouse.scroll.ReadValue();

			EnqueueIfChanged(
				mouseDevice,
				"MouseScroll",
				InputValue.FromFloat(scroll.y),
				time,
				frame);
		}

		private void PollButton(
			InputDeviceState device,
			string sourceId,
			bool pressed,
			double time,
			long frame)
		{
			int sourceHandle = device.GetSourceHandle(sourceId);

			if (sourceHandle < 0)
			{
				return;
			}

			bool previous = device.ReadSource(sourceHandle).IsActuated();

			if (pressed != previous)
			{
				eventQueue.Enqueue(new InputSourceEvent(
					device.Handle,
					sourceHandle,
					InputValue.FromButton(pressed),
					time,
					frame));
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

			if (sourceHandle < 0)
			{
				return;
			}

			if (!device.ReadSource(sourceHandle).Equals(value))
			{
				eventQueue.Enqueue(new InputSourceEvent(
					device.Handle,
					sourceHandle,
					value,
					time,
					frame));
			}
		}

		/// <summary>Maps an Input System Key to the shared source-id convention.</summary>
		private static string MapKey(Key key)
		{
			// Letters/digits → "KeyW"/"Digit1"; named keys keep a stable name.

			string name = key.ToString();

			if (name.Length == 1
				&& name[0] >= 'A'
				&& name[0] <= 'Z')
			{
				return "Key" + name;
			}

			if (name.StartsWith("Digit"))
			{
				return "Key" + name.Substring(5);
			}

			switch (key)
			{
				case Key.LeftCtrl: return "KeyLeftCtrl";
				case Key.RightCtrl: return "KeyRightCtrl";
				case Key.LeftShift: return "KeyLeftShift";
				case Key.RightShift: return "KeyRightShift";
				case Key.LeftAlt: return "KeyLeftAlt";
				case Key.RightAlt: return "KeyRightAlt";
				case Key.Enter: return "KeyEnter";
				case Key.Space: return "Space";
				case Key.Tab: return "Tab";
				case Key.Escape: return "Escape";
				case Key.Backspace: return "Backspace";
				case Key.UpArrow: return "UpArrow";
				case Key.DownArrow: return "DownArrow";
				case Key.LeftArrow: return "LeftArrow";
				case Key.RightArrow: return "RightArrow";

				default: return name;
			}
		}

		/// <inheritdoc/>
		public int DrainEvents(Span<InputSourceEvent> buffer)
		{
			return eventQueue.Drain(buffer);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();
		}
	}
}
#endif
