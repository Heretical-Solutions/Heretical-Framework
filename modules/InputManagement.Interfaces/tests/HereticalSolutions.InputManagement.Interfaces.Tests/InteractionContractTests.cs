using HereticalSolutions.InputManagement;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the interaction value types: the default
	/// <see cref="InteractionParams"/> surface the evaluator consumes, the
	/// <see cref="InteractionState"/> pooled-memory reset contract, the
	/// <see cref="InteractionResult"/> static states, and the
	/// <see cref="ActionState"/> inactive default.
	/// </summary>
	[TestFixture]
	public sealed class InteractionContractTests
	{
		[Test]
		public void DefaultParamsPinTheDocumentedTunables()
		{
			InteractionParams parameters = InteractionParams.Default;

			Assert.That(
				parameters.Threshold,
				Is.EqualTo(InputValue.DEFAULT_ACTUATION_THRESHOLD));

			Assert.That(parameters.HoldDuration, Is.EqualTo(0.5f));
			Assert.That(parameters.CancelOnRelease, Is.True);
			Assert.That(parameters.RepeatRate, Is.EqualTo(0f));
			Assert.That(parameters.TapMaxDuration, Is.EqualTo(0.2f));
			Assert.That(parameters.DoubleTapWindow, Is.EqualTo(0.3f));
			Assert.That(parameters.SimultaneousWindow, Is.EqualTo(0.1f));
			Assert.That(parameters.SequenceTimeout, Is.EqualTo(2.0f));
			Assert.That(parameters.StrictSequenceTiming, Is.False);
			Assert.That(parameters.SequenceStepWindow, Is.EqualTo(0.5f));
		}

		[Test]
		public void InteractionStateResetClearsAllPooledMemory()
		{
			InteractionState state = new InteractionState
			{
				LastEdgeTime = 1.5,
				StartTime = 0.5,
				TapCount = 2,
				Step = 3,
				WasActuated = true,
				HasFired = true,
				LastRepeatTime = 2.5,
			};

			state.Reset();

			Assert.That(state.LastEdgeTime, Is.EqualTo(0d));
			Assert.That(state.StartTime, Is.EqualTo(0d));
			Assert.That(state.TapCount, Is.EqualTo(0));
			Assert.That(state.Step, Is.EqualTo(0));
			Assert.That(state.WasActuated, Is.False);
			Assert.That(state.HasFired, Is.False);
			Assert.That(state.LastRepeatTime, Is.EqualTo(0d));
		}

		[Test]
		public void InteractionResultStaticStatesMatchTheirContract()
		{
			InteractionResult inactive = InteractionResult.Inactive;

			Assert.That(inactive.Active, Is.False);
			Assert.That(inactive.Fired, Is.False);
			Assert.That(inactive.Progress, Is.EqualTo(0f));

			InteractionResult active = InteractionResult.ActiveState;

			Assert.That(active.Active, Is.True);
			Assert.That(active.Fired, Is.False);
			Assert.That(active.Progress, Is.EqualTo(0f));

			InteractionResult fired = InteractionResult.FiredNow;

			Assert.That(fired.Active, Is.True);
			Assert.That(fired.Fired, Is.True);
			Assert.That(fired.Progress, Is.EqualTo(1f));
		}

		[Test]
		public void ActionStateInactiveIsDefault()
		{
			ActionState state = ActionState.Inactive;

			Assert.That(state.IsActive, Is.False);
			Assert.That(state.StartedThisTick, Is.False);
			Assert.That(state.CanceledThisTick, Is.False);
			Assert.That(state.Value.Kind, Is.EqualTo(EInputValueKind.None));
			Assert.That(state.ActiveDuration, Is.EqualTo(0f));
			Assert.That(state.Progress, Is.EqualTo(0f));
			Assert.That(state.DeviceHandle, Is.EqualTo(0));
		}
	}
}