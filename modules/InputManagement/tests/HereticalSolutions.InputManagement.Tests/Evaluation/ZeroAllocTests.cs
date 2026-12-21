using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 4 performance gate: the steady-state evaluation loop must not
	/// allocate. Measured with
	/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> around repeated
	/// Update calls after warmup. Caveat (plan §14): editor/CI recording
	/// must be disabled; run in a release-ish configuration.
	/// </summary>
	public class ZeroAllocTests
	{
		private const float DT = 1f / 60f;

		[Test]
		public void SteadyState_Update_DoesNotAllocate()
		{
			var manager = new InputManager();

			var backend = new FakeInputBackend();

			backend.Initialize();

			var keyboard = backend.AddDevice(
				"kbd",
				"Keyboard",
				EDeviceClass.Keyboard,
				("KeyA", EInputValueKind.Button),
				("KeyB", EInputValueKind.Button),
				("AxisX", EInputValueKind.Float),
				("Stick", EInputValueKind.Vector2));

			manager.RegisterBackend(backend);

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

			profile.Actions.Add(new InputActionDTO("move", EInputValueKind.Vector2)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("Stick", EInputInteraction.Continuous)),
				},
			});

			profile.Actions.Add(new InputActionDTO("look", EInputValueKind.Float)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("AxisX", EInputInteraction.Continuous)),
				},
			});

			manager.LoadProfile(profile);

			manager.Subscribe(_ => { }); // a subscriber exercises dispatch

			// Warmup: compile, intern, first-frame lazy costs.

			for (int i = 0; i < 120; i++)
			{
				backend.PushEvent(
					keyboard,
					"AxisX",
					InputValue.FromFloat(0.5f));

				backend.PushEvent(
					keyboard,
					"Stick",
					InputValue.FromVector2(
						new System.Numerics.Vector2(0.3f, 0.4f)));

				backend.AdvanceFrame(DT);

				manager.Update(DT);
			}

			// Measure steady-state.

			long before = GC.GetAllocatedBytesForCurrentThread();

			const int FRAMES = 600;

			for (int i = 0; i < FRAMES; i++)
			{
				backend.PushEvent(
					keyboard,
					"AxisX",
					InputValue.FromFloat(0.5f));

				backend.PushEvent(
					keyboard,
					"Stick",
					InputValue.FromVector2(
						new System.Numerics.Vector2(0.3f, 0.4f)));

				backend.AdvanceFrame(DT);

				manager.Update(DT);
			}

			long after = GC.GetAllocatedBytesForCurrentThread();

			long allocated = after - before;

			TestContext.WriteLine(
				$"Allocated over {FRAMES} frames: {allocated} bytes");

			manager.Dispose();

			backend.Dispose();

			Assert.AreEqual(
				0L,
				allocated,
				$"Steady-state loop allocated {allocated} bytes over {FRAMES} frames");
		}
	}
}
