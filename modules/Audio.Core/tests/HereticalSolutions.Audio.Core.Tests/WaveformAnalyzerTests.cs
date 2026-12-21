using System;
using HereticalSolutions.Audio.Core.Analysis;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>Behavioral tests for the block-envelope waveform analyzer.</summary>
	[TestFixture]
	public class WaveformAnalyzerTests
	{
		[Test]
		public void GetWaveform_ProducesAbsolutePeakPerBlock()
		{
			using (var a = new WaveformAnalyzer())
			{
				float[] samples = { 1f, -1f, 0.5f, -0.5f };
				float[] envelope = a.GetWaveform(samples, 2);
				Assert.That(envelope, Has.Length.EqualTo(2));
				Assert.That(envelope[0], Is.EqualTo(1f));
				Assert.That(envelope[1], Is.EqualTo(0.5f));
			}
		}

		[Test]
		public void GetWaveform_OneValuePerSampleWhenBlocksAreSmallerThanSamples()
		{
			using (var a = new WaveformAnalyzer())
			{
				float[] samples = { 0.25f, -0.75f, 0.5f };
				float[] envelope = a.GetWaveform(samples, 3);
				Assert.That(envelope, Is.EqualTo(new[] { 0.25f, 0.75f, 0.5f }));
			}
		}

		[Test]
		public void GetWaveform_MoreBlocksThanSamples_YieldsTrailingZeros()
		{
			// Carried edge behavior: block size clamps to 1, blocks past the end read empty.
			using (var a = new WaveformAnalyzer())
			{
				float[] envelope = a.GetWaveform(new[] { 0.5f }, 4);
				Assert.That(envelope, Is.EqualTo(new[] { 0.5f, 0f, 0f, 0f }));
			}
		}

		[Test]
		public void GetWaveform_ZeroBlocksReturnsEmpty()
		{
			using (var a = new WaveformAnalyzer())
				Assert.That(a.GetWaveform(new[] { 1f, 2f }, 0), Has.Length.EqualTo(0));
		}

		[Test]
		public void GetRms_ComputesRootMeanSquarePerBlock()
		{
			using (var a = new WaveformAnalyzer())
			{
				float[] rms = a.GetRms(new[] { 3f, 4f }, 1);
				Assert.That(rms, Has.Length.EqualTo(1));
				Assert.That(rms[0], Is.EqualTo(Math.Sqrt(12.5)).Within(1e-6));

				float[] unit = a.GetRms(new[] { 1f, -1f }, 2);
				Assert.That(unit, Is.EqualTo(new[] { 1f, 1f }).Within(1e-6));
			}
		}

		[Test]
		public void GetPeaks_MatchesGetWaveform()
		{
			using (var a = new WaveformAnalyzer())
			{
				float[] samples = { 0.25f, -0.75f, 0.5f, -0.125f };
				Assert.That(a.GetPeaks(samples, 2), Is.EqualTo(a.GetWaveform(samples, 2)));
			}
		}

		[Test]
		public void NullSamplesThrows()
		{
			using (var a = new WaveformAnalyzer())
			{
				var ex = Assert.Throws<ArgumentNullException>(() => a.GetWaveform(null, 2));
				Assert.That(ex.ParamName, Is.EqualTo("samples"));
				Assert.That(
					() => a.GetRms(null, 2),
					Throws.TypeOf<ArgumentNullException>());
				Assert.That(
					() => a.GetPeaks(null, 2),
					Throws.TypeOf<ArgumentNullException>());
			}
		}

		[Test]
		public void NegativeBlockCountThrows()
		{
			using (var a = new WaveformAnalyzer())
			{
				var ex = Assert.Throws<ArgumentOutOfRangeException>(
					() => a.GetWaveform(new[] { 1f }, -1));
				Assert.That(ex.ParamName, Is.EqualTo("sampleCount"));
				Assert.That(
					() => a.GetRms(new[] { 1f }, -1),
					Throws.TypeOf<ArgumentOutOfRangeException>());
			}
		}

		[Test]
		public void Dispose_DoesNotThrow()
		{
			var a = new WaveformAnalyzer();
			Assert.That(() => a.Dispose(), Throws.Nothing);
		}
	}
}