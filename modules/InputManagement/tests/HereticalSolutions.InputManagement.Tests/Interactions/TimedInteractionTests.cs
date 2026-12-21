using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 3 test matrix: Hold / Tap / DoubleTap — the timed interactions.
	/// Timelines are scripted in seconds against the interaction structs.
	/// </summary>
	public class TimedInteractionTests
	{
		private InteractionState state;

		private InteractionParams p;

		[SetUp]
		public void SetUp()
		{
			state = default;

			state.Reset();

			p = InteractionParams.Default;

			p.HoldDuration = 0.5f;

			p.TapMaxDuration = 0.2f;

			p.DoubleTapWindow = 0.3f;
		}

		// Hold

		[Test]
		public void Hold_FiresExactlyAtDuration()
		{
			var interaction = new HoldInteraction();

			var pressed = InputValue.FromButton(true);

			// Press at t=0.

			var r0 = interaction.Evaluate(ref state, pressed, 0.0, p);

			Assert.IsTrue(r0.Active);

			Assert.IsFalse(r0.Fired);

			Assert.AreEqual(0f, r0.Progress, 1e-4f);

			// Mid-hold: active, progressing, not fired.

			var r1 = interaction.Evaluate(ref state, pressed, 0.25, p);

			Assert.IsTrue(r1.Active);

			Assert.IsFalse(r1.Fired);

			Assert.AreEqual(0.5f, r1.Progress, 1e-3f);

			// At duration: fires, progress 1.

			var r2 = interaction.Evaluate(ref state, pressed, 0.5, p);

			Assert.IsTrue(r2.Active);

			Assert.IsTrue(r2.Fired);

			Assert.AreEqual(1f, r2.Progress, 1e-4f);

			// After: still active, no refire (RepeatRate = 0).

			var r3 = interaction.Evaluate(ref state, pressed, 0.6, p);

			Assert.IsTrue(r3.Active);

			Assert.IsFalse(r3.Fired);
		}

		[Test]
		public void Hold_ReleaseBeforeDuration_CancelsSilently()
		{
			var interaction = new HoldInteraction();

			p.CancelOnRelease = true;

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			interaction.Evaluate(ref state, pressed, 0.0, p);

			interaction.Evaluate(ref state, pressed, 0.2, p);

			// Release before 0.5s: no fire, state reset.

			var r = interaction.Evaluate(ref state, released, 0.25, p);

			Assert.IsFalse(r.Active);

			Assert.IsFalse(r.Fired);

			// A fresh press starts from zero progress.

			var r2 = interaction.Evaluate(ref state, pressed, 0.3, p);

			Assert.IsTrue(r2.Active);

			Assert.AreEqual(0f, r2.Progress, 1e-4f);
		}

		[Test]
		public void Hold_RepeatRate_RefiresAtInterval()
		{
			var interaction = new HoldInteraction();

			p.RepeatRate = 10f; // every 0.1s after completion

			var pressed = InputValue.FromButton(true);

			interaction.Evaluate(ref state, pressed, 0.0, p);

			// Complete at 0.5.

			var fired = interaction.Evaluate(ref state, pressed, 0.5, p);

			Assert.IsTrue(fired.Fired);

			// 0.55: within the 0.1 interval, no refire.

			Assert.IsFalse(
				interaction.Evaluate(ref state, pressed, 0.55, p).Fired);

			// 0.61: interval elapsed, refire.

			Assert.IsTrue(
				interaction.Evaluate(ref state, pressed, 0.61, p).Fired);
		}

		// Tap

		[Test]
		public void Tap_FiresOnQuickRelease()
		{
			var interaction = new TapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			interaction.Evaluate(ref state, pressed, 0.0, p);

			var r = interaction.Evaluate(ref state, released, 0.15, p);

			Assert.IsTrue(r.Active);

			Assert.IsTrue(r.Fired);
		}

		[Test]
		public void Tap_SlowPressDoesNotFire()
		{
			var interaction = new TapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			interaction.Evaluate(ref state, pressed, 0.0, p);

			var r = interaction.Evaluate(ref state, released, 0.25, p);

			Assert.IsFalse(r.Active);
		}

		// DoubleTap

		[Test]
		public void DoubleTap_TwoQuickTapsFire()
		{
			var interaction = new DoubleTapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			// First tap: press 0.00, release 0.10.

			interaction.Evaluate(ref state, pressed, 0.00, p);

			Assert.IsFalse(
				interaction.Evaluate(ref state, released, 0.10, p).Fired);

			// Second tap: press 0.20, release 0.30 — gap 0.10 <= 0.3.

			interaction.Evaluate(ref state, pressed, 0.20, p);

			var r = interaction.Evaluate(ref state, released, 0.30, p);

			Assert.IsTrue(r.Fired);
		}

		[Test]
		public void DoubleTap_GapTooWide_DoesNotFire()
		{
			var interaction = new DoubleTapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			interaction.Evaluate(ref state, pressed, 0.00, p);

			interaction.Evaluate(ref state, released, 0.10, p);

			// Second tap ends 0.50 after the first — gap > 0.3 window.

			interaction.Evaluate(ref state, pressed, 0.45, p);

			var r = interaction.Evaluate(ref state, released, 0.55, p);

			Assert.IsFalse(r.Fired);
		}

		[Test]
		public void DoubleTap_SlowTap_BreaksPair()
		{
			var interaction = new DoubleTapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			// First tap valid.

			interaction.Evaluate(ref state, pressed, 0.00, p);

			interaction.Evaluate(ref state, released, 0.10, p);

			// Second "tap" held 0.25 > TapMaxDuration — invalid.

			interaction.Evaluate(ref state, pressed, 0.20, p);

			var r = interaction.Evaluate(ref state, released, 0.45, p);

			Assert.IsFalse(r.Fired);
		}

		[Test]
		public void DoubleTap_ThirdTap_DoesNotDoubleFire()
		{
			var interaction = new DoubleTapInteraction();

			var pressed = InputValue.FromButton(true);

			var released = InputValue.FromButton(false);

			// Pair 1: fires.

			interaction.Evaluate(ref state, pressed, 0.00, p);

			interaction.Evaluate(ref state, released, 0.10, p);

			interaction.Evaluate(ref state, pressed, 0.20, p);

			Assert.IsTrue(
				interaction.Evaluate(ref state, released, 0.30, p).Fired);

			// Immediate third tap: starts a NEW pair, must not fire.

			interaction.Evaluate(ref state, pressed, 0.40, p);

			var r = interaction.Evaluate(ref state, released, 0.50, p);

			Assert.IsFalse(r.Fired);
		}
	}
}
