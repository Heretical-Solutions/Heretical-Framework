using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class MathExtensionsTests
	{
		[Test]
		public void Clamp_BelowMinimumReturnsMinimum()
		{
			Assert.AreEqual(10, ((int)5).Clamp(10, 20));
		}

		[Test]
		public void Clamp_AboveMaximumReturnsMaximum()
		{
			Assert.AreEqual(20, ((int)25).Clamp(10, 20));
		}

		[Test]
		public void Clamp_InRangeReturnsValue()
		{
			Assert.AreEqual(15, ((int)15).Clamp(10, 20));
		}

		[Test]
		public void Clamp_AtBoundariesReturnsBoundary()
		{
			Assert.AreEqual(10, ((int)10).Clamp(10, 20));
			Assert.AreEqual(20, ((int)20).Clamp(10, 20));
		}

		[Test]
		public void Clamp_NegativeValues()
		{
			Assert.AreEqual(-10, ((int)(-20)).Clamp(-10, 10));
			Assert.AreEqual(10, ((int)20).Clamp(-10, 10));
			Assert.AreEqual(-5, ((int)(-5)).Clamp(-10, 10));
		}

		[Test]
		public void Clamp_Float()
		{
			Assert.AreEqual(1.5f, ((float)0.5f).Clamp(1.5f, 2.5f));
			Assert.AreEqual(2.5f, ((float)3.5f).Clamp(1.5f, 2.5f));
			Assert.AreEqual(2.0f, ((float)2.0f).Clamp(1.5f, 2.5f));
		}

		[Test]
		public void Clamp_StringUsesComparableOrder()
		{
			Assert.AreEqual("b", "a".Clamp("b", "d"));
			Assert.AreEqual("d", "z".Clamp("b", "d"));
			Assert.AreEqual("c", "c".Clamp("b", "d"));
		}

		[Test]
		public void Clamp_InvertedRangePinsCurrentBehavior()
		{
			// Pinned source behavior: the minimum check runs first, so an
			// inverted range (min > max) returns the minimum for any value
			// below it, even when the value lies between max and min.
			Assert.AreEqual(10, ((int)5).Clamp(10, 1));
		}
	}
}