using System;
using System.Numerics;
using HereticalSolutions.Audio.Core.Analysis;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// Synthetic-input tests for the MathNet-backed FFT analyzer: construction validation,
	/// exact-bin sine peak location, spectrum length, reuse semantics, and guard paths.
	/// </summary>
	[TestFixture]
	public class MathNetFFTAnalyzerTests
	{
		[Test]
		public void Constructor_RejectsNonPowerOfTwoAndNonPositiveSizes()
		{
			Assert.That(() => new MathNetFFTAnalyzer(0), Throws.TypeOf<ArgumentException>());
			Assert.That(() => new MathNetFFTAnalyzer(-2), Throws.TypeOf<ArgumentException>());
			Assert.That(() => new MathNetFFTAnalyzer(3), Throws.TypeOf<ArgumentException>());
			Assert.That(() => new MathNetFFTAnalyzer(1000), Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void Constructor_AcceptsPowerOfTwoSizes()
		{
			using (var a = new MathNetFFTAnalyzer(2))
				Assert.That(a.FFTSize, Is.EqualTo(2));
			using (var a = new MathNetFFTAnalyzer(1024))
				Assert.That(a.FFTSize, Is.EqualTo(1024));
		}

		[Test]
		public void Analyze_NullThrows()
		{
			using (var a = new MathNetFFTAnalyzer(16))
			{
				var ex = Assert.Throws<ArgumentNullException>(() => a.Analyze(null));
				Assert.That(ex.ParamName, Is.EqualTo("samples"));
			}
		}

		[Test]
		public void Analyze_ShortInputThrows()
		{
			using (var a = new MathNetFFTAnalyzer(16))
			{
				var ex = Assert.Throws<ArgumentException>(() => a.Analyze(new float[15]));
				Assert.That(ex.Message, Does.Contain("at least FFT size"));
			}
		}

		[Test]
		public void Analyze_ReturnsHalfSpectrumLength()
		{
			using (var a = new MathNetFFTAnalyzer(64))
			{
				float[] result = a.Analyze(new float[64]);
				Assert.That(result, Has.Length.EqualTo(32));
			}
		}

		[Test]
		public void Analyze_PureSineAtExactBin_PeaksAtThatBin()
		{
			const int fftSize = 1024;
			const int bin = 64;
			var samples = new float[fftSize];
			for (int i = 0; i < fftSize; i++)
				samples[i] = (float)Math.Sin(2.0 * Math.PI * bin * i / fftSize);

			using (var a = new MathNetFFTAnalyzer(fftSize))
			{
				float[] magnitudes = a.Analyze(samples);

				Assert.That(magnitudes[bin], Is.GreaterThan(100f), "exact-bin sine must produce a strong peak");
				Assert.That(magnitudes[bin], Is.GreaterThan(magnitudes[bin - 1]));
				Assert.That(magnitudes[bin], Is.GreaterThan(magnitudes[bin + 1]));
				Assert.That(magnitudes[fftSize / 2 - 1], Is.LessThan(magnitudes[bin]), "far bins must stay quiet");
			}
		}

		[Test]
		public void Analyze_Silence_ProducesZeroSpectrum()
		{
			using (var a = new MathNetFFTAnalyzer(32))
			{
				float[] magnitudes = a.Analyze(new float[32]);
				foreach (float m in magnitudes)
					Assert.That(m, Is.EqualTo(0f));
			}
		}

		[Test]
		public void Analyze_ReusesItsSpectrumArray()
		{
			// Carried behavior: Analyze returns the analyzer's internal magnitudes array,
			// so consecutive calls hand back the same instance (callers must copy to retain).
			using (var a = new MathNetFFTAnalyzer(16))
			{
				float[] first = a.Analyze(new float[16]);
				float[] second = a.Analyze(new float[16]);
				Assert.That(ReferenceEquals(first, second), Is.True);
			}
		}

		[Test]
		public void Dispose_DoesNotThrow()
		{
			var a = new MathNetFFTAnalyzer(8);
			Assert.That(() => a.Dispose(), Throws.Nothing);
		}
	}
}