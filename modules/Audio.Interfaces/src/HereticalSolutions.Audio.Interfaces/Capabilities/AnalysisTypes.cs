using System;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// FFT analyzer contract (returns magnitude spectrum per analysis window).
	/// Implementations live in Audio.Core/Analysis or in drivers (native FFT).
	/// </summary>
	public interface IFFTAnalyzer : IDisposable
	{
		/// <summary>Number of samples used per FFT window.</summary>
		int FFTSize { get; }

		/// <summary>
		/// Performs FFT analysis and returns magnitude spectrum.
		/// </summary>
		float[] Analyze(float[] samples);
	}

	/// <summary>
	/// Waveform analyzer contract (returns peak/RMS values).
	/// </summary>
	public interface IWaveformAnalyzer : IDisposable
	{
		/// <summary>Returns the waveform envelope.</summary>
		float[] GetWaveform(float[] samples, int sampleCount);

		/// <summary>Returns RMS values.</summary>
		float[] GetRms(float[] samples, int sampleCount);

		/// <summary>Returns peak values.</summary>
		float[] GetPeaks(float[] samples, int sampleCount);
	}
}
