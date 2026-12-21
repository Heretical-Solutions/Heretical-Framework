using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 3 test matrix: Chord / Sequence — the cross-source interactions.
	/// Member snapshots are scripted directly (the set evaluator's per-member
	/// wiring is Stage 4; here the interaction semantics are pinned).
	/// </summary>
	public class CrossSourceInteractionTests
	{
		private InteractionState state;

		private InteractionParams p;

		[SetUp]
		public void SetUp()
		{
			state = default;

			state.Reset();

			p = InteractionParams.Default;

			p.SimultaneousWindow = 0.1f;

			p.SequenceTimeout = 2.0f;
		}

		// Chord

		[Test]
		public void Chord_AllWithinWindow_Fires()
		{
			var interaction = new ChordInteraction();

			var actuated = new[] { true, true };

			// A rose at 1.00, B at 1.05 — within the 0.1 window.

			var edges = new[] { 1.00, 1.05 };

			var r = interaction.Evaluate(
				ref state,
				actuated,
				edges,
				1.05,
				p);

			Assert.IsTrue(r.Active);

			Assert.IsTrue(r.Fired);
		}

		[Test]
		public void Chord_OutsideWindow_DoesNotFire()
		{
			var interaction = new ChordInteraction();

			var actuated = new[] { true, true };

			// A rose at 1.00, B at 1.30 — outside the window.

			var edges = new[] { 1.00, 1.30 };

			var r = interaction.Evaluate(
				ref state,
				actuated,
				edges,
				1.30,
				p);

			Assert.IsFalse(r.Active);
		}

		[Test]
		public void Chord_FiresOncePerChord()
		{
			var interaction = new ChordInteraction();

			var actuated = new[] { true, true };

			var edges = new[] { 1.00, 1.05 };

			interaction.Evaluate(ref state, actuated, edges, 1.05, p);

			// Still held: active but no refire.

			var r = interaction.Evaluate(ref state, actuated, edges, 1.06, p);

			Assert.IsTrue(r.Active);

			Assert.IsFalse(r.Fired);

			// One member released: chord broken, re-arms.

			var broken = new[] { true, false };

			interaction.Evaluate(ref state, broken, edges, 1.07, p);

			var edges2 = new[] { 1.08, 1.09 };

			var r2 = interaction.Evaluate(ref state, actuated, edges2, 1.09, p);

			Assert.IsTrue(r2.Fired);
		}

		// Sequence

		[Test]
		public void Sequence_OrderedPresses_Complete()
		{
			var interaction = new SequenceInteraction();

			// Members: 0 → 1 → 2.

			var none = new[] { false, false, false };

			var step0 = new[] { true, false, false };

			var step1 = new[] { false, true, false };

			var step2 = new[] { false, false, true };

			var r0 = interaction.Evaluate(ref state, step0, 3, 0.0, p);

			Assert.IsTrue(r0.Active);

			Assert.AreEqual(1f / 3f, r0.Progress, 1e-4f);

			var r1 = interaction.Evaluate(ref state, step1, 3, 0.3, p);

			Assert.AreEqual(2f / 3f, r1.Progress, 1e-4f);

			var r2 = interaction.Evaluate(ref state, step2, 3, 0.6, p);

			Assert.IsTrue(r2.Fired);

			// After completion the sequence resets.

			Assert.IsFalse(
				interaction.Evaluate(ref state, none, 3, 0.7, p).Active);
		}

		[Test]
		public void Sequence_WrongOrder_DoesNotAdvance()
		{
			var interaction = new SequenceInteraction();

			var step1First = new[] { false, true, false };

			// Pressing member 1 first: not the expected step 0, no progress.

			var r = interaction.Evaluate(ref state, step1First, 3, 0.0, p);

			Assert.IsFalse(r.Active);
		}

		[Test]
		public void Sequence_Timeout_Resets()
		{
			var interaction = new SequenceInteraction();

			var step0 = new[] { true, false };

			var step1 = new[] { false, true };

			interaction.Evaluate(ref state, step0, 2, 0.0, p);

			// Next step at 2.5 — beyond the 2.0 timeout: reset, no fire.

			var r = interaction.Evaluate(ref state, step1, 2, 2.5, p);

			Assert.IsFalse(r.Fired);

			Assert.IsFalse(r.Active);
		}

		[Test]
		public void Sequence_StrictStepWindow_Enforced()
		{
			var interaction = new SequenceInteraction();

			p.StrictSequenceTiming = true;

			p.SequenceStepWindow = 0.5f;

			var step0 = new[] { true, false };

			var step1 = new[] { false, true };

			interaction.Evaluate(ref state, step0, 2, 0.0, p);

			// Step 1 at 0.6 — beyond the 0.5 per-step window: reset.

			var r = interaction.Evaluate(ref state, step1, 2, 0.6, p);

			Assert.IsFalse(r.Fired);

			// A fresh in-window run still completes.

			interaction.Evaluate(ref state, step0, 2, 1.0, p);

			var r2 = interaction.Evaluate(ref state, step1, 2, 1.3, p);

			Assert.IsTrue(r2.Fired);
		}
	}
}
