using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 3 test matrix: Press / Release / Continuous interactions.
	/// Each test drives the interaction struct directly with a scripted
	/// value timeline — no backend, no Unity.
	/// </summary>
	public class EdgeInteractionTests
	{
		private InteractionState state;

		private InteractionParams p;

		[SetUp]
		public void SetUp()
		{
			state = default;

			state.Reset();

			p = InteractionParams.Default;
		}

		// Press

		[Test]
		public void Press_FiresOnRisingEdge_OnlyOnce()
		{
			var interaction = new PressInteraction();

			var released = InputValue.FromButton(false);

			var pressed = InputValue.FromButton(true);

			// Idle tick: inactive.

			Assert.IsFalse(
				interaction.Evaluate(ref state, released, 0.0, p).Active);

			// Rising edge: fires.

			var r = interaction.Evaluate(ref state, pressed, 0.016, p);

			Assert.IsTrue(r.Active);

			Assert.IsTrue(r.Fired);

			// Held: no refire.

			Assert.IsFalse(
				interaction.Evaluate(ref state, pressed, 0.032, p).Active);

			Assert.IsFalse(
				interaction.Evaluate(ref state, pressed, 0.048, p).Active);
		}

		[Test]
		public void Press_ReleaseRearms()
		{
			var interaction = new PressInteraction();

			var released = InputValue.FromButton(false);

			var pressed = InputValue.FromButton(true);

			interaction.Evaluate(ref state, pressed, 0.0, p);

			interaction.Evaluate(ref state, released, 0.016, p);

			var r = interaction.Evaluate(ref state, pressed, 0.032, p);

			Assert.IsTrue(r.Fired);
		}

		[Test]
		public void Press_AxisCrossingThresholdCountsAsEdge()
		{
			var interaction = new PressInteraction();

			var below = InputValue.FromFloat(0.2f);

			var above = InputValue.FromFloat(0.9f);

			interaction.Evaluate(ref state, below, 0.0, p);

			var r = interaction.Evaluate(ref state, above, 0.016, p);

			Assert.IsTrue(r.Fired);
		}

		// Release

		[Test]
		public void Release_FiresOnFallingEdge_OnlyAfterPress()
		{
			var interaction = new ReleaseInteraction();

			var released = InputValue.FromButton(false);

			var pressed = InputValue.FromButton(true);

			// No prior press: no fire.

			Assert.IsFalse(
				interaction.Evaluate(ref state, released, 0.0, p).Active);

			// Press, then release: fires on the falling edge.

			interaction.Evaluate(ref state, pressed, 0.016, p);

			var r = interaction.Evaluate(ref state, released, 0.032, p);

			Assert.IsTrue(r.Active);

			Assert.IsTrue(r.Fired);

			// Staying released: no refire.

			Assert.IsFalse(
				interaction.Evaluate(ref state, released, 0.048, p).Active);
		}

		// Continuous

		[Test]
		public void Continuous_ActiveEveryTickWhileActuated()
		{
			var interaction = new ContinuousInteraction();

			var below = InputValue.FromFloat(0.1f);

			var above = InputValue.FromFloat(0.8f);

			// Below threshold: inactive.

			Assert.IsFalse(
				interaction.Evaluate(ref state, below, 0.0, p).Active);

			// Above: active, fired on the rising edge only.

			var first = interaction.Evaluate(ref state, above, 0.016, p);

			Assert.IsTrue(first.Active);

			Assert.IsTrue(first.Fired);

			var second = interaction.Evaluate(ref state, above, 0.032, p);

			Assert.IsTrue(second.Active);

			Assert.IsFalse(second.Fired);

			// Drop below: inactive.

			Assert.IsFalse(
				interaction.Evaluate(ref state, below, 0.048, p).Active);
		}
	}
}
