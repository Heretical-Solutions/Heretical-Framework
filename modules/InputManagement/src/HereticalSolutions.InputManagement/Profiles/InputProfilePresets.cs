using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Built-in profile presets, loadable by id. Ship as compiled DTOs;
	/// JSON-embedded variants can be added when the Persistence integration
	/// lands without changing call sites.
	/// </summary>
	public static class InputProfilePresets
	{
		/// <summary>Keyboard+mouse WASD preset id.</summary>
		public const string KBM_WASD = "preset_kbm_wasd";

		/// <summary>Standard gamepad preset id.</summary>
		public const string GAMEPAD_STANDARD = "preset_gamepad_standard";

		/// <summary>
		/// Debug playground preset id — a broad set of test actions covering
		/// every interaction kind and value type, bound across keyboard,
		/// mouse and gamepad, for exercising the debug window.
		/// </summary>
		public const string DEBUG_PLAYGROUND = "preset_debug_playground";

		/// <summary>
		/// Creates a preset by id, or null when unknown.
		/// </summary>
		public static InputProfileDTO Create(string presetId)
		{
			switch (presetId)
			{
				case KBM_WASD:
					return CreateKbmWasd();

				case GAMEPAD_STANDARD:
					return CreateGamepadStandard();

				case DEBUG_PLAYGROUND:
					return CreateDebugPlayground();

				default:
					return null;
			}
		}

		/// <summary>
		/// KBM WASD: move (WASD composite + arrows), jump (Space),
		/// sprint (LeftShift hold-context), fire (MouseButton0).
		/// </summary>
		public static InputProfileDTO CreateKbmWasd()
		{
			var profile = new InputProfileDTO
			{
				ProfileId = KBM_WASD,
				ProfileName = "Keyboard & Mouse (WASD)",
				PlatformTag = "desktop",
				IsPreset = true,
			};

			// move: WASD composite → Vector2.

			var move = new InputActionDTO("move", EInputValueKind.Vector2, "Move");

			move.Category = "Movement";

			move.Sets.Add(new ActivationSetDTO
			{
				DisplayName = "WASD",
				Requirements =
				{
					new RequirementDTO
					{
						Interaction = EInputInteraction.Continuous,
						Composite = CompositeDTO.Axis2D(
							"KeyW", "KeyS", "KeyA", "KeyD"),
						Processors = { ProcessorDTO.Normalize() },
					},
				},
			});

			profile.Actions.Add(move);

			// jump: Space press.

			var jump = new InputActionDTO("jump", EInputValueKind.Button, "Jump");

			jump.Category = "Movement";

			jump.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("Space", EInputInteraction.Press)));

			profile.Actions.Add(jump);

			// fire: left mouse.

			var fire = new InputActionDTO("fire", EInputValueKind.Button, "Fire");

			fire.Category = "Combat";

			fire.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("mouse:MouseButton0", EInputInteraction.Press)));

			profile.Actions.Add(fire);

			return profile;
		}

		/// <summary>
		/// Standard gamepad: move (left stick), jump (ButtonSouth / A),
		/// fire (right trigger continuous).
		/// </summary>
		public static InputProfileDTO CreateGamepadStandard()
		{
			var profile = new InputProfileDTO
			{
				ProfileId = GAMEPAD_STANDARD,
				ProfileName = "Standard Gamepad",
				PlatformTag = "gamepad",
				IsPreset = true,
			};

			// move: left stick.

			var move = new InputActionDTO("move", EInputValueKind.Vector2, "Move");

			move.Category = "Movement";

			move.Sets.Add(new ActivationSetDTO
			{
				DisplayName = "Left Stick",
				Requirements =
				{
					new RequirementDTO
					{
						SourcePath = "gamepad:LeftStick",
						Interaction = EInputInteraction.Continuous,
						Processors =
						{
							ProcessorDTO.Deadzone(0.15f),
							ProcessorDTO.Normalize(),
						},
					},
				},
			});

			profile.Actions.Add(move);

			// jump: south button.

			var jump = new InputActionDTO("jump", EInputValueKind.Button, "Jump");

			jump.Category = "Movement";

			jump.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:ButtonSouth", EInputInteraction.Press)));

			profile.Actions.Add(jump);

			// fire: right trigger (analog → button by threshold).

			var fire = new InputActionDTO("fire", EInputValueKind.Button, "Fire");

			fire.Category = "Combat";

			fire.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:RightTrigger", EInputInteraction.Press)));

			profile.Actions.Add(fire);

			return profile;
		}

		/// <summary>
		/// Debug playground: a broad set of test actions covering every
		/// interaction kind and value type, bound across keyboard, mouse and
		/// gamepad (OR-ed activation sets), for exercising the debug window.
		/// </summary>
		public static InputProfileDTO CreateDebugPlayground()
		{
			var profile = new InputProfileDTO
			{
				ProfileId = DEBUG_PLAYGROUND,
				ProfileName = "Debug Playground",
				Description = "Test actions for every interaction and value kind",
				PlatformTag = "debug",
				IsPreset = true,
			};

			// --- Vector2: move (WASD composite OR left stick) ---

			var move = new InputActionDTO("move", EInputValueKind.Vector2, "Move");

			move.Category = "Vector2";

			move.Sets.Add(new ActivationSetDTO
			{
				DisplayName = "WASD",
				Requirements =
				{
					new RequirementDTO
					{
						Interaction = EInputInteraction.Continuous,
						Composite = CompositeDTO.Axis2D(
							"KeyW", "KeyS", "KeyA", "KeyD"),
						Processors = { ProcessorDTO.Normalize() },
					},
				},
			});

			move.Sets.Add(new ActivationSetDTO
			{
				DisplayName = "Left Stick",
				Requirements =
				{
					new RequirementDTO
					{
						SourcePath = "gamepad:LeftStick",
						Interaction = EInputInteraction.Continuous,
						Processors =
						{
							ProcessorDTO.Deadzone(0.12f),
							ProcessorDTO.Normalize(),
						},
					},
				},
			});

			profile.Actions.Add(move);

			// --- Vector2: look (mouse delta OR right stick) ---

			var look = new InputActionDTO("look", EInputValueKind.Vector2, "Look");

			look.Category = "Vector2";

			look.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("mouse:MouseDelta", EInputInteraction.Continuous)));

			look.Sets.Add(ActivationSetDTO.Of(new RequirementDTO
			{
				SourcePath = "gamepad:RightStick",
				Interaction = EInputInteraction.Continuous,
				Processors = { ProcessorDTO.Deadzone(0.12f) },
			}));

			profile.Actions.Add(look);

			// --- Float: throttle (scroll OR right trigger) ---

			var throttle = new InputActionDTO("throttle", EInputValueKind.Float, "Throttle");

			throttle.Category = "Float";

			throttle.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("mouse:MouseScroll", EInputInteraction.Continuous)));

			throttle.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:RightTrigger", EInputInteraction.Continuous)));

			profile.Actions.Add(throttle);

			// --- Button: press (Space OR gamepad south) ---

			var press = new InputActionDTO("press", EInputValueKind.Button, "Press");

			press.Category = "Button";

			press.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("Space", EInputInteraction.Press)));

			press.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:ButtonSouth", EInputInteraction.Press)));

			profile.Actions.Add(press);

			// --- Button: hold (KeyF OR gamepad west, 0.5s) ---

			var holdParams = InteractionParams.Default;

			holdParams.HoldDuration = 0.5f;

			var hold = new InputActionDTO("hold", EInputValueKind.Button, "Hold");

			hold.Category = "Button";

			hold.Sets.Add(ActivationSetDTO.Of(new RequirementDTO
			{
				SourcePath = "KeyF",
				Interaction = EInputInteraction.Hold,
				Params = holdParams,
			}));

			hold.Sets.Add(ActivationSetDTO.Of(new RequirementDTO
			{
				SourcePath = "gamepad:ButtonWest",
				Interaction = EInputInteraction.Hold,
				Params = holdParams,
			}));

			profile.Actions.Add(hold);

			// --- Button: double-tap (KeyT OR gamepad east) ---

			var doubleTap = new InputActionDTO("double_tap", EInputValueKind.Button, "Double Tap");

			doubleTap.Category = "Button";

			doubleTap.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("KeyT", EInputInteraction.DoubleTap)));

			doubleTap.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:ButtonEast", EInputInteraction.DoubleTap)));

			profile.Actions.Add(doubleTap);

			// --- Combo: hold-modifier + press (Ctrl+R OR trigger+bumper) ---

			var combo = new InputActionDTO("combo", EInputValueKind.Button, "Combo (mod+press)");

			combo.Category = "Combo";

			combo.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("KeyLeftCtrl", EInputInteraction.Continuous),
				RequirementDTO.Of("KeyR", EInputInteraction.Press)));

			combo.Sets.Add(ActivationSetDTO.Of(
				RequirementDTO.Of("gamepad:LeftTrigger", EInputInteraction.Continuous),
				RequirementDTO.Of("gamepad:LeftShoulder", EInputInteraction.Press)));

			profile.Actions.Add(combo);

			return profile;
		}
	}
}
