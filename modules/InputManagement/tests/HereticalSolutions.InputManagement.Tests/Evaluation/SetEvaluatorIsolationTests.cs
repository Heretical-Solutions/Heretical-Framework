using NUnit.Framework;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Isolates the set-evaluator composition rule without the manager.
	/// </summary>
	public class SetEvaluatorIsolationTests
	{
		[Test]
		public void ComboSet_AlonContinuous_DoesNotSatisfy()
		{
			// Build [A(Continuous), B(Press)] manually.

			var registry = new DeviceRegistry();

			var device = new FakeInputDevice(
				"kbd",
				"Keyboard",
				EDeviceClass.Keyboard);

			device.RegisterSource("KeyA", EInputValueKind.Button);

			device.RegisterSource("KeyB", EInputValueKind.Button);

			device.SetConnectionState(EInputDeviceConnectionState.Connected);

			registry.Register(device);

			var dto = new InputActionDTO("combo", EInputValueKind.Button)
			{
				Sets =
				{
					ActivationSetDTO.Of(
						RequirementDTO.Of("KeyA", EInputInteraction.Continuous),
						RequirementDTO.Of("KeyB", EInputInteraction.Press)),
				},
			};

			var action = BindingGraphCompiler.CompileAction(dto, 0);

			action.Resolve(registry);

			// Tick 1: press A only.

			device.WriteSource(
				device.GetSourceHandle("KeyA"),
				InputValue.FromButton(true));

			var phase = ActionEvaluator.Evaluate(action, 0.0, 0.016f);

			TestContext.WriteLine(
				$"Tick A-only: phase={phase} isActive={action.Snapshot().IsActive}");

			Assert.IsFalse(
				action.Snapshot().IsActive,
				"Action active on A(Continuous) alone — B(Press) not fired");

			Assert.IsNull(phase);

			// Tick 2: now press B while A held.

			device.SwapSourceStates();

			device.WriteSource(
				device.GetSourceHandle("KeyA"),
				InputValue.FromButton(true));

			device.WriteSource(
				device.GetSourceHandle("KeyB"),
				InputValue.FromButton(true));

			var phase2 = ActionEvaluator.Evaluate(action, 0.016, 0.016f);

			TestContext.WriteLine(
				$"Tick A+B: phase={phase2} isActive={action.Snapshot().IsActive}");

			Assert.IsTrue(action.Snapshot().IsActive);

			Assert.AreEqual(EActionPhase.Started, phase2);
		}
	}
}
