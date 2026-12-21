using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.SpatialAudio
{
	/// <summary>
	/// Consumer-side distance attenuation helpers built on Audio.Core math.
	/// Use when a caller needs a computed attenuation value without asking a driver
	/// (e.g., driving UI meters, precomputing, or custom behavior).
	/// </summary>
	public static class SpatialAudioMath
	{
		/// <summary>
		/// Computes distance attenuation (0..1) for a source at a given distance
		/// using the driver's distance model parameters.
		/// </summary>
		public static float Attenuation(float distance, SpatialSettings spatial)
		{
			float baseAttenuation = AudioMath.DistanceToAttenuation(
				distance,
				spatial.MinDistance,
				spatial.MaxDistance,
				spatial.DistanceModel,
				spatial.RolloffFactor);
			return AudioMath.ApplyRolloff(baseAttenuation, spatial.RolloffFactor);
		}

		/// <summary>
		/// Computes distance attenuation between a source position and a listener position.
		/// </summary>
		public static float Attenuation(Vector3 sourcePosition, IListener listener, SpatialSettings spatial)
		{
			float distance = Vector3.Distance(sourcePosition, listener.Position);
			return Attenuation(distance, spatial);
		}

		/// <summary>
		/// Doppler pitch factor between a moving source and listener at the given speeds.
		/// </summary>
		public static float DopplerFactor(float sourceSpeed, float listenerSpeed, float speedOfSound)
		{
			// Classic relativistic Doppler: f' = f * (c + v_listener) / (c + v_source)
			// (speeds positive when moving towards each other).
			float c = Math.Max(0.01f, speedOfSound);
			return (c + listenerSpeed) / (c + sourceSpeed);
		}
	}
}
