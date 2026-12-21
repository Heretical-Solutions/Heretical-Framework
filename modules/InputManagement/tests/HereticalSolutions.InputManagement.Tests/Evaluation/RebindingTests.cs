using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 7: the rebinding listen operation — capture, class filter,
	/// rising-edge-only, timeout, cancel.
	/// </summary>
	public class RebindingTests
	{
		private const float DT = 1f / 60f;

		private InputManager manager;

		private FakeInputBackend backend;

		private FakeInputDevice keyboard;

		private FakeInputDevice gamepad;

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
				("Space", EInputValueKind.Button));

			gamepad = backend.AddDevice(
				"pad-0",
				"Gamepad",
				EDeviceClass.Gamepad,
				("ButtonSouth", EInputValueKind.Button));

			manager.RegisterBackend(backend);

			// A minimal profile so the manager has actions.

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
		public void Rebind_CapturesKeyboardKey()
		{
			var op = manager.StartRebinding(
				EDeviceClass.All,
				0f);

			Frame(); // one idle frame so prior state settles

			backend.PushEvent(
				keyboard,
				"Space",
				InputValue.FromButton(true));

			Frame();

			Assert.IsTrue(op.HasResult);

			Assert.AreEqual("Space", op.CapturedSourcePath);
		}

		[Test]
		public void Rebind_GamepadPath_IsClassScoped()
		{
			var op = manager.StartRebinding(
				EDeviceClass.All,
				0f);

			Frame();

			backend.PushEvent(
				gamepad,
				"ButtonSouth",
				InputValue.FromButton(true));

			Frame();

			Assert.IsTrue(op.HasResult);

			Assert.AreEqual(
				"gamepad:ButtonSouth",
				op.CapturedSourcePath);
		}

		[Test]
		public void Rebind_ClassFilter_IgnoresOtherDevices()
		{
			// Only listen to gamepads.

			var op = manager.StartRebinding(
				EDeviceClass.Gamepad,
				0f);

			Frame();

			// Press a keyboard key — must be ignored.

			backend.PushEvent(
				keyboard,
				"Space",
				InputValue.FromButton(true));

			Frame();

			Assert.IsFalse(op.HasResult);

			Assert.IsTrue(op.IsActive);

			// Now a gamepad button — captured.

			backend.PushEvent(
				gamepad,
				"ButtonSouth",
				InputValue.FromButton(true));

			Frame();

			Assert.IsTrue(op.HasResult);
		}

		[Test]
		public void Rebind_IgnoresAlreadyHeldSources()
		{
			// Hold a key BEFORE starting the operation (simulates the confirm
			// key that opened the remap dialog).

			backend.PushEvent(
				keyboard,
				"Space",
				InputValue.FromButton(true));

			Frame(); // the key is now held (current + previous both true next frame)

			var op = manager.StartRebinding(
				EDeviceClass.All,
				0f);

			Frame();

			// The held key must NOT be captured (no rising edge).

			Assert.IsFalse(op.HasResult);
		}

		[Test]
		public void Rebind_Timeout_Cancels()
		{
			bool canceled = false;

			var op = manager.StartRebinding(
				EDeviceClass.All,
				0.1f);

			op.Canceled += _ => canceled = true;

			// Run ~0.2s of frames with no input.

			for (int i = 0; i < 15; i++)
			{
				Frame();
			}

			Assert.IsTrue(canceled);

			Assert.IsFalse(op.IsActive);

			Assert.IsFalse(op.HasResult);
		}

		[Test]
		public void Rebind_ManualCancel()
		{
			bool canceled = false;

			var op = manager.StartRebinding(
				EDeviceClass.All,
				0f);

			op.Canceled += _ => canceled = true;

			op.Cancel();

			Assert.IsTrue(canceled);

			Assert.IsFalse(op.IsActive);
		}
	}
}
