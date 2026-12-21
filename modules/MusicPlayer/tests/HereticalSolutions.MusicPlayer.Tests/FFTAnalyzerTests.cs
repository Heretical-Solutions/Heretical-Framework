using System;
using HereticalSolutions.MusicPlayer.Audio;
using HereticalSolutions.MusicPlayer.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.MusicPlayer.Tests
{
	/// <summary>
	/// DSP suite for the MathNet.Numerics-backed FFT analyzer. The peak/shape
	/// assertions use an independent naive-DFT oracle (the Hamming window and
	/// the unnormalized forward transform recomputed in the test, not shared
	/// with the analyzer) per the pre-review algorithm-validation rule.
	/// </summary>
	[TestFixture]
	public class FFTAnalyzerTests
	{
		private const int FftSize = 1024;

		private RecordingLogger logger;

		private FFTAnalyzer analyzer;

		[SetUp]
		public void Setup()
		{
			logger = new RecordingLogger();
			analyzer = new FFTAnalyzer(FftSize, logger);
		}

		#region Constructor validation

		[TestCase(0)]
		[TestCase(3)]
		[TestCase(6)]
		[TestCase(1000)]
		[TestCase(1023)]
		[TestCase(-4)]
		[TestCase(int.MaxValue)]
		public void Constructor_RejectsNonPowerOfTwoSizes_ThrowsArgumentException(int size)
		{
			Assert.Throws<ArgumentException>(
				() => new FFTAnalyzer(size, logger));
		}

		[TestCase(1)]
		[TestCase(2)]
		[TestCase(4)]
		[TestCase(1024)]
		[TestCase(8192)]
		public void Constructor_AcceptsPowerOfTwoSizes(int size)
		{
			var instance = new FFTAnalyzer(size, logger);

			Assert.That(instance, Is.Not.Null);
		}

		#endregion

		#region CreateSimulatedSpectrum

		[Test]
		public void CreateSimulatedSpectrum_ReturnsSilentZerosOfHalfSize()
		{
			float[] spectrum = analyzer.CreateSimulatedSpectrum();

			Assert.That(spectrum.Length, Is.EqualTo(FftSize / 2));

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.EqualTo(0f));
			}
		}

		[Test]
		public void CreateSimulatedSpectrum_MinimumSize_ReturnsEmptySpectrum()
		{
			var minimum = new FFTAnalyzer(1, logger);

			Assert.That(minimum.CreateSimulatedSpectrum().Length, Is.EqualTo(0));
		}

		#endregion

		#region Analyze input guards

		[Test]
		public void Analyze_NullInput_ClearsSpectrum()
		{
			float[] spectrum = FilledSpectrum(1f);

			analyzer.Analyze(null, spectrum);

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.EqualTo(0f));
			}
		}

		[Test]
		public void Analyze_EmptyInput_ClearsSpectrum()
		{
			float[] spectrum = FilledSpectrum(2f);

			analyzer.Analyze(new float[0], spectrum);

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.EqualTo(0f));
			}
		}

		[Test]
		public void Analyze_InvalidSpectrumSize_LogsErrorAndLeavesSpectrumUnchanged()
		{
			float[] spectrum = new float[] { 0.5f, 0.25f };

			analyzer.Analyze(new float[] { 0.1f, 0.2f }, spectrum);

			Assert.That(
				logger.Messages,
				Does.Contain("Invalid spectrum array size. Expected 512, got 2"));

			Assert.That(spectrum[0], Is.EqualTo(0.5f));
			Assert.That(spectrum[1], Is.EqualTo(0.25f));
		}

		[Test]
		public void Analyze_NullSpectrum_LogsError()
		{
			analyzer.Analyze(new float[] { 0.1f }, null);

			Assert.That(
				logger.Messages,
				Does.Contain("Invalid spectrum array size. Expected 512, got 0"));
		}

		#endregion

		#region Silence gating (RMS boundary)

		[Test]
		public void Analyze_Silence_ReturnsZeroSpectrum()
		{
			float[] spectrum = analyzer.Analyze(new float[FftSize]);

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.EqualTo(0f));
			}
		}

		[Test]
		public void Analyze_SignalBelowRmsGate_ReturnsZeroSpectrum()
		{
			// Amplitude 0.001 sine => RMS ~0.000707, below the 0.001 gate.
			float[] input = GenerateSine(0.001f, 64);

			float[] spectrum = analyzer.Analyze(input);

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.EqualTo(0f));
			}
		}

		[Test]
		public void Analyze_SignalJustAboveRmsGate_NormalizesToFullScale()
		{
			// Amplitude 0.002 sine => RMS ~0.001414, above the 0.001 gate;
			// normalization makes the result amplitude-independent.
			float[] input = GenerateSine(0.002f, 64);

			float[] spectrum = analyzer.Analyze(input);

			Assert.That(MaxValue(spectrum), Is.EqualTo(1f).Within(0.001));
		}

		#endregion

		#region Spectral shape vs independent oracle

		[TestCase(32)]
		[TestCase(64)]
		[TestCase(256)]
		public void Analyze_PureSine_PeakBinMatchesIndependentOracle(int bin)
		{
			// Tone exactly on bin `bin` of the 1024-point transform.
			float[] input = GenerateSine(0.8f, bin);

			float[] spectrum = analyzer.Analyze(input);

			AssertPeakBinAndOracleAgreement(input, spectrum, bin);
		}

		[Test]
		public void Analyze_OffBinTone_PeakBinMatchesNearestBinOracle()
		{
			// 100.5 cycles over the window: not on a bin boundary; the oracle's
			// argmax (nearest-bin leakage) must still match the analyzer.
			float[] input = new float[FftSize];

			for (int i = 0; i < FftSize; i++)
			{
				input[i] = (float)(0.8 * Math.Sin(2.0 * Math.PI * 100.5 * i / FftSize));
			}

			float[] spectrum = analyzer.Analyze(input);

			int oraclePeak = OraclePeakBin(input);

			Assert.That(oraclePeak, Is.EqualTo(100).Or.EqualTo(101));

			// Half-bin tones leave adjacent bins nearly tied; float32 FFT and
			// the double oracle may pick either side, so allow a 1-bin peak
			// tolerance here while the full normalized-shape check stays exact.
			AssertPeakBinAndOracleAgreement(input, spectrum, oraclePeak, peakTolerance: 1);
		}

		[Test]
		public void Analyze_ConstantSignal_PeaksAtDcBin()
		{
			float[] input = new float[FftSize];

			for (int i = 0; i < FftSize; i++)
			{
				input[i] = 0.5f;
			}

			float[] spectrum = analyzer.Analyze(input);

			AssertPeakBinAndOracleAgreement(input, spectrum, 0);
		}

		[Test]
		public void Analyze_TwoTones_PeaksAtBothToneBins()
		{
			float[] input = new float[FftSize];

			for (int i = 0; i < FftSize; i++)
			{
				double t = (double)i / FftSize;

				input[i] = (float)(
					0.5 * Math.Sin(2.0 * Math.PI * 32 * t) +
					0.5 * Math.Sin(2.0 * Math.PI * 256 * t));
			}

			float[] spectrum = analyzer.Analyze(input);

			// Two equal-amplitude tones: the oracle's two largest bins must be
			// exactly {32, 256} (as a set — their relative order is a near tie).
			int[] oracleTopTwo = OracleTopTwoBins(input);

			Assert.That(
				oracleTopTwo,
				Is.EquivalentTo(new int[] { 32, 256 }));

			// The analyzer must show a local maximum at each tone bin, both
			// normalized to full scale.
			foreach (int bin in new int[] { 32, 256 })
			{
				Assert.That(spectrum[bin], Is.EqualTo(1f).Within(0.02));
				Assert.That(spectrum[bin], Is.GreaterThan(spectrum[bin - 1]));
				Assert.That(spectrum[bin], Is.GreaterThan(spectrum[bin + 1]));
			}

			// Full normalized shape must agree with the oracle within float32 tolerance.
			AssertFullShapeAgreement(input, spectrum);
		}

		[Test]
		public void Analyze_InputLongerThanFftSize_UsesFirstFftSizeSamplesOnly()
		{
			float[] shortInput = GenerateSine(0.8f, 64);

			float[] longInput = new float[FftSize * 2];

			Array.Copy(shortInput, longInput, FftSize);

			// Tail differs deliberately; only the first FftSize samples may matter.
			for (int i = FftSize; i < longInput.Length; i++)
			{
				longInput[i] = 0.9f;
			}

			float[] shortSpectrum = analyzer.Analyze(shortInput);
			float[] longSpectrum = analyzer.Analyze(longInput);

			for (int i = 0; i < shortSpectrum.Length; i++)
			{
				Assert.That(
					longSpectrum[i],
					Is.EqualTo(shortSpectrum[i]).Within(0.0001));
			}
		}

		#endregion

		#region Hann window

		[Test]
		public void ApplyHannWindow_KnownCoefficients()
		{
			// N=5: window = 0.5*(1 - cos(2*pi*i/4)) = [0, 0.5, 1, 0.5, 0].
			float[] data = new float[] { 1f, 2f, 3f, 4f, 5f };

			analyzer.ApplyHannWindow(data);

			Assert.That(data[0], Is.EqualTo(0f).Within(0.0001));
			Assert.That(data[1], Is.EqualTo(1f).Within(0.0001));
			Assert.That(data[2], Is.EqualTo(3f).Within(0.0001));
			Assert.That(data[3], Is.EqualTo(2f).Within(0.0001));
			Assert.That(data[4], Is.EqualTo(0f).Within(0.0001));
		}

		[Test]
		public void ApplyHannWindow_EmptyArray_NoOp()
		{
			analyzer.ApplyHannWindow(new float[0]);
		}

		#endregion

		#region Oracle helpers (independent of the analyzer implementation)

		private float[] FilledSpectrum(float value)
		{
			float[] spectrum = new float[FftSize / 2];

			for (int i = 0; i < spectrum.Length; i++)
			{
				spectrum[i] = value;
			}

			return spectrum;
		}

		private static float[] GenerateSine(float amplitude, int bin)
		{
			float[] input = new float[FftSize];

			for (int i = 0; i < FftSize; i++)
			{
				input[i] = amplitude * (float)Math.Sin(2.0 * Math.PI * bin * i / FftSize);
			}

			return input;
		}

		private static float Hamming(int i, int size)
		{
			// Hamming window formula, recomputed independently of the analyzer.
			return 0.54f - (0.46f * (float)Math.Cos(2.0 * Math.PI * i / (size - 1)));
		}

		private static double OracleMagnitude(float[] input, int bin)
		{
			// Naive unnormalized forward DFT of the Hamming-windowed signal:
			// X[k] = sum_n w[n]*x[n]*e^(-2*pi*i*k*n/N).
			double real = 0.0;
			double imag = 0.0;
			int size = input.Length;

			for (int n = 0; n < size; n++)
			{
				double windowed = input[n] * Hamming(n, size);
				double angle = 2.0 * Math.PI * bin * n / size;

				real += windowed * Math.Cos(angle);
				imag -= windowed * Math.Sin(angle);
			}

			return Math.Sqrt((real * real) + (imag * imag));
		}

		private static int OraclePeakBin(float[] input)
		{
			int best = 0;
			double bestMagnitude = -1.0;
			int half = input.Length / 2;

			for (int k = 0; k < half; k++)
			{
				double magnitude = OracleMagnitude(input, k);

				if (magnitude > bestMagnitude)
				{
					bestMagnitude = magnitude;
					best = k;
				}
			}

			return best;
		}

		private static int[] OracleTopTwoBins(float[] input)
		{
			int half = input.Length / 2;
			int first = -1;
			int second = -1;
			double firstMagnitude = -1.0;
			double secondMagnitude = -1.0;

			for (int k = 0; k < half; k++)
			{
				double magnitude = OracleMagnitude(input, k);

				if (magnitude > firstMagnitude)
				{
					second = first;
					secondMagnitude = firstMagnitude;
					first = k;
					firstMagnitude = magnitude;
				}
				else if (magnitude > secondMagnitude)
				{
					second = k;
					secondMagnitude = magnitude;
				}
			}

			return new int[] { first, second };
		}

		private static float MaxValue(float[] values)
		{
			float max = float.MinValue;

			foreach (float value in values)
			{
				if (value > max)
				{
					max = value;
				}
			}

			return max;
		}

		private void AssertPeakBinAndOracleAgreement(
			float[] input,
			float[] spectrum,
			int expectedPeakBin,
			int peakTolerance = 0)
		{
			Assert.That(spectrum.Length, Is.EqualTo(FftSize / 2));

			// Analyzer peak bin must equal the oracle's peak bin (within the
			// allowed tolerance for near-tie inputs).
			int analyzerPeak = 0;
			float analyzerMax = float.MinValue;

			for (int i = 0; i < spectrum.Length; i++)
			{
				if (spectrum[i] > analyzerMax)
				{
					analyzerMax = spectrum[i];
					analyzerPeak = i;
				}
			}

			Assert.That(analyzerPeak, Is.EqualTo(expectedPeakBin).Within(peakTolerance));

			// Normalization maps the peak to 1.0 and every bin into [0, 1].
			Assert.That(analyzerMax, Is.EqualTo(1f).Within(0.001));

			foreach (float value in spectrum)
			{
				Assert.That(value, Is.InRange(0f, 1f));
			}

			AssertFullShapeAgreement(input, spectrum);
		}

		private void AssertFullShapeAgreement(float[] input, float[] spectrum)
		{
			// Full normalized shape must agree with the oracle within float32 tolerance.
			double oracleMax = 0.0;
			double[] oracleNormalized = new double[spectrum.Length];

			for (int i = 0; i < spectrum.Length; i++)
			{
				oracleNormalized[i] = OracleMagnitude(input, i);

				if (oracleNormalized[i] > oracleMax)
				{
					oracleMax = oracleNormalized[i];
				}
			}

			for (int i = 0; i < spectrum.Length; i++)
			{
				double expected = oracleNormalized[i] / oracleMax;

				Assert.That(
					spectrum[i],
					Is.EqualTo(expected).Within(0.01));
			}
		}

		#endregion
	}
}