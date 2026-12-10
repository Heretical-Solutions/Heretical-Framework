using System;

using HereticalSolutions.Math.Helpers;

using NUnit.Framework;

namespace HereticalSolutions.Math.Tests
{
	[TestFixture]
	public class MathHelpersTests
	{
		private const float EXPECTED_THRESHOLD = 0.0001f;

		[Test]
		public void Clamp_ValueBelowMin_ReturnsMin()
		{
			Assert.AreEqual(0f, (-1f).Clamp(0f, 1f));
			Assert.AreEqual(5, 3.Clamp(5, 10));
		}

		[Test]
		public void Clamp_ValueAboveMax_ReturnsMax()
		{
			Assert.AreEqual(1f, 2f.Clamp(0f, 1f));
			Assert.AreEqual(10, 42.Clamp(5, 10));
		}

		[Test]
		public void Clamp_ValueWithinBounds_ReturnsValue()
		{
			Assert.AreEqual(0.5f, 0.5f.Clamp(0f, 1f));
			Assert.AreEqual(7, 7.Clamp(5, 10));
		}

		[Test]
		public void Clamp_ValueEqualsMin_ReturnsValue()
		{
			Assert.AreEqual(0f, 0f.Clamp(0f, 1f));
			Assert.AreEqual(5, 5.Clamp(5, 10));
		}

		[Test]
		public void Clamp_ValueEqualsMax_ReturnsValue()
		{
			Assert.AreEqual(1f, 1f.Clamp(0f, 1f));
			Assert.AreEqual(10, 10.Clamp(5, 10));
		}

		[Test]
		public void Clamp_MinEqualsMax_ReturnsThatValue()
		{
			Assert.AreEqual(3f, 3f.Clamp(3f, 3f));
			Assert.AreEqual(3f, 0f.Clamp(3f, 3f));
			Assert.AreEqual(3f, 9f.Clamp(3f, 3f));
		}

		[Test]
		public void Clamp_IntComparable_ClampsByCompareTo()
		{
			Assert.AreEqual(-5, (-9).Clamp(-5, 5));
			Assert.AreEqual(5, 9.Clamp(-5, 5));
			Assert.AreEqual(0, 0.Clamp(-5, 5));
		}

		[Test]
		public void Clamp_StringComparable_ClampsByCompareTo()
		{
			Assert.AreEqual("b", "a".Clamp("b", "d"));
			Assert.AreEqual("d", "z".Clamp("b", "d"));
			Assert.AreEqual("c", "c".Clamp("b", "d"));
		}

		[Test]
		public void Thresholds_CarryTheSharedValue()
		{
			Assert.AreEqual(EXPECTED_THRESHOLD, MathHelpers.TimerDurationZeroThresholdSeconds);
			Assert.AreEqual(EXPECTED_THRESHOLD, MathHelpers.TimeUpdateMagnitudeThresholdSeconds);
		}

		private static bool DurationIsTreatedAsZero(float duration)
		{
			return duration < MathHelpers.TimerDurationZeroThresholdSeconds;
		}

		private static bool UpdateIsSkipped(float delta)
		{
			return System.Math.Abs(delta) < MathHelpers.TimeUpdateMagnitudeThresholdSeconds;
		}

		[Test]
		public void TimerDurationThreshold_JustBelow_TreatedAsZero()
		{
			Assert.IsTrue(DurationIsTreatedAsZero(0.00005f));
		}

		[Test]
		public void TimerDurationThreshold_ExactlyAtThreshold_NotZero()
		{
			Assert.IsFalse(DurationIsTreatedAsZero(MathHelpers.TimerDurationZeroThresholdSeconds));
		}

		[Test]
		public void TimerDurationThreshold_JustAbove_NotZero()
		{
			Assert.IsFalse(DurationIsTreatedAsZero(0.0002f));
		}

		[Test]
		public void TimerDurationThreshold_Negative_TreatedAsZero()
		{
			Assert.IsTrue(DurationIsTreatedAsZero(-0.5f));
		}

		[Test]
		public void TimeUpdateThreshold_BelowMagnitude_Skipped()
		{
			Assert.IsTrue(UpdateIsSkipped(0.00005f));
			Assert.IsTrue(UpdateIsSkipped(-0.00005f));
		}

		[Test]
		public void TimeUpdateThreshold_ExactlyAtMagnitude_NotSkipped()
		{
			Assert.IsFalse(UpdateIsSkipped(MathHelpers.TimeUpdateMagnitudeThresholdSeconds));
			Assert.IsFalse(UpdateIsSkipped(-MathHelpers.TimeUpdateMagnitudeThresholdSeconds));
		}

		[Test]
		public void TimeUpdateThreshold_AboveMagnitude_NotSkipped()
		{
			Assert.IsFalse(UpdateIsSkipped(0.0002f));
			Assert.IsFalse(UpdateIsSkipped(-0.0002f));
		}
	}
}
