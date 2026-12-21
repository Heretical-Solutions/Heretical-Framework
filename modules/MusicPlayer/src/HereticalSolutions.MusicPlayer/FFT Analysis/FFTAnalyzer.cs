using System;

// using System.Text;
using HereticalSolutions.Logging;

using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace HereticalSolutions.MusicPlayer.Audio
{
	/// <summary>
	/// Utility for FFT analysis of audio data using MathNet.Numerics.
	/// </summary>
	public class FFTAnalyzer
		: IFFTAnalyzer
	{
		private const float MINDB = -80.0f;

		private const float MAXDB = 0.0f;

		private readonly ILogger logger;

		private readonly int fftSize;

		private readonly float[] hammingWindow;

		// Create complex array for the FFT input
		private readonly Complex32[] fftBuffer;

		/// <summary>
		/// Initializes a new instance of the <see cref="FFTAnalyzer"/> class.
		/// Initialize the FFT analyzer with the specified FFT size.
		/// </summary>
		/// <param name="fftSize">Size of the FFT (must be a power of 2).</param>
		public FFTAnalyzer(
			int fftSize,
			ILogger logger)
		{
			this.logger = logger;

			if (!IsPowerOfTwo(fftSize))
			{
				throw new ArgumentException(
					"FFT size must be a power of 2", nameof(fftSize));
			}

			this.fftSize = fftSize;

			hammingWindow = GenerateHammingWindow(
				fftSize);

			// Create complex array for the FFT input
			fftBuffer = new Complex32[fftSize];
		}

		#region IFFTAnalyzer

		public float[] CreateSimulatedSpectrum()
		{
			float[] spectrum = new float[fftSize / 2];

			for (int i = 0; i < spectrum.Length; i++)
			{
				spectrum[i] = 0f; // Silent spectrum
			}

			return spectrum;
		}

		public float[] Analyze(
			float[] audioPcmData)
		{
			float[] spectrum = new float[fftSize / 2];

			Analyze(
				audioPcmData,
				spectrum);

			return spectrum;
		}

		public void Analyze(
			float[] audioPcmData,
			float[] spectrum)
		{
			// Validate spectrum size
			if (spectrum == null
				|| spectrum.Length != fftSize / 2)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"Invalid spectrum array size. Expected {fftSize / 2}, got {spectrum?.Length ?? 0}");

				return;
			}

			if (audioPcmData == null
				|| audioPcmData.Length == 0)
			{
				Array.Clear(
					spectrum,
					0,
					spectrum.Length);

				return;
			}

			// Fill the FFT buffer with PCM data
			int samplesToCopy = Math.Min(
				audioPcmData.Length,
				fftSize);

			// Clear the FFT buffer once
			Array.Clear(
				fftBuffer,
				0,
				fftBuffer.Length);

			// Calculate RMS to see if we have meaningful audio signal
			float rmsValue = 0;

			for (int i = 0; i < samplesToCopy; i++)
			{
				rmsValue += audioPcmData[i] * audioPcmData[i];
			}

			rmsValue = (float)Math.Sqrt(rmsValue / samplesToCopy);

			/*
			logger.Log(
				GetType(),
				$"PCM RMS value: {rmsValue}");
			*/

			// Only proceed with FFT if we have meaningful signal
			if (rmsValue > 0.001f)
			{
				for (int i = 0; i < samplesToCopy; i++)
				{
					// Apply Hamming window to reduce spectral leakage
					float sample = audioPcmData[i] * hammingWindow[i];

					// Set real component (imaginary component defaults to 0)
					fftBuffer[i] = new Complex32(
						sample,
						0f);
				}
			}

			// Remaining samples are already zero from Array.Clear

			// Perform the Forward FFT
			Fourier.Forward(
				fftBuffer,
				FourierOptions.NoScaling);

			// Calculate magnitude spectrum and normalize
			// (only need first half of FFT output, the rest is symmetrical)
			float maxValue = 0.001f; // Small value to prevent division by zero

			// First pass - find the maximum magnitude for normalization
			for (int i = 0; i < spectrum.Length; i++)
			{
				float magnitude = fftBuffer[i]
					.Magnitude;

				maxValue = Math.Max(
					maxValue,
					magnitude);
			}

			// Second pass - normalize all values to 0-1 range
			for (int i = 0; i < spectrum.Length; i++)
			{
				// Get magnitude and normalize by maximum value
				float magnitude = fftBuffer[i]
					.Magnitude / maxValue;

				// Store normalized magnitude (no perception adjustments)
				spectrum[i] = Math.Clamp(
					magnitude,
					0f,
					1f);
			}

			/*
			// Log some sample values from across the spectrum to debug
			if (spectrum.Length >= 10)
			{
				StringBuilder sb = new StringBuilder("FFT spectrum samples: ");
				for (int i = 0; i < spectrum.Length; i += spectrum.Length / 10)
				{
					sb.Append($"[{i}]={spectrum[i]:F2} ");
				}
				logger.Log(
					GetType(),
					sb.ToString());
			}
			*/
		}

		#endregion

		/// <summary>
		/// Generate a Hamming window for the given size.
		/// </summary>
		/// <param name="size">Window size.</param>
		/// <returns>Hamming window coefficients.</returns>
		private float[] GenerateHammingWindow(
			int size)
		{
			float[] window = new float[size];

			for (int i = 0; i < size; i++)
			{
				// Hamming window formula: 0.54 - 0.46 * cos(2π * i / (N - 1))
				window[i] = 0.54f - (0.46f * (float)Math.Cos(2f * Math.PI * i / (size - 1)));
			}

			return window;
		}

		/// <summary>
		/// Analyze PCM data and return frequency spectrum using MathNet.Numerics FFT
		/// Applies Hann window function to reduce spectral leakage.
		/// </summary>
		public void ApplyHannWindow(
			float[] data)
		{
			for (int i = 0; i < data.Length; i++)
			{
				// Hann window: 0.5 * (1 - cos(2π * n / (N-1)))
				float window = 0.5f * (1.0f - (float)Math.Cos(2.0f * Math.PI * i / (data.Length - 1)));

				data[i] *= window;
			}
		}

		/// <summary>
		/// Check if a number is a power of 2.
		/// </summary>
		/// <param name="x">Number to check.</param>
		/// <returns>True if the number is a power of 2.</returns>
		private bool IsPowerOfTwo(int x)
		{
			return (x != 0)
				&& ((x & (x - 1)) == 0);
		}
	}
}
