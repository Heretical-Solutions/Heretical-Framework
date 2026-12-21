using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>Oscillator waveform.</summary>
	public enum OscillatorType
	{
		/// <summary>Sine wave.</summary>
		Sine,
		/// <summary>Square wave.</summary>
		Square,
		/// <summary>Sawtooth wave.</summary>
		Sawtooth,
		/// <summary>Triangle wave.</summary>
		Triangle
	}

	/// <summary>Noise color.</summary>
	public enum NoiseColor
	{
		/// <summary>White noise.</summary>
		White,
		/// <summary>Pink noise (approximate).</summary>
		Pink,
		/// <summary>Brown noise.</summary>
		Brown
	}

	/// <summary>Procedural oscillator.</summary>
	public interface IOscillator
	{
		/// <summary>Waveform type.</summary>
		OscillatorType Type { get; set; }

		/// <summary>Frequency in Hz.</summary>
		float Frequency { get; set; }

		/// <summary>Amplitude (0..1).</summary>
		float Amplitude { get; set; }
	}

	/// <summary>Noise generator.</summary>
	public interface INoiseGenerator
	{
		/// <summary>Noise color.</summary>
		NoiseColor Color { get; set; }

		/// <summary>Amplitude (0..1).</summary>
		float Amplitude { get; set; }
	}

	/// <summary>ADSR envelope applied to generated PCM.</summary>
	public interface IEnvelopeGenerator
	{
		/// <summary>Attack seconds.</summary>
		float Attack { get; set; }
		/// <summary>Decay seconds.</summary>
		float Decay { get; set; }
		/// <summary>Sustain level (0..1).</summary>
		float Sustain { get; set; }
		/// <summary>Release seconds.</summary>
		float Release { get; set; }
	}

	/// <summary>
	/// Procedural source — generates PCM from oscillators/noise/envelope into a buffer.
	/// </summary>
	public interface IProceduralSource : ISource
	{
		/// <summary>Adds an oscillator.</summary>
		IOscillator AddOscillator(OscillatorType type, float frequency);

		/// <summary>Adds a noise generator.</summary>
		INoiseGenerator AddNoiseGenerator(NoiseColor color);

		/// <summary>Adds an ADSR envelope (applied to the mix).</summary>
		IEnvelopeGenerator AddEnvelope(float attack, float decay, float sustain, float release);

		/// <summary>Removes all generators.</summary>
		void Clear();
	}
}
