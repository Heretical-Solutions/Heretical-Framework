using System;

namespace HereticalSolutions.Audio.Core.Analysis
{
	/// <summary>
	/// Engine-agnostic waveform analyzer (RMS and peak weighting over PCM blocks).
	/// </summary>
	public class WaveformAnalyzer : IWaveformAnalyzer
	{
		/// <summary>
		/// Returns a downsampled envelope (absolute value) of the given samples.
		/// </summary>
		public float[] GetWaveform(float[] samples, int sampleCount)
		{
			ValidateInput(samples, sampleCount);
			if (sampleCount == 0) return Array.Empty<float>();

			float[] result = new float[sampleCount];
			int block = samples.Length / sampleCount;
			if (block < 1) block = 1;

			for (int i = 0; i < sampleCount; i++)
			{
				int start = i * block;
				int end = Math.Min(start + block, samples.Length);
				float peak = 0f;
				for (int j = start; j < end; j++)
				{
					float v = Math.Abs(samples[j]);
					if (v > peak) peak = v;
				}
				result[i] = peak;
			}
			return result;
		}

		/// <summary>
		/// Returns RMS values per block.
		/// </summary>
		public float[] GetRms(float[] samples, int sampleCount)
		{
			ValidateInput(samples, sampleCount);
			if (sampleCount == 0) return Array.Empty<float>();

			float[] result = new float[sampleCount];
			int block = samples.Length / sampleCount;
			if (block < 1) block = 1;

			for (int i = 0; i < sampleCount; i++)
			{
				int start = i * block;
				int end = Math.Min(start + block, samples.Length);
				float sum = 0f;
				int count = end - start;
				for (int j = start; j < end; j++)
					sum += samples[j] * samples[j];
				result[i] = count > 0 ? (float)Math.Sqrt(sum / count) : 0f;
			}
			return result;
		}

		/// <summary>
		/// Returns peak values per block.
		/// </summary>
		public float[] GetPeaks(float[] samples, int sampleCount)
		{
			return GetWaveform(samples, sampleCount);
		}

		private static void ValidateInput(float[] samples, int sampleCount)
		{
			if (samples == null) throw new ArgumentNullException(nameof(samples));
			if (sampleCount < 0) throw new ArgumentOutOfRangeException(nameof(sampleCount));
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
