using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class MinMaxCurveEvaluatorTests
	{
		[Test]
		public void Constant_ReturnsConstantRegardlessOfRandom()
		{
			var c = MinMaxCurve.FromConstant(2.5f);
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 0f), Is.EqualTo(2.5f).Within(1e-4f));
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 0.999f), Is.EqualTo(2.5f).Within(1e-4f));
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0.7f, 0.5f), Is.EqualTo(2.5f).Within(1e-4f));
		}

		[Test]
		public void RandomBetweenConstants_InterpolatesByRandom()
		{
			var c = MinMaxCurve.FromConstants(10f, 20f);
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 0f), Is.EqualTo(10f).Within(1e-3f));
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 1f), Is.EqualTo(20f).Within(1e-3f));
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 0.5f), Is.EqualTo(15f).Within(1e-3f));
		}

		[Test]
		public void Curve_MultipliesCurveValueByScale()
		{
			var c = MinMaxCurve.FromCurve(FloatCurve.LinearOneToZero(), scale: 5f);
			FloatCurveEvaluator.SortKeys(c.CurveMin);
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 0f, 0f), Is.EqualTo(5f).Within(1e-2f));
			Assert.That(MinMaxCurveEvaluator.Evaluate(c, 1f, 0f), Is.EqualTo(0f).Within(1e-2f));
		}
	}

	[TestFixture]
	public class MinMaxGradientEvaluatorTests
	{
		[Test]
		public void Color_ReturnsConstantColor()
		{
			var g = MinMaxGradient.FromColor(1f, 0.5f, 0f, 1f);
			var c = MinMaxGradientEvaluator.Evaluate(g, 0.5f, 0.5f);
			Assert.That(c.X, Is.EqualTo(1f).Within(1e-4f));
			Assert.That(c.Y, Is.EqualTo(0.5f).Within(1e-4f));
			Assert.That(c.Z, Is.EqualTo(0f).Within(1e-4f));
			Assert.That(c.W, Is.EqualTo(1f).Within(1e-4f));
		}

		[Test]
		public void RandomBetweenColors_LerpsByRandom()
		{
			var g = MinMaxGradient.FromColors(0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f);
			var c0 = MinMaxGradientEvaluator.Evaluate(g, 0f, 0f);
			var c1 = MinMaxGradientEvaluator.Evaluate(g, 0f, 1f);
			Assert.That(c0.X, Is.EqualTo(0f).Within(1e-3f));
			Assert.That(c1.X, Is.EqualTo(1f).Within(1e-3f));
		}
	}
}
