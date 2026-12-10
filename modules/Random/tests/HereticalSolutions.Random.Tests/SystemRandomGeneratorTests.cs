using HereticalSolutions.RandomGeneration.Factories;

using NUnit.Framework;

namespace HereticalSolutions.RandomGeneration.Tests
{
	[TestFixture]
	public class SystemRandomGeneratorTests
	{
		[Test]
		public void Random_DegenerateRange_ReturnsBoundary()
		{
			var generator = new SystemRandomGenerator();

			Assert.AreEqual(42.5f, generator.Random(42.5f, 42.5f));
		}

		[Test]
		public void Random_PositiveRange_StaysWithinBounds()
		{
			var generator = new SystemRandomGenerator();

			for (int index = 0; index < 100; index++)
			{
				float value = generator.Random(2f, 5f);
				Assert.GreaterOrEqual(value, 2f);
				Assert.LessOrEqual(value, 5f);
			}
		}

		[Test]
		public void Random_NegativeAndCrossZeroRanges_StayWithinBounds()
		{
			var generator = new SystemRandomGenerator();

			for (int index = 0; index < 100; index++)
			{
				float negative = generator.Random(-5f, -2f);
				float crossZero = generator.Random(-1f, 1f);
				Assert.GreaterOrEqual(negative, -5f);
				Assert.LessOrEqual(negative, -2f);
				Assert.GreaterOrEqual(crossZero, -1f);
				Assert.LessOrEqual(crossZero, 1f);
			}
		}

		[Test]
		public void Random_ExtremeRange_ProducesFiniteValue()
		{
			var generator = new SystemRandomGenerator();

			float value = generator.Random(float.MinValue, float.MaxValue);

			Assert.IsFalse(float.IsNaN(value));
			Assert.IsFalse(float.IsInfinity(value));
		}

		[Test]
		public void Factory_BuildsUsableIndependentGenerators()
		{
			var first = RandomFactory.BuildSystemRandomGenerator();
			var second = RandomFactory.BuildSystemRandomGenerator();

			Assert.IsNotNull(first);
			Assert.IsNotNull(second);
			Assert.AreNotSame(first, second);
			Assert.IsInstanceOf<IRandomGenerator>(first);
			Assert.AreEqual(1f, first.Random(1f, 1f));
			Assert.AreEqual(2f, second.Random(2f, 2f));
		}
	}
}
