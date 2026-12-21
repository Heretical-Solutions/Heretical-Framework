using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Multi-device class-scoped bindings: a "gamepad:…" path must answer
	/// ANY connected gamepad, not just the first one enumerated. Regression
	/// test for the Xbox-ignored-when-DualShock-present bug.
	/// </summary>
	public class MultiDeviceBindingTests
	{
		private const float DT = 1f / 60f;

		private InputManager manager;

		private FakeInputBackend backend;

		private FakeInputDevice padA;

		private FakeInputDevice padB;

		private List<ActionEvent> events;

		[SetUp]
		public void SetUp()
		{
			manager = new InputManager();

			backend = new FakeInputBackend();

			backend.Initialize();

			// Two gamepads of the same class.

			padA = backend.AddDevice(
				"pad-a",
				"DualShock",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button),
				("LeftStick", EInputValueKind.Vector2));

			padB = backend.AddDevice(
				"pad-b",
				"Xbox",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button),
				("LeftStick", EInputValueKind.Vector2));

			manager.RegisterBackend(backend);

			events = new List<ActionEvent>();

			manager.Subscribe(e => events.Add(e));

			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("jump", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("gamepad:ButtonSouth", EInputInteraction.Press)),
				},
			});

			profile.Actions.Add(new InputActionDTO("move", EInputValueKind.Vector2)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("gamepad:LeftStick", EInputInteraction.Continuous)),
				},
			});

			manager.LoadProfile(profile);
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();

			backend.Dispose();
		}

		private void Frame()
		{
			backend.AdvanceFrame(DT);

			manager.Update(DT);
		}

		[Test]
		public void ClassScopedButton_AnswersSecondGamepad()
		{
			// Press on the SECOND gamepad (Xbox) — must fire even though the
			// DualShock enumerated first.

			backend.PushEvent(padB, "ButtonSouth", InputValue.FromButton(true));

			Frame();

			Assert.IsNotEmpty(events);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			// The event should report the Xbox device as the driver.

			Assert.AreEqual(padB.Handle, events[0].DeviceHandle);
		}

		[Test]
		public void ClassScopedStick_SumsAllGamepads()
		{
			int move = manager.GetActionHandle("move");

			// Push the Xbox stick (second device) on X.

			backend.PushEvent(
				padB,
				"LeftStick",
				InputValue.FromVector2(new System.Numerics.Vector2(0.5f, 0f)));

			Frame();

			var value = manager.GetActionValue(move);

			Assert.AreEqual(0.5f, value.AsVector2().X, 1e-4f);

			// Now push the DualShock stick on Y too — they SUM.

			backend.PushEvent(
				padA,
				"LeftStick",
				InputValue.FromVector2(new System.Numerics.Vector2(0f, 0.5f)));

			Frame();

			value = manager.GetActionValue(move);

			Assert.AreEqual(0.5f, value.AsVector2().X, 1e-4f);

			Assert.AreEqual(0.5f, value.AsVector2().Y, 1e-4f);
		}
	}
}
