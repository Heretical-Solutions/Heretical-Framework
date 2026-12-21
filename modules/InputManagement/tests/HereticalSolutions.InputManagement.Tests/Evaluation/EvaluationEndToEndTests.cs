using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 4 end-to-end: fake backend → profile DTO → compiled graph →
	/// expected ActionEvent sequence. Drives the full manager update loop.
	/// </summary>
	public class EvaluationEndToEndTests
	{
		private const float DT = 1f / 60f;

		private InputManager manager;

		private FakeInputBackend backend;

		private FakeInputDevice keyboard;

		private List<ActionEvent> events;

		[SetUp]
		public void SetUp()
		{
			manager = new InputManager();

			backend = new FakeInputBackend();

			backend.Initialize();

			keyboard = backend.AddDevice(
				"kbd",
				"Keyboard",
				EDeviceClass.Keyboard,
				("KeyW", EInputValueKind.Button),
				("KeyA", EInputValueKind.Button),
				("KeyB", EInputValueKind.Button),
				("Space", EInputValueKind.Button));

			manager.RegisterBackend(backend);

			events = new List<ActionEvent>();

			manager.Subscribe(e => events.Add(e));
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

		private void Press(string source)
		{
			backend.PushEvent(keyboard, source, InputValue.FromButton(true));
		}

		private void Release(string source)
		{
			backend.PushEvent(keyboard, source, InputValue.FromButton(false));
		}

		[Test]
		public void SimplePress_ProducesStartedThenCanceled()
		{
			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("jump", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("Space", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			int jump = manager.GetActionHandle("jump");

			Assert.GreaterOrEqual(jump, 0);

			Frame(); // idle

			Assert.IsEmpty(events);

			Press("Space");

			Frame();

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			Assert.IsTrue(events[0].Value.AsButton());

			Release("Space");

			Frame();

			Assert.AreEqual(2, events.Count);

			Assert.AreEqual(EActionPhase.Canceled, events[1].Phase);
		}

		[Test]
		public void PollingState_ReflectsValue()
		{
			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("move_x", EInputValueKind.Float)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("AxisX", EInputInteraction.Continuous)),
				},
			});

			// Re-register keyboard with an axis.

			backend.RemoveDevice(keyboard);

			keyboard = backend.AddDevice(
				"kbd",
				"Keyboard",
				EDeviceClass.Keyboard,
				("AxisX", EInputValueKind.Float));

			manager.LoadProfile(profile);

			int moveX = manager.GetActionHandle("move_x");

			Frame();

			Assert.IsFalse(manager.IsActionActive(moveX));

			backend.PushEvent(keyboard, "AxisX", InputValue.FromFloat(0.8f));

			Frame();

			Assert.IsTrue(manager.IsActionActive(moveX));

			Assert.AreEqual(0.8f, manager.GetActionValue(moveX).AsFloat(), 1e-4f);
		}

		[Test]
		public void MultipleSets_OR_AnySetFires()
		{
			var profile = new InputProfileDTO { ProfileId = "p" };

			// "fire" bound to Space OR KeyW (two separate sets).

			profile.Actions.Add(new InputActionDTO("fire", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("Space", EInputInteraction.Press)),
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyW", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			Press("KeyW");

			Frame();

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			Release("KeyW");

			Frame();

			Press("Space");

			Frame();

			// Canceled from KeyW, then Started from Space.

			Assert.AreEqual(3, events.Count);

			Assert.AreEqual(EActionPhase.Canceled, events[1].Phase);

			Assert.AreEqual(EActionPhase.Started, events[2].Phase);
		}
	}
}
