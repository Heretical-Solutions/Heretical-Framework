using System;
using System.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace HereticalSolutions.Audio.Core.Analysis
{
	/// <summary>
	/// FFT analyzer backed by MathNet.Numerics.
	/// </summary>
	public class MathNetFFTAnalyzer : IFFTAnalyzer
	{
	private readonly int fftSize;
	private readonly Complex[] buffer;
	private readonly float[] window;
	private readonly float[] magnitudes;

	/// <summary>
	/// Initializes a new analyzer for the given FFT size (power of two).
	/// </summary>
	public MathNetFFTAnalyzer(int fftSize)
	{
		if (fftSize <= 0 || !IsPowerOfTwo(fftSize))
			throw new ArgumentException("FFT size must be a power of 2", nameof(fftSize));

		this.fftSize = fftSize;
		buffer = new Complex[fftSize];
		window = GenerateHannWindow(fftSize);
		magnitudes = new float[fftSize / 2];
	}

	private static bool IsPowerOfTwo(int value)
	{
		return (value & (value - 1)) == 0;
	}

	private static float[] GenerateHannWindow(int size)
	{
		float[] w = new float[size];
		for (int i = 0; i < size; i++)
			w[i] = 0.5f * (1f - (float)Math.Cos(2.0 * Math.PI * i / (size - 1)));
		return w;
	}

	/// <inheritdoc/>
	public int FFTSize => fftSize;

	/// <summary>
	/// Performs FFT and returns the magnitude spectrum (length == FFTSize / 2).
	/// </summary>
	public float[] Analyze(float[] samples)
	{
		if (samples == null)
			throw new ArgumentNullException(nameof(samples));
		if (samples.Length < fftSize)
			throw new ArgumentException($"Sample count must be at least FFT size ({fftSize})", nameof(samples));

		for (int i = 0; i < fftSize; i++)
			buffer[i] = new Complex(samples[i] * window[i], 0.0);

		Fourier.Forward(buffer, FourierOptions.NoScaling);

		for (int i = 0; i < fftSize / 2; i++)
			magnitudes[i] = (float)buffer[i].Magnitude;

		return magnitudes;
	}

		/// <inheritdoc/>
		public void Dispose()
		{
			// No unmanaged resources. Arrays are released by GC.
		}
	}
}
