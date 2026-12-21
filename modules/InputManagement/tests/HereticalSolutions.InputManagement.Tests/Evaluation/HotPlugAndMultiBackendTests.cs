using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 4: hot-plug re-resolution and multi-backend merge with
	/// per-backend device-class filters (architecture §6.4, §12.1).
	/// </summary>
	public class HotPlugAndMultiBackendTests
	{
		private const float DT = 1f / 60f;

		private InputManager manager;

		private List<ActionEvent> events;

		[SetUp]
		public void SetUp()
		{
			manager = new InputManager();

			events = new List<ActionEvent>();

			manager.Subscribe(e => events.Add(e));
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
		}

		private static InputProfileDTO GamepadButtonProfile()
		{
			var profile = new InputProfileDTO { ProfileId = "p" };

			// Class-scoped: any gamepad's ButtonSouth.

			profile.Actions.Add(new InputActionDTO("jump", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("gamepad:ButtonSouth", EInputInteraction.Press)),
				},
			});

			return profile;
		}

		[Test]
		public void HotPlug_ClassScopedBinding_ResolvesOnConnect()
		{
			var backend = new FakeInputBackend();

			backend.Initialize();

			manager.RegisterBackend(backend);

			manager.LoadProfile(GamepadButtonProfile());

			// No gamepad yet: pressing nothing, idle frames, no events.

			backend.AdvanceFrame(DT);

			manager.Update(DT);

			Assert.IsEmpty(events);

			// Plug in a gamepad AFTER the profile loaded.

			var pad = backend.AddDevice(
				"pad-0",
				"Gamepad",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button));

			backend.PushEvent(pad, "ButtonSouth", InputValue.FromButton(true));

			backend.AdvanceFrame(DT);

			manager.Update(DT);

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			backend.Dispose();
		}

		[Test]
		public void HotUnplug_DeviceContributionZeroes()
		{
			var backend = new FakeInputBackend();

			backend.Initialize();

			var pad = backend.AddDevice(
				"pad-0",
				"Gamepad",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button));

			manager.RegisterBackend(backend);

			manager.LoadProfile(GamepadButtonProfile());

			int jump = manager.GetActionHandle("jump");

			// Hold the button (Continuous-style read via Press already fired).

			backend.PushEvent(pad, "ButtonSouth", InputValue.FromButton(true));

			backend.AdvanceFrame(DT);

			manager.Update(DT);

			Assert.IsTrue(events.Count > 0);

			// Unplug: the binding unresolves; action state resets.

			backend.RemoveDevice(pad);

			backend.AdvanceFrame(DT);

			manager.Update(DT);

			// After unplug, the action is no longer fed; a Canceled was emitted.

			bool canceled = false;

			foreach (var e in events)
			{
				if (e.Phase == EActionPhase.Canceled)
				{
					canceled = true;
				}
			}

			Assert.IsTrue(canceled, "No Canceled after unplug");

			backend.Dispose();
		}

		[Test]
		public void MultiBackend_ClassFilters_NoDoubleFeed()
		{
			// Unity-like backend feeding keyboard; SDL-like backend feeding
			// gamepads. Both live; a "keyboard:KeyW" binding resolves only
			// against the keyboard device, "gamepad:ButtonSouth" only against
			// the pad — no cross-feed, no double-feed.

			var unityBackend = new FakeInputBackend(
				EDeviceClass.Keyboard | EDeviceClass.Mouse);

			unityBackend.Initialize();

			var kbd = unityBackend.AddDevice(
				"unity-kbd",
				"Keyboard",
				EDeviceClass.Keyboard,
				("KeyW", EInputValueKind.Button));

			var sdlBackend = new FakeInputBackend(
				EDeviceClass.Gamepad | EDeviceClass.Sensor);

			sdlBackend.Initialize();

			var pad = sdlBackend.AddDevice(
				"sdl-pad-0",
				"Gamepad",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button));

			manager.RegisterBackend(unityBackend);

			manager.RegisterBackend(sdlBackend);

			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("confirm", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("keyboard:KeyW", EInputInteraction.Press)),
					ActivationSetDTO.Of(
						RequirementDTO.Of("gamepad:ButtonSouth", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			// Press on the keyboard backend.

			unityBackend.PushEvent(kbd, "KeyW", InputValue.FromButton(true));

			unityBackend.AdvanceFrame(DT);

			sdlBackend.AdvanceFrame(DT);

			manager.Update(DT);

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			// Press on the SDL backend (after releasing keyboard).

			unityBackend.PushEvent(kbd, "KeyW", InputValue.FromButton(false));

			unityBackend.AdvanceFrame(DT);

			sdlBackend.AdvanceFrame(DT);

			manager.Update(DT);

			sdlBackend.PushEvent(pad, "ButtonSouth", InputValue.FromButton(true));

			unityBackend.AdvanceFrame(DT);

			sdlBackend.AdvanceFrame(DT);

			manager.Update(DT);

			// Canceled (keyboard release) + Started (gamepad press).

			Assert.AreEqual(3, events.Count);

			Assert.AreEqual(EActionPhase.Canceled, events[1].Phase);

			Assert.AreEqual(EActionPhase.Started, events[2].Phase);

			unityBackend.Dispose();

			sdlBackend.Dispose();
		}
	}
}
