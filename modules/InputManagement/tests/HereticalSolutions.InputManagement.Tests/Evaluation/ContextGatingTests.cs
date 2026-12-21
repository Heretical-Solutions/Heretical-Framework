using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 5: context gating — priority, enable/disable lists, reset on
	/// disable, and binding-driven contexts.
	/// </summary>
	public class ContextGatingTests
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
				("Space", EInputValueKind.Button),
				("KeyF", EInputValueKind.Button),
				("Tab", EInputValueKind.Button));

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

		private InputProfileDTO BuildProfileWithMenuContext()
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

			profile.Actions.Add(new InputActionDTO("fire", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyF", EInputInteraction.Press)),
				},
			});

			// Menu context disables gameplay actions.

			profile.Contexts.Add(new InputContextDTO
			{
				ContextId = "menu",
				DisplayName = "Menu",
				Priority = 100,
				DisabledActions = { "jump", "fire" },
			});

			return profile;
		}

		[Test]
		public void DisabledContext_BlocksAction()
		{
			manager.LoadProfile(BuildProfileWithMenuContext());

			int jump = manager.GetActionHandle("jump");

			// Jump works normally.

			Set("Space", true);

			Frame();

			Assert.AreEqual(1, events.Count);

			Set("Space", false);

			Frame();

			events.Clear();

			// Push menu context: jump is now disabled.

			manager.PushContext("menu");

			Set("Space", true);

			Frame();

			Assert.IsEmpty(events);

			Assert.IsFalse(manager.IsActionActive(jump));

			// Pop context: jump works again.

			manager.RemoveContext("menu");

			Set("Space", false);

			Frame();

			Set("Space", true);

			Frame();

			Assert.AreEqual(1, events.Count);
		}

		[Test]
		public void Disable_ResetsActiveState_NoStaleHold()
		{
			manager.LoadProfile(BuildProfileWithMenuContext());

			int jump = manager.GetActionHandle("jump");

			// Hold jump (Continuous would stay active; use Press and check
			// the action goes inactive after gating).

			Set("Space", true);

			Frame();

			Assert.AreEqual(1, events.Count);

			// Gate mid-press: state resets, Canceled not required but no
			// further activity.

			manager.PushContext("menu");

			Frame();

			Assert.IsFalse(manager.IsActionActive(jump));
		}

		[Test]
		public void EnableList_RestrictsToListedActions()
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

			profile.Actions.Add(new InputActionDTO("fire", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyF", EInputInteraction.Press)),
				},
			});

			// A context that enables ONLY "fire" — jump becomes disabled.

			profile.Contexts.Add(new InputContextDTO
			{
				ContextId = "aim",
				Priority = 10,
				EnabledActions = { "fire" },
			});

			manager.LoadProfile(profile);

			manager.PushContext("aim");

			// Jump is not in the enable list → disabled.

			Set("Space", true);

			Frame();

			Assert.IsEmpty(events);

			// Fire is enabled.

			Set("KeyF", true);

			Frame();

			Assert.AreEqual(1, events.Count);
		}

		[Test]
		public void BindingDrivenContext_ActivatesOnAction()
		{
			var profile = new InputProfileDTO { ProfileId = "p" };

			// "aim_toggle" action drives the "aim" context. Continuous so the
			// context stays active while Tab is held (hold-to-aim).

			profile.Actions.Add(new InputActionDTO("aim_toggle", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("Tab", EInputInteraction.Continuous)),
				},
			});

			profile.Actions.Add(new InputActionDTO("aim_fire", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyF", EInputInteraction.Press)),
				},
			});

			profile.Contexts.Add(new InputContextDTO
			{
				ContextId = "aim",
				Priority = 10,
				EnabledActions = { "aim_fire" },
				ActivationActionId = "aim_toggle",
			});

			manager.LoadProfile(profile);

			// aim_fire gated off initially (aim context not yet active, but
			// no enable-list active either → enabled). Push aim via toggle.

			Set("Tab", true);

			Frame();

			Assert.IsTrue(manager.Contexts.Contains("aim"));

			Set("Tab", false);

			Frame();

			// Releasing the toggle cancels the action → removes the context.

			Assert.IsFalse(manager.Contexts.Contains("aim"));
		}
	}
}
