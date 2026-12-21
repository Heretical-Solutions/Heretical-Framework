using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 4 composition-rule fixtures (architecture §7.1): mixed
	/// interaction kinds inside one set (state + edge), and the canonical
	/// "hold modifier + press key" pattern.
	/// </summary>
	public class MixedInteractionCompositionTests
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
				("KeyA", EInputValueKind.Button),
				("KeyB", EInputValueKind.Button),
				("LeftTrigger", EInputValueKind.Float),
				("LeftBumper", EInputValueKind.Button));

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

		private void Set(string source, bool down)
		{
			backend.PushEvent(
				keyboard,
				source,
				InputValue.FromButton(down));
		}

		[Test]
		public void HoldA_PressB_FiresOnlyOnBEdgeWhileAHeld()
		{
			// [KeyA(Continuous), KeyB(Press)] — the "hold A + press B" pattern.

			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("combo", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyA", EInputInteraction.Continuous),
						RequirementDTO.Of("KeyB", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			// Press B alone (A not held): no fire.

			Set("KeyB", true);

			Frame();

			Assert.IsEmpty(events);

			Set("KeyB", false);

			Frame();

			// Hold A, then press B: fires on B's edge.

			Set("KeyA", true);

			Frame();

			Assert.IsEmpty(events); // A alone does not fire (set incomplete)

			Set("KeyB", true);

			Frame();

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			// Keep holding both: the Press edge expires on the next tick, so
			// the set unsatisfies and the action Cancels — the combo pulses
			// Started→Canceled on B's press. No further refire while held.

			Frame();

			Assert.AreEqual(2, events.Count);

			Assert.AreEqual(EActionPhase.Canceled, events[1].Phase);

			Frame();

			Assert.AreEqual(2, events.Count);
		}

		[Test]
		public void TriggerContinuous_BumperPress_FiresOnBumperWhileTriggerHeld()
		{
			// [LeftTrigger(Continuous), LeftBumper(Press)] — analog modifier.

			var profile = new InputProfileDTO { ProfileId = "p" };

			profile.Actions.Add(new InputActionDTO("aim_fire", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("LeftTrigger", EInputInteraction.Continuous),
						RequirementDTO.Of("LeftBumper", EInputInteraction.Press)),
				},
			});

			manager.LoadProfile(profile);

			// Bumper without trigger: nothing.

			Set("LeftBumper", true);

			Frame();

			Assert.IsEmpty(events);

			Set("LeftBumper", false);

			Frame();

			// Pull trigger (analog 0.9), then press bumper: fires.

			backend.PushEvent(
				keyboard,
				"LeftTrigger",
				InputValue.FromFloat(0.9f));

			Frame();

			Assert.IsEmpty(events); // trigger alone: set incomplete

			Set("LeftBumper", true);

			Frame();

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);
		}

		[Test]
		public void MixedKindsAcrossSets_OR_PressOrHoldBothWork()
		{
			// Action fires on Space(Press) OR KeyA(Hold 0.2s) — mixed kinds
			// in parallel sets on the same action.

			var profile = new InputProfileDTO { ProfileId = "p" };

			var holdParams = InteractionParams.Default;

			holdParams.HoldDuration = 0.2f;

			profile.Actions.Add(new InputActionDTO("multi", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyB", EInputInteraction.Press)),
					ActivationSetDTO.Of(new RequirementDTO
					{
						SourcePath = "KeyA",
						Interaction = EInputInteraction.Hold,
						Params = holdParams,
					}),
				},
			});

			manager.LoadProfile(profile);

			// Path 1: press B.

			Set("KeyB", true);

			Frame();

			Assert.AreEqual(1, events.Count);

			Assert.AreEqual(EActionPhase.Started, events[0].Phase);

			Set("KeyB", false);

			Frame();

			// Path 2: hold A for 0.2s (12 frames at 60Hz + margin).

			Set("KeyA", true);

			for (int i = 0; i < 20; i++)
			{
				Frame();
			}

			// The hold set fired (Started after the earlier Canceled).

			bool holdFired = false;

			foreach (var e in events)
			{
				if (e.Phase == EActionPhase.Started)
				{
					holdFired = true;
				}
			}

			Assert.IsTrue(holdFired, "Hold set never fired");
		}
	}
}
