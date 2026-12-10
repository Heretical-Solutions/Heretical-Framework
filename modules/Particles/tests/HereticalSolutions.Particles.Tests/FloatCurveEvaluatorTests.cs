using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class FloatCurveEvaluatorTests
	{
		[Test]
		public void Constant_ReturnsValueAtAllTimes()
		{
			var curve = FloatCurve.Constant(3.5f);
			FloatCurveEvaluator.SortKeys(curve);

			Assert.That(FloatCurveEvaluator.Evaluate(curve, 0f), Is.EqualTo(3.5f).Within(1e-4f));
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 0.5f), Is.EqualTo(3.5f).Within(1e-4f));
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 1f), Is.EqualTo(3.5f).Within(1e-4f));
		}

		[Test]
		public void LinearOneToZero_HitsEndpointsAndMidpoint()
		{
			var curve = FloatCurve.LinearOneToZero();
			FloatCurveEvaluator.SortKeys(curve);

			Assert.That(FloatCurveEvaluator.Evaluate(curve, 0f), Is.EqualTo(1f).Within(1e-3f));
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 1f), Is.EqualTo(0f).Within(1e-3f));
			// Hermite with unit tangents approximates linear at midpoint.
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 0.5f), Is.EqualTo(0.5f).Within(0.05f));
		}

		[Test]
		public void Clamp_HoldsEndValuesOutsideRange()
		{
			var curve = FloatCurve.LinearOneToZero();
			curve.WrapMode = CurveWrapMode.Clamp;
			FloatCurveEvaluator.SortKeys(curve);

			Assert.That(FloatCurveEvaluator.Evaluate(curve, -0.5f), Is.EqualTo(1f).Within(1e-3f));
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 1.5f), Is.EqualTo(0f).Within(1e-3f));
		}

		[Test]
		public void Loop_WrapsTimeIntoRange()
		{
			var curve = FloatCurve.LinearOneToZero();
			curve.WrapMode = CurveWrapMode.Loop;
			FloatCurveEvaluator.SortKeys(curve);

			float a = FloatCurveEvaluator.Evaluate(curve, 0.25f);
			float b = FloatCurveEvaluator.Evaluate(curve, 1.25f); // wraps to 0.25
			Assert.That(b, Is.EqualTo(a).Within(1e-3f));
		}

		[Test]
		public void EmptyCurve_ReturnsZero()
		{
			var curve = new FloatCurve();
			Assert.That(FloatCurveEvaluator.Evaluate(curve, 0.5f), Is.EqualTo(0f));
		}
	}
}
