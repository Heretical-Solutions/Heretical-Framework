using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

using Silk.NET.SDL;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.InputManagement.Silk
{
	/// <summary>
	/// Silk.NET SDL backend. Captures gamepads (full control surface:
	/// buttons, triggers, sticks, paddles, touchpad, gyro/accelerometer) and
	/// — when its class filter allows — keyboard and mouse, so it can serve
	/// a Unity-less host on its own or feed only controllers alongside the
	/// Unity backend (architecture §12.1). Ports the proven SDL device
	/// detection onto the event-drain contract.
	/// </summary>
	public sealed class SilkSDLInputBackend
		: IInputBackend,
		  IDeferredDeviceChanges
	{
		private readonly ILogger logger;

		private readonly EDeviceClass classFilter;

		private Sdl sdl;

		private readonly List<IInputDevice> devices;

		private readonly ConcurrentEventQueue eventQueue;

		// Device connect/disconnect must run on the MAIN thread (it mutates
		// the device list and fires events the manager handles by re-resolving
		// bindings — not thread-safe). When polling on the input thread, these
		// are deferred here and applied by ApplyPendingDeviceChanges() on the
		// main thread.

		private readonly Queue<Action> pendingDeviceChanges;

		private readonly object deviceChangeGate = new object();

		// Gamepad state keyed by SDL joystick instance id.

		private readonly Dictionary<int, SDLGamepadDevice> gamepadsByInstance;

		private readonly Dictionary<int, IntPtr> openControllers;

		// Raw joystick button indices that SDL's controller mapping already
		// binds to a GameController button, keyed by instance id. Buttons NOT
		// in this set are extra hardware buttons the mapping ignores — back
		// paddles (GameSir G7 SE M1/M2, Xbox Elite P1–P4), Steam Deck L4/L5,
		// share/capture keys. Those only arrive as JOYBUTTON events, so we
		// surface them as Paddle*/ExtraButton* sources.

		private readonly Dictionary<int, HashSet<int>> mappedJoystickButtons;

		// Raw joystick button index -> registered source id for the unmapped
		// (paddle/extra) buttons, keyed by instance id.

		private readonly Dictionary<int, Dictionary<int, string>> unmappedButtonSourceIds;

		// Keyboard/mouse devices (only when the filter includes them).

		private InputDeviceState keyboardDevice;

		private InputDeviceState mouseDevice;

		private readonly Dictionary<string, KeyCode> sdlKeys;

		// Pending stick values tracked in the backend (NOT read back from the
		// device, whose state only updates after the manager drains events).
		// Key: (instanceId, stickId). SDL fires X and Y as separate axis
		// events; we must accumulate both before enqueueing the Vector2.

		private readonly Dictionary<(int, string), System.Numerics.Vector2> pendingStickValues;

		private bool initialized;

		public SilkSDLInputBackend(
			ILogger logger,
			EDeviceClass classFilter = EDeviceClass.Gamepad | EDeviceClass.Sensor)
		{
			this.logger = logger;

			this.classFilter = classFilter;

			devices = new List<IInputDevice>(8);

			eventQueue = new ConcurrentEventQueue(256);

			pendingDeviceChanges = new Queue<Action>(4);

			gamepadsByInstance = new Dictionary<int, SDLGamepadDevice>(4);

			openControllers = new Dictionary<int, IntPtr>(4);

			mappedJoystickButtons = new Dictionary<int, HashSet<int>>(4);

			unmappedButtonSourceIds = new Dictionary<int, Dictionary<int, string>>(4);

			sdlKeys = new Dictionary<string, KeyCode>(128);

			pendingStickValues = new Dictionary<(int, string), System.Numerics.Vector2>(8);

			initialized = false;
		}

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>
		/// SDL event polling and gamepad state reads are safe to run on a
		/// dedicated input thread. The event buffer is a
		/// <see cref="ConcurrentEventQueue"/>, so a threaded
		/// <see cref="PollEvents"/> and a main-thread <see cref="DrainEvents"/>
		/// do not race.
		/// </summary>
		public bool SupportsThreadedPolling => true;

		/// <inheritdoc/>
		public EDeviceClass DeviceClassFilter => classFilter;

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
				sdl = Sdl.GetApi();

				// HIDAPI provides LED, enhanced rumble, gyro and accelerometer
				// for PlayStation controllers. Do NOT force it globally
				// (HintJoystickHidapi=1) — on Linux that shadows the Xbox
				// controller's native evdev path and it stops working. SDL's
				// default already uses HIDAPI per-device for pads that need it.
				// We only enable the PlayStation-specific FEATURE hints, which
				// apply when HIDAPI is in use for those devices.

				sdl.SetHint(Sdl.HintJoystickHidapiPS4, "1");

				sdl.SetHint(Sdl.HintJoystickHidapiPS4Rumble, "1");

				sdl.SetHint(Sdl.HintJoystickHidapiPS5, "1");

				// Avoid double-listing the same Bluetooth controller under two
				// names on Linux.

				sdl.SetHint(Sdl.HintLinuxJoystickClassic, "0");

				// Keep processing controller events when unfocused.

				sdl.SetHint(Sdl.HintJoystickAllowBackgroundEvents, "1");

				// InitSensor is required for gyro/accelerometer enumeration.

				uint initFlags =
					Sdl.InitJoystick
					| Sdl.InitGamecontroller
					| Sdl.InitSensor
					| Sdl.InitEvents
					| Sdl.InitVideo;

				if (sdl.Init(initFlags) < 0)
				{
					unsafe
					{
						logger?
							.Prepare(GetType(), ESeverity.ERROR)
							.LogError(
								$"SDL init failed: {System.Runtime.InteropServices.Marshal.PtrToStringAnsi((IntPtr)sdl.GetError())}");
					}

					return false;
				}

				sdl.JoystickEventState(Sdl.Enable);

				// Keyboard/mouse only when the filter asks for them.

				if ((classFilter & EDeviceClass.Keyboard) != 0)
				{
					BuildKeyboardDevice();
				}

				if ((classFilter & EDeviceClass.Mouse) != 0)
				{
					BuildMouseDevice();
				}

				DetectInitialGamepads();

				initialized = true;

				logger?
					.Prepare(GetType(), ESeverity.VERBOSE)
					.Log($"SDL backend initialized — {devices.Count} devices");

				return true;
			}
			catch (Exception ex)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"SDL backend init failed: {ex.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			if (!initialized)
			{
				return;
			}

			unsafe
			{
				foreach (var ptr in openControllers.Values)
				{
					sdl.GameControllerClose((GameController*)ptr);
				}
			}

			openControllers.Clear();

			gamepadsByInstance.Clear();

			mappedJoystickButtons.Clear();

			unmappedButtonSourceIds.Clear();

			devices.Clear();

			keyboardDevice = null;

			mouseDevice = null;

			eventQueue.Clear();

			sdl?.Quit();

			sdl?.Dispose();

			sdl = null;

			initialized = false;
		}

		#region Keyboard / mouse devices

		private void BuildKeyboardDevice()
		{
			keyboardDevice = new InputDeviceState(
				"sdl-keyboard",
				"SDL Keyboard",
				EDeviceClass.Keyboard);

			keyboardDevice.SetCapabilities(new DeviceCapabilities
			{
				KeyCount = 104,
			});

			keyboardDevice.SetMetadata(
				DeviceMetadata.CreateDefault("SDL Keyboard"));

			foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
			{
				string sourceId = ConvertSDLKeyToSourceId(key);

				keyboardDevice.RegisterSource(
					sourceId,
					EInputValueKind.Button);

				sdlKeys[sourceId] = key;
			}

			keyboardDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			RegisterDevice(keyboardDevice);
		}

		private void BuildMouseDevice()
		{
			mouseDevice = new InputDeviceState(
				"sdl-mouse",
				"SDL Mouse",
				EDeviceClass.Mouse);

			mouseDevice.SetCapabilities(new DeviceCapabilities
			{
				ButtonCount = 5,
				AxisCount = 3,
			});

			mouseDevice.SetMetadata(
				DeviceMetadata.CreateDefault("SDL Mouse"));

			mouseDevice.RegisterSource("MouseButton0", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton1", EInputValueKind.Button);

			mouseDevice.RegisterSource("MouseButton2", EInputValueKind.Button);

			mouseDevice.RegisterSource("MousePosition", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseDelta", EInputValueKind.Vector2);

			mouseDevice.RegisterSource("MouseScroll", EInputValueKind.Float);

			mouseDevice.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			RegisterDevice(mouseDevice);
		}

		#endregion

		#region Gamepad detection

		private unsafe void DetectInitialGamepads()
		{
			int numJoysticks = sdl.NumJoysticks();

			for (int deviceIndex = 0; deviceIndex < numJoysticks; deviceIndex++)
			{
				if (sdl.IsGameController(deviceIndex) != SdlBool.True)
				{
					continue;
				}

				OpenGamepad(deviceIndex);
			}
		}

		/// <summary>
		/// Resolves a human-readable display name for a gamepad.
		///
		/// SDL reports a generic placeholder name ("Generic X-Box pad", etc.)
		/// when the device's vendor/product isn't in SDL's controller database
		/// — which happens for pads running in a generic XInput/X-Box mode even
		/// though the physical device is e.g. a GameSir G7 SE. To avoid showing
		/// "Generic X-Box pad" for every such pad, generic names are enriched
		/// with the USB vendor/product IDs, and well-known vendor IDs are
		/// mapped to their brand name.
		/// </summary>
		private unsafe string ResolveGamepadDisplayName(
			GameController* controller,
			Joystick* joystick,
			int instanceId)
		{
			var namePtr = sdl.GameControllerName(controller);

			string name = namePtr != null
				? System
					.Runtime
					.InteropServices
					.Marshal
					.PtrToStringAnsi((IntPtr)namePtr)
				: null;

			if (string.IsNullOrEmpty(name))
			{
				name = $"SDL Controller {instanceId}";
			}

			// Only compensate for the known generic placeholders; leave real
			// names (from SDL's database) untouched.

			if (!IsGenericGamepadName(name))
			{
				return name;
			}

			ushort vendor = joystick != null
				? sdl.JoystickGetVendor(joystick)
				: (ushort)0;

			ushort product = joystick != null
				? sdl.JoystickGetProduct(joystick)
				: (ushort)0;

			string vendorName = GetKnownVendorName(vendor);

			if (vendorName != null)
			{
				return $"{vendorName} ({vendor:X4}:{product:X4})";
			}

			if (vendor != 0 || product != 0)
			{
				return $"{name} ({vendor:X4}:{product:X4})";
			}

			return name;
		}

		/// <summary>
		/// True when SDL fell back to a generic placeholder name because the
		/// device is not in its controller database.
		/// </summary>
		private static bool IsGenericGamepadName(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return true;
			}

			return name.StartsWith("Generic ")
				|| name.StartsWith("SDL Controller")
				|| name == "Xbox Controller"
				|| name == "X-Box pad"
				|| name == "XInput Controller"
				|| name == "Gamepad";
		}

		/// <summary>
		/// USB vendor IDs of common gamepad makers, for naming pads SDL only
		/// knows generically. Extend as needed.
		/// </summary>
		private static string GetKnownVendorName(ushort vendor)
		{
			switch (vendor)
			{
				case 0x3537:
					return "GameSir";

				case 0x2f24:
					return "GameSir";

				case 0x28de:
					return "Valve";

				case 0x0f0d:
					return "Hori";

				case 0x24c6:
					return "PowerA";

				case 0x0738:
					return "Mad Catz";

				case 0x0e6f:
					return "PDP";

				case 0x3285:
					return "Nacon";

				case 0x2e24:
					return "Hyperkin";

				default:
					return null;
			}
		}

		private unsafe void OpenGamepad(int deviceIndex)
		{
			var controller = sdl.GameControllerOpen(deviceIndex);

			if (controller == null)
			{
				return;
			}

			var joystick = sdl.GameControllerGetJoystick(controller);

			int instanceId = sdl.JoystickInstanceID(joystick);

			if (gamepadsByInstance.ContainsKey(instanceId))
			{
				sdl.GameControllerClose(controller);

				return;
			}

			string name = ResolveGamepadDisplayName(
				controller,
				joystick,
				instanceId);

			var gamepad = new SDLGamepadDevice(
				$"sdl-gamepad-{instanceId}",
				name,
				sdl,
				(IntPtr)controller,
				logger);

			EnumerateGamepadSources(gamepad, controller);

			EnumerateUnmappedJoystickButtons(
				gamepad,
				controller,
				instanceId);

			gamepad.SetConnectionState(
				EInputDeviceConnectionState.Connected);

			gamepadsByInstance[instanceId] = gamepad;

			openControllers[instanceId] = (IntPtr)controller;

			RegisterDevice(gamepad);

			logger?
				.Prepare(GetType(), ESeverity.VERBOSE)
				.Log($"Gamepad connected: '{name}' (instance {instanceId})");
		}

		private unsafe void EnumerateGamepadSources(
			SDLGamepadDevice gamepad,
			GameController* controller)
		{
			// Buttons (face, shoulder, dpad, stick clicks, paddles). Register
			// ALL known buttons unconditionally — GameControllerHasButton can
			// under-report (e.g. Xbox Elite paddles over evdev), and a
			// registered-but-unused source is harmless (it just never gets
			// events). This keeps back buttons / paddles visible.

			foreach (GameControllerButton button in Enum.GetValues(
				typeof(GameControllerButton)))
			{
				string sourceId = ConvertButtonToSourceId(button);

				if (sourceId == null)
				{
					continue;
				}

				gamepad.RegisterSource(sourceId, EInputValueKind.Button);
			}

			// Axes: sticks (as 2D) and triggers (as 1D).

			gamepad.RegisterSource("LeftStick", EInputValueKind.Vector2);

			gamepad.RegisterSource("RightStick", EInputValueKind.Vector2);

			if (sdl.GameControllerHasAxis(
				controller,
				GameControllerAxis.Triggerleft) == SdlBool.True)
			{
				gamepad.RegisterSource("LeftTrigger", EInputValueKind.Float);
			}

			if (sdl.GameControllerHasAxis(
				controller,
				GameControllerAxis.Triggerright) == SdlBool.True)
			{
				gamepad.RegisterSource("RightTrigger", EInputValueKind.Float);
			}

			// Capabilities + metadata.

			// Haptics can be exposed at the controller level (HIDAPI pads) or
			// only at the joystick level (evdev force feedback); count either.

			bool hasRumble = gamepad.SupportsHaptics;

			bool hasGyro = sdl.GameControllerHasSensor(
				controller,
				SensorType.Gyro) == SdlBool.True;

			bool hasAccel = sdl.GameControllerHasSensor(
				controller,
				SensorType.Accel) == SdlBool.True;

			bool hasLED = sdl.GameControllerHasLED(controller)
				== SdlBool.True;

			int numTouchpads = sdl.GameControllerGetNumTouchpads(controller);

			if (hasGyro)
			{
				gamepad.RegisterSource("Gyro", EInputValueKind.Vector3);

				sdl.GameControllerSetSensorEnabled(
					controller,
					SensorType.Gyro,
					SdlBool.True);
			}

			if (hasAccel)
			{
				gamepad.RegisterSource("Accelerometer", EInputValueKind.Vector3);

				sdl.GameControllerSetSensorEnabled(
					controller,
					SensorType.Accel,
					SdlBool.True);
			}

			for (int i = 0; i < numTouchpads; i++)
			{
				gamepad.RegisterSource(
					$"Touchpad{i}",
					EInputValueKind.Vector2);
			}

			gamepad.SetCapabilities(new DeviceCapabilities
			{
				ButtonCount = 15,
				AxisCount = 2,
				Axis2DCount = 2,
				TouchPointCount = numTouchpads > 0
					? sdl.GameControllerGetNumTouchpadFingers(controller, 0)
					: 0,
				PaddleCount = CountUnmappedJoystickButtons(controller),
				HasGyroscope = hasGyro,
				HasAccelerometer = hasAccel,
				HasHaptics = hasRumble,
				HasLED = hasLED,
			});

			var joystickForMetadata = sdl.GameControllerGetJoystick(controller);

			var metadata = DeviceMetadata.CreateDefault(
				gamepad.DisplayName);

			metadata.Manufacturer = GetKnownVendorName(
				joystickForMetadata != null
					? sdl.JoystickGetVendor(joystickForMetadata)
					: (ushort)0)
				?? "Unknown";

			metadata.ProductName = gamepad.DisplayName;

			metadata.ConnectionType = "USB";

			metadata.VendorId = joystickForMetadata != null
				? sdl.JoystickGetVendor(joystickForMetadata)
				: (ushort)0;

			metadata.ProductId = joystickForMetadata != null
				? sdl.JoystickGetProduct(joystickForMetadata)
				: (ushort)0;

			gamepad.SetMetadata(metadata);
		}

		/// <summary>
		/// Registers sources for physical buttons that SDL's controller mapping
		/// does NOT bind to a <see cref="GameControllerButton"/>. These are the
		/// extra rear buttons found on enthusiast pads (GameSir G7 SE M1/M2,
		/// Xbox Elite P1–P4, Steam Deck L4/L5, share/capture keys). SDL emits
		/// them only as JOYBUTTON events, so without this they are invisible to
		/// the controller API and dropped. The first four unmapped buttons are
		/// exposed as <c>Paddle1..4</c> (the documented convention); any
		/// further ones as <c>ExtraButton1..N</c>.
		/// </summary>
		private unsafe void EnumerateUnmappedJoystickButtons(
			SDLGamepadDevice gamepad,
			GameController* controller,
			int instanceId)
		{
			var joystick = sdl.GameControllerGetJoystick(controller);

			if (joystick == null)
			{
				mappedJoystickButtons[instanceId] = new HashSet<int>();

				unmappedButtonSourceIds[instanceId] =
					new Dictionary<int, string>();

				return;
			}

			int joystickButtonCount = sdl.JoystickNumButtons(joystick);

			// Which raw joystick buttons are already claimed by the mapping.
			//
			// We deliberately parse the SDL mapping STRING instead of calling
			// GameControllerGetBindForButton: that function returns a
			// GameControllerButtonBind by value, and Mono's ABI handling of
			// that union struct trips a runtime assertion
			// (mini-amd64.c: "class1 != ARG_CLASS_NO_CLASS") and hard-crashes
			// the player/editor on Linux. The mapping string is the same
			// information in a form (a char*) that marshals safely.

			var mapped = ParseMappedJoystickButtons(controller);

			mappedJoystickButtons[instanceId] = mapped;

			// Register the leftovers as paddle / extra-button sources.

			var sourcesByRawIndex = new Dictionary<int, string>();

			int paddleIndex = 1;

			int extraIndex = 1;

			for (int raw = 0; raw < joystickButtonCount; raw++)
			{
				if (mapped.Contains(raw))
				{
					continue;
				}

				string sourceId;

				if (paddleIndex <= 4)
				{
					sourceId = $"Paddle{paddleIndex}";

					paddleIndex++;
				}
				else
				{
					sourceId = $"ExtraButton{extraIndex}";

					extraIndex++;
				}

				gamepad.RegisterSource(sourceId, EInputValueKind.Button);

				sourcesByRawIndex[raw] = sourceId;
			}

			unmappedButtonSourceIds[instanceId] = sourcesByRawIndex;
		}

		/// <summary>
		/// Extracts the raw joystick button indices claimed by a controller's
		/// SDL mapping, by parsing the mapping string
		/// (e.g. <c>...,a:b0,b:b1,x:b3,...,dpup:h0.1,...</c>). Only <c>bN</c>
		/// tokens are collected — <c>aN</c> (axis) and <c>hX.Y</c> (hat)
		/// bindings do not consume joystick button slots.
		/// </summary>
		private unsafe HashSet<int> ParseMappedJoystickButtons(
			GameController* controller)
		{
			var mapped = new HashSet<int>();

			// GameControllerMappingS returns a marshalled managed string, so
			// there is no pointer lifetime/encoding concern here.

			string mapping = sdl.GameControllerMappingS(controller);

			if (string.IsNullOrEmpty(mapping))
			{
				return mapped;
			}

			// Mapping fields are comma-separated "target:source" pairs. The
			// first two fields are the GUID and the name; skip those.

			int commaIndex = mapping.IndexOf(',');

			if (commaIndex < 0)
			{
				return mapped;
			}

			commaIndex = mapping.IndexOf(',', commaIndex + 1);

			if (commaIndex < 0)
			{
				return mapped;
			}

			int fieldStart = commaIndex + 1;

			while (fieldStart < mapping.Length)
			{
				int fieldEnd = mapping.IndexOf(',', fieldStart);

				if (fieldEnd < 0)
				{
					fieldEnd = mapping.Length;
				}

				// A field is "target:source" — we only care about the source.

				int colonIndex = mapping.IndexOf(':', fieldStart);

				if (colonIndex >= 0 && colonIndex < fieldEnd)
				{
					int sourceStart = colonIndex + 1;

					// SDL button source tokens look like "b17".

					if (sourceStart < fieldEnd
						&& (mapping[sourceStart] == 'b'
							|| mapping[sourceStart] == 'B'))
					{
						int value = 0;

						bool parsed = true;

						for (int i = sourceStart + 1; i < fieldEnd; i++)
						{
							char c = mapping[i];

							if (c < '0' || c > '9')
							{
								parsed = false;

								break;
							}

							value = value * 10 + (c - '0');
						}

						if (parsed)
						{
							mapped.Add(value);
						}
					}
				}

				fieldStart = fieldEnd + 1;
			}

			return mapped;
		}

		/// <summary>
		/// Counts the physical buttons the pad reports that SDL's mapping does
		/// not bind — i.e. the back paddles / extra rear buttons that become
		/// `Paddle*` / `ExtraButton*` sources.
		/// </summary>
		private unsafe int CountUnmappedJoystickButtons(
			GameController* controller)
		{
			var joystick = sdl.GameControllerGetJoystick(controller);

			if (joystick == null)
			{
				return 0;
			}

			int buttonCount = sdl.JoystickNumButtons(joystick);

			var mapped = ParseMappedJoystickButtons(controller);

			int count = 0;

			for (int raw = 0; raw < buttonCount; raw++)
			{
				if (!mapped.Contains(raw))
				{
					count++;
				}
			}

			return count;
		}

		private void CloseGamepad(int instanceId)
		{
			if (!gamepadsByInstance.TryGetValue(
				instanceId,
				out var gamepad))
			{
				return;
			}

			gamepad.SetConnectionState(
				EInputDeviceConnectionState.Disconnected);

			if (openControllers.TryGetValue(instanceId, out var ptr))
			{
				unsafe
				{
					sdl.GameControllerClose((GameController*)ptr);
				}

				openControllers.Remove(instanceId);
			}

			gamepadsByInstance.Remove(instanceId);

			mappedJoystickButtons.Remove(instanceId);

			unmappedButtonSourceIds.Remove(instanceId);

			devices.Remove(gamepad);

			DeviceDisconnected?.Invoke(gamepad);

			logger?
				.Prepare(GetType(), ESeverity.VERBOSE)
				.Log($"Gamepad disconnected (instance {instanceId})");
		}

		private void RegisterDevice(InputDeviceState device)
		{
			devices.Add(device);

			DeviceConnected?.Invoke(device);
		}

		/// <summary>
		/// Defers a device connect/disconnect so it is applied on the main
		/// thread (device-list mutation and connect events are not
		/// thread-safe). When polling on the main thread, runs immediately.
		/// </summary>
		private void DeferDeviceChange(Action change)
		{
			lock (deviceChangeGate)
			{
				pendingDeviceChanges.Enqueue(change);
			}
		}

		/// <summary>
		/// Applies deferred device connect/disconnect. Must be called on the
		/// main thread (the manager calls it during Update, before draining).
		/// </summary>
		public void ApplyPendingDeviceChanges()
		{
			while (true)
			{
				Action change;

				lock (deviceChangeGate)
				{
					if (pendingDeviceChanges.Count == 0)
					{
						break;
					}

					change = pendingDeviceChanges.Dequeue();
				}

				change();
			}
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

			Event evt;

			unsafe
			{
				while (sdl.PollEvent(&evt) != 0)
				{
					HandleEvent(evt);
				}
			}

			// Sensors are polled (SDL does not push sensor events reliably on
			// all platforms).

			PollSensors();
		}

		private double EventTime(uint sdlTimestamp)
		{
			// SDL timestamps are milliseconds since SDL init.

			return sdlTimestamp / 1000.0;
		}

		private unsafe void HandleEvent(Event evt)
		{
			switch ((EventType)evt.Type)
			{
				case EventType.Keydown:
				case EventType.Keyup:
					HandleKeyEvent(evt);

					break;

				case EventType.Mousemotion:
				case EventType.Mousebuttondown:
				case EventType.Mousebuttonup:
				case EventType.Mousewheel:
					HandleMouseEvent(evt);

					break;

				case EventType.Controllerdeviceadded:
					DeferDeviceChange(() => OpenGamepad(evt.Cdevice.Which));

					break;

				case EventType.Controllerdeviceremoved:
					DeferDeviceChange(() => CloseGamepad(evt.Cdevice.Which));

					break;

				case EventType.Controllerbuttondown:
				case EventType.Controllerbuttonup:
					HandleControllerButton(evt);

					break;

				case EventType.Controlleraxismotion:
					HandleControllerAxis(evt);

					break;

				case EventType.Controllertouchpaddown:
				case EventType.Controllertouchpadmotion:
				case EventType.Controllertouchpadup:
					HandleControllerTouchpad(evt);

					break;

				case EventType.Fingerdown:
				case EventType.Fingerup:
				case EventType.Fingermotion:
					HandleTouchpad(evt);

					break;

				case EventType.Joybuttondown:
				case EventType.Joybuttonup:
					HandleJoystickButton(evt);

					break;
			}
		}

		/// <summary>
		/// Handles raw joystick button events for physical buttons SDL's
		/// controller mapping does not bind (back paddles, extra rear buttons).
		/// Mapped buttons are ignored here — SDL already delivers those as
		/// controller button events, and feeding them twice would double-fire.
		/// </summary>
		private void HandleJoystickButton(Event evt)
		{
			int instanceId = evt.Jbutton.Which;

			if (!gamepadsByInstance.TryGetValue(
				instanceId,
				out var gamepad))
			{
				return;
			}

			if (!unmappedButtonSourceIds.TryGetValue(
				instanceId,
				out var sourcesByRawIndex))
			{
				return;
			}

			int rawButton = evt.Jbutton.Button;

			if (!sourcesByRawIndex.TryGetValue(
				rawButton,
				out string sourceId))
			{
				// Bound to a controller button (handled elsewhere) or
				// unknown — nothing to do.

				return;
			}

			bool pressed = evt.Type == (uint)EventType.Joybuttondown;

			EnqueueSource(
				gamepad,
				sourceId,
				InputValue.FromButton(pressed),
				EventTime(evt.Jbutton.Timestamp));
		}

		// The DS4/DS5 touchpad arrives as controller touchpad events
		// (Ctouchpad), not generic finger events.

		private void HandleControllerTouchpad(Event evt)
		{
			int instanceId = evt.Ctouchpad.Which;

			if (!gamepadsByInstance.TryGetValue(
				instanceId,
				out var gamepad))
			{
				return;
			}

			int touchpadIndex = evt.Ctouchpad.Touchpad;

			string sourceId = $"Touchpad{touchpadIndex}";

			int sourceHandle = gamepad.GetSourceHandle(sourceId);

			if (sourceHandle < 0)
			{
				return;
			}

			bool active = evt.Type != (uint)EventType.Controllertouchpadup;

			// X/Y are normalized 0..1 within the touchpad.

			var value = active
				? new System.Numerics.Vector2(
					evt.Ctouchpad.X,
					evt.Ctouchpad.Y)
				: System.Numerics.Vector2.Zero;

			Enqueue(
				gamepad.Handle,
				sourceHandle,
				InputValue.FromVector2(value),
				EventTime(evt.Ctouchpad.Timestamp),
				0);
		}

		private void HandleKeyEvent(Event evt)
		{
			if (keyboardDevice == null)
			{
				return;
			}

			bool pressed = evt.Type == (uint)EventType.Keydown;

			var key = (KeyCode)evt.Key.Keysym.Sym;

			string sourceId = ConvertSDLKeyToSourceId(key);

			int sourceHandle = keyboardDevice.GetSourceHandle(sourceId);

			if (sourceHandle < 0)
			{
				return;
			}

			Enqueue(
				keyboardDevice.Handle,
				sourceHandle,
				InputValue.FromButton(pressed),
				EventTime(evt.Key.Timestamp),
				evt.Key.Timestamp);
		}

		private void HandleMouseEvent(Event evt)
		{
			if (mouseDevice == null)
			{
				return;
			}

			if (evt.Type == (uint)EventType.Mousemotion)
			{
				EnqueueSource(
					mouseDevice,
					"MousePosition",
					InputValue.FromVector2(
						new System.Numerics.Vector2(
							evt.Motion.X,
							evt.Motion.Y)),
					EventTime(evt.Motion.Timestamp));

				EnqueueSource(
					mouseDevice,
					"MouseDelta",
					InputValue.FromVector2(
						new System.Numerics.Vector2(
							evt.Motion.Xrel,
							evt.Motion.Yrel)),
					EventTime(evt.Motion.Timestamp));
			}
			else if (evt.Type == (uint)EventType.Mousebuttondown
				|| evt.Type == (uint)EventType.Mousebuttonup)
			{
				bool pressed = evt.Type == (uint)EventType.Mousebuttondown;

				int button = evt.Button.Button - 1; // SDL buttons are 1-based

				EnqueueSource(
					mouseDevice,
					$"MouseButton{button}",
					InputValue.FromButton(pressed),
					EventTime(evt.Button.Timestamp));
			}
			else if (evt.Type == (uint)EventType.Mousewheel)
			{
				EnqueueSource(
					mouseDevice,
					"MouseScroll",
					InputValue.FromFloat(evt.Wheel.PreciseY),
					EventTime(evt.Wheel.Timestamp));
			}
		}

		private void HandleControllerButton(Event evt)
		{
			int instanceId = evt.Cbutton.Which;

			if (!gamepadsByInstance.TryGetValue(
				instanceId,
				out var gamepad))
			{
				return;
			}

			var button = (GameControllerButton)evt.Cbutton.Button;

			bool pressed = evt.Type == (uint)EventType.Controllerbuttondown;

			string sourceId = ConvertButtonToSourceId(button);

			if (sourceId == null)
			{
				return;
			}

			EnqueueSource(
				gamepad,
				sourceId,
				InputValue.FromButton(pressed),
				EventTime(evt.Cbutton.Timestamp));
		}

		private void HandleControllerAxis(Event evt)
		{
			int instanceId = evt.Caxis.Which;

			if (!gamepadsByInstance.TryGetValue(
				instanceId,
				out var gamepad))
			{
				return;
			}

			float normalized = evt.Caxis.Value / 32768.0f;

			double time = EventTime(evt.Caxis.Timestamp);

			switch ((GameControllerAxis)evt.Caxis.Axis)
			{
				case GameControllerAxis.Leftx:
					UpdateStick(gamepad, "LeftStick", true, normalized, time);

					break;

				case GameControllerAxis.Lefty:
					UpdateStick(gamepad, "LeftStick", false, normalized, time);

					break;

				case GameControllerAxis.Rightx:
					UpdateStick(gamepad, "RightStick", true, normalized, time);

					break;

				case GameControllerAxis.Righty:
					UpdateStick(gamepad, "RightStick", false, normalized, time);

					break;

				case GameControllerAxis.Triggerleft:
					EnqueueSource(
						gamepad,
						"LeftTrigger",
						InputValue.FromFloat(Math.Max(0f, normalized)),
						time);

					break;

				case GameControllerAxis.Triggerright:
					EnqueueSource(
						gamepad,
						"RightTrigger",
						InputValue.FromFloat(Math.Max(0f, normalized)),
						time);

					break;
			}
		}

		private void UpdateStick(
			SDLGamepadDevice gamepad,
			string stickId,
			bool isX,
			float value,
			double time)
		{
			int sourceHandle = gamepad.GetSourceHandle(stickId);

			if (sourceHandle < 0)
			{
				return;
			}

			// Read the pending value tracked by THIS backend, not the device
			// (whose state lags a frame behind until the manager drains).

			var key = (gamepad.Handle, stickId);

			if (!pendingStickValues.TryGetValue(key, out var vec))
			{
				vec = System.Numerics.Vector2.Zero;
			}

			// Negate Y so up = positive (SDL Y is down-positive).

			vec = isX
				? new System.Numerics.Vector2(value, vec.Y)
				: new System.Numerics.Vector2(vec.X, -value);

			pendingStickValues[key] = vec;

			Enqueue(
				gamepad.Handle,
				sourceHandle,
				InputValue.FromVector2(vec),
				time,
				0);
		}

		private void HandleTouchpad(Event evt)
		{
			// SDL touchpad events carry TouchID identifying the controller's
			// touchpad. Map to the gamepad's TouchpadN source.

			foreach (var kvp in gamepadsByInstance)
			{
				var gamepad = kvp.Value;

				int sourceHandle = gamepad.GetSourceHandle("Touchpad0");

				if (sourceHandle < 0)
				{
					continue;
				}

				bool active = evt.Type != (uint)EventType.Fingerup;

				var value = active
					? new System.Numerics.Vector2(evt.Tfinger.X, evt.Tfinger.Y)
					: System.Numerics.Vector2.Zero;

				Enqueue(
					gamepad.Handle,
					sourceHandle,
					InputValue.FromVector2(value),
					EventTime(evt.Tfinger.Timestamp),
					0);

				break; // first touchpad-capable pad
			}
		}

		private unsafe void PollSensors()
		{
			// stackalloc once, outside the loop.

			var data = stackalloc float[3];

			foreach (var kvp in gamepadsByInstance)
			{
				var gamepad = kvp.Value;

				if (gamepad.ControllerPtr == IntPtr.Zero)
				{
					continue;
				}

				var controller = (GameController*)gamepad.ControllerPtr;

				int gyroHandle = gamepad.GetSourceHandle("Gyro");

				if (gyroHandle >= 0)
				{


					if (sdl.GameControllerGetSensorData(
						controller,
						SensorType.Gyro,
						data,
						3) == 0)
					{
						Enqueue(
							gamepad.Handle,
							gyroHandle,
							InputValue.FromVector3(
								new System.Numerics.Vector3(
									data[0],
									data[1],
									data[2])),
							0,
							0);
					}
				}

				int accelHandle = gamepad.GetSourceHandle("Accelerometer");

				if (accelHandle >= 0)
				{


					if (sdl.GameControllerGetSensorData(
						controller,
						SensorType.Accel,
						data,
						3) == 0)
					{
						Enqueue(
							gamepad.Handle,
							accelHandle,
							InputValue.FromVector3(
								new System.Numerics.Vector3(
									data[0],
									data[1],
									data[2])),
							0,
							0);
					}
				}
			}
		}

		private void EnqueueSource(
			InputDeviceState device,
			string sourceId,
			InputValue value,
			double time)
		{
			int sourceHandle = device.GetSourceHandle(sourceId);

			if (sourceHandle < 0)
			{
				return;
			}

			Enqueue(
				device.Handle,
				sourceHandle,
				value,
				time,
				0);
		}

		private void Enqueue(
			int deviceHandle,
			int sourceHandle,
			InputValue value,
			double time,
			long frame)
		{
			eventQueue.Enqueue(new InputSourceEvent(
				deviceHandle,
				sourceHandle,
				value,
				time,
				frame));
		}

		/// <inheritdoc/>
		public int DrainEvents(Span<InputSourceEvent> buffer)
		{
			// Thread-safe drain from the concurrent queue.

			return eventQueue.Drain(buffer);
		}

		#endregion

		#region ID conversions

		private static string ConvertSDLKeyToSourceId(KeyCode key)
		{
			string keyName = key.ToString();

			if (keyName.StartsWith("K")
				&& keyName.Length > 1)
			{
				string coreName = keyName[1..];

				return coreName switch
				{
					"Return" => "KeyEnter",
					"Lshift" => "KeyLeftShift",
					"Rshift" => "KeyRightShift",
					"Lctrl" => "KeyLeftCtrl",
					"Rctrl" => "KeyRightCtrl",
					"Lalt" => "KeyLeftAlt",
					"Ralt" => "KeyRightAlt",
					"Lgui" => "KeyLeftCommand",
					"Rgui" => "KeyRightCommand",
					_ => "Key" + coreName,
				};
			}

			return "Key" + keyName;
		}

		private static string ConvertButtonToSourceId(
			GameControllerButton button)
		{
			// Positional face-button names (ButtonSouth/East/West/North) are
			// the canonical well-known ids the presets and bindings use —
			// they are layout-independent across Xbox (A/B/X/Y) and
			// PlayStation (Cross/Circle/Square/Triangle).

			return button switch
			{
				GameControllerButton.A => "ButtonSouth",
				GameControllerButton.B => "ButtonEast",
				GameControllerButton.X => "ButtonWest",
				GameControllerButton.Y => "ButtonNorth",
				GameControllerButton.Back => "ButtonBack",
				GameControllerButton.Guide => "ButtonGuide",
				GameControllerButton.Start => "ButtonStart",
				GameControllerButton.Leftstick => "LeftStickPress",
				GameControllerButton.Rightstick => "RightStickPress",
				GameControllerButton.Leftshoulder => "LeftShoulder",
				GameControllerButton.Rightshoulder => "RightShoulder",
				GameControllerButton.DpadUp => "DPadUp",
				GameControllerButton.DpadDown => "DPadDown",
				GameControllerButton.DpadLeft => "DPadLeft",
				GameControllerButton.DpadRight => "DPadRight",
				GameControllerButton.Paddle1 => "Paddle1",
				GameControllerButton.Paddle2 => "Paddle2",
				GameControllerButton.Paddle3 => "Paddle3",
				GameControllerButton.Paddle4 => "Paddle4",
				GameControllerButton.Misc1 => "Misc1",
				GameControllerButton.Touchpad => "TouchpadClick",
				_ => null,
			};
		}

		#endregion

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();
		}
	}
}
