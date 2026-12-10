using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// <see cref="ThresholdRebasePolicy"/>: threshold/cooldown triggers and
	/// snap-to-quantum rules.
	/// </summary>
	[TestFixture]
	public class RebasePolicyTests
	{
		[Test]
		public void Constructor_Defaults_AreSpecValues()
		{
			var policy = new ThresholdRebasePolicy();

			Assert.AreEqual(100f, policy.Threshold);
			Assert.AreEqual(0.5f, policy.Cooldown);
			Assert.AreEqual(1f, policy.SnapQuantum);
		}

		[Test]
		public void Constructor_NegativeThreshold_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ThresholdRebasePolicy(threshold: -1f));
		}

		[Test]
		public void Constructor_ZeroSnapQuantum_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ThresholdRebasePolicy(snapQuantum: 0f));
		}

		[Test]
		public void ShouldRebase_PivotBeyondThreshold_AfterCooldown_IsTrue()
		{
			var policy = new ThresholdRebasePolicy();

			Assert.IsTrue(
				policy.ShouldRebase(
					new Vector3(0f, 0f, 101f),
					float.PositiveInfinity));
		}

		[Test]
		public void ShouldRebase_PivotBelowThreshold_IsFalse()
		{
			var policy = new ThresholdRebasePolicy();

			Assert.IsFalse(
				policy.ShouldRebase(
					new Vector3(0f, 0f, 99f),
					float.PositiveInfinity));
		}

		[Test]
		public void ShouldRebase_PivotExactlyAtThreshold_IsFalse()
		{
			var policy = new ThresholdRebasePolicy();

			// Strictly-greater comparison: exactly at threshold holds.
			Assert.IsFalse(
				policy.ShouldRebase(
					new Vector3(0f, 0f, 100f),
					float.PositiveInfinity));
		}

		[Test]
		public void ShouldRebase_WithinCooldown_IsFalse()
		{
			var policy = new ThresholdRebasePolicy(cooldown: 2f);

			Assert.IsFalse(
				policy.ShouldRebase(new Vector3(0f, 0f, 500f), 1.9f));
		}

		[Test]
		public void ShouldRebase_AfterCooldown_IsTrue()
		{
			var policy = new ThresholdRebasePolicy(cooldown: 2f);

			Assert.IsTrue(
				policy.ShouldRebase(new Vector3(0f, 0f, 500f), 2f));
		}

		[Test]
		public void ComputeNewOffset_SnapsPivotGlobalToQuantum()
		{
			var policy = new ThresholdRebasePolicy();

			// Pivot global = (0, 0, 150.4) → snaps to (0, 0, 150).
			Vector3 newOffset = policy.ComputeNewOffset(
				Vector3.Zero,
				new Vector3(0f, 0f, 150.4f));

			Assert.AreEqual(new Vector3(0f, 0f, 150f), newOffset);
		}

		[Test]
		public void ComputeNewOffset_AccountsForCurrentOffset()
		{
			var policy = new ThresholdRebasePolicy();

			// Pivot global = 5000 + 149.6 = 5150.6 → snaps to 5151.
			Vector3 newOffset = policy.ComputeNewOffset(
				new Vector3(0f, 0f, 5000f),
				new Vector3(0f, 0f, 150.6f));

			Assert.AreEqual(new Vector3(0f, 0f, 5151f), newOffset);
		}

		[Test]
		public void ComputeNewOffset_RespectsCustomQuantum()
		{
			var policy = new ThresholdRebasePolicy(snapQuantum: 5f);

			Vector3 newOffset = policy.ComputeNewOffset(
				Vector3.Zero,
				new Vector3(12.4f, -7.6f, 101f));

			Assert.AreEqual(new Vector3(10f, -10f, 100f), newOffset);
		}

		[Test]
		public void ComputeNewOffset_SnapsHalvesToEven()
		{
			var policy = new ThresholdRebasePolicy(snapQuantum: 1f);

			Vector3 newOffset = policy.ComputeNewOffset(
				Vector3.Zero,
				new Vector3(2.5f, 7.5f, 0f));

			// MathF.Round rounds halves to even: 2.5 → 2, 7.5 → 8.
			Assert.AreEqual(new Vector3(2f, 8f, 0f), newOffset);
		}
	}
}
