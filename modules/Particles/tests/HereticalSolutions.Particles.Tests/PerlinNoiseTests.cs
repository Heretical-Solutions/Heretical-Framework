using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class PerlinNoiseTests
	{
		[Test]
		public void Noise3_IsDeterministic()
		{
			float a = PerlinNoise.Noise3(1.5f, 2.5f, 3.5f);
			float b = PerlinNoise.Noise3(1.5f, 2.5f, 3.5f);
			Assert.That(a, Is.EqualTo(b));
		}

		[Test]
		public void Noise3_StaysInRange()
		{
			for (int i = 0; i < 500; i++)
			{
				float v = PerlinNoise.Noise3(i * 0.13f, i * 0.29f, i * 0.41f);
				Assert.That(v, Is.GreaterThanOrEqualTo(-1.1f).And.LessThanOrEqualTo(1.1f),
					$"Noise out of range at i={i}: {v}");
			}
		}

		[Test]
		public void Noise3_IsContinuousOverSmallSteps()
		{
			// Adjacent samples should differ by a small amount (continuity sanity).
			float prev = PerlinNoise.Noise3(0f, 0f, 0f);
			for (int i = 1; i < 100; i++)
			{
				float cur = PerlinNoise.Noise3(i * 0.01f, 0f, 0f);
				Assert.That(System.Math.Abs(cur - prev), Is.LessThan(0.2f),
					$"Discontinuity between {i - 1} and {i}");
				prev = cur;
			}
		}

		[Test]
		public void Noise3_NotConstantAcrossSpace()
		{
			float first = PerlinNoise.Noise3(0f, 0f, 0f);
			bool anyDifferent = false;
			for (int i = 1; i < 50; i++)
			{
				if (System.Math.Abs(PerlinNoise.Noise3(i * 0.7f, i * 0.3f, 0f) - first) > 1e-4f)
				{
					anyDifferent = true;
					break;
				}
			}
			Assert.That(anyDifferent, Is.True, "Noise appears constant across space.");
		}

		[Test]
		public void Fractal3_IsDeterministic()
		{
			float a = PerlinNoise.Fractal3(1f, 2f, 3f, octaves: 3, dampenHigherOctaves: true);
			float b = PerlinNoise.Fractal3(1f, 2f, 3f, octaves: 3, dampenHigherOctaves: true);
			Assert.That(a, Is.EqualTo(b));
		}

		[Test]
		public void Curl3_IsDeterministicAndFinite()
		{
			var a = PerlinNoise.Curl3(1f, 2f, 3f, 0.5f);
			var b = PerlinNoise.Curl3(1f, 2f, 3f, 0.5f);
			Assert.That(a.X, Is.EqualTo(b.X));
			Assert.That(a.Y, Is.EqualTo(b.Y));
			Assert.That(a.Z, Is.EqualTo(b.Z));

			Assert.That(float.IsNaN(a.X) || float.IsInfinity(a.X), Is.False);
			Assert.That(float.IsNaN(a.Y) || float.IsInfinity(a.Y), Is.False);
			Assert.That(float.IsNaN(a.Z) || float.IsInfinity(a.Z), Is.False);
		}
	}
}
