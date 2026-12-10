using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class GradientEvaluatorTests
	{
		[Test]
		public void Constant_ReturnsColorAtAllTimes()
		{
			var g = Gradient.Constant(1f, 0f, 0f, 1f);
			GradientEvaluator.SortKeys(g);

			var c = GradientEvaluator.Evaluate(g, 0.5f);
			Assert.That(c.X, Is.EqualTo(1f).Within(1e-4f));
			Assert.That(c.Y, Is.EqualTo(0f).Within(1e-4f));
			Assert.That(c.Z, Is.EqualTo(0f).Within(1e-4f));
			Assert.That(c.W, Is.EqualTo(1f).Within(1e-4f));
		}

		[Test]
		public void TwoColorKeys_LerpAtMidpoint()
		{
			var g = new Gradient
			{
				ColorKeys = new[]
				{
					new GradientColorKey(0f, 0f, 0f, 0f),
					new GradientColorKey(1f, 1f, 1f, 1f),
				},
				AlphaKeys = new[]
				{
					new GradientAlphaKey(0f, 1f),
					new GradientAlphaKey(1f, 1f),
				},
			};
			GradientEvaluator.SortKeys(g);

			var c = GradientEvaluator.Evaluate(g, 0.5f);
			Assert.That(c.X, Is.EqualTo(0.5f).Within(1e-3f));
			Assert.That(c.Y, Is.EqualTo(0.5f).Within(1e-3f));
			Assert.That(c.Z, Is.EqualTo(0.5f).Within(1e-3f));
		}

		[Test]
		public void AlphaTrack_IsIndependentOfColor()
		{
			var g = new Gradient
			{
				ColorKeys = new[]
				{
					new GradientColorKey(0f, 1f, 0f, 0f),
					new GradientColorKey(1f, 1f, 0f, 0f),
				},
				AlphaKeys = new[]
				{
					new GradientAlphaKey(0f, 1f),
					new GradientAlphaKey(1f, 0f),
				},
			};
			GradientEvaluator.SortKeys(g);

			var c = GradientEvaluator.Evaluate(g, 1f);
			Assert.That(c.X, Is.EqualTo(1f).Within(1e-3f)); // color constant
			Assert.That(c.W, Is.EqualTo(0f).Within(1e-3f)); // alpha faded
		}

		[Test]
		public void EmptyGradient_ReturnsWhite()
		{
			var g = new Gradient();
			var c = GradientEvaluator.Evaluate(g, 0.5f);
			Assert.That(c.X, Is.EqualTo(1f).Within(1e-4f));
			Assert.That(c.W, Is.EqualTo(1f).Within(1e-4f));
		}
	}
}
