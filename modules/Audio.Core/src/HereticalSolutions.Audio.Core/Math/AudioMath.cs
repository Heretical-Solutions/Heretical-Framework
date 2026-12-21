using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Math helpers used by the audio engine.
	/// </summary>
	public static class AudioMath
	{
		/// <summary>Computes inverse square attenuation.</summary>
		public static float InverseSquare(float distance, float minDistance)
		{
			if (distance < minDistance)
				return 1f;
			return minDistance / distance;
		}

		/// <summary>Computes linear attenuation.</summary>
		public static float Linear(float distance, float minDistance, float maxDistance)
		{
			if (distance < minDistance) return 1f;
			if (distance > maxDistance) return 0f;
			return 1f - (distance - minDistance) / (maxDistance - minDistance);
		}

		/// <summary>Computes exponential attenuation.</summary>
		public static float Exponential(float distance, float minDistance)
		{
			if (distance < minDistance) return 1f;
			return (float)Math.Pow(minDistance / distance, 1.5f);
		}

		/// <summary>Computes Doppler factor for a given source speed and speed of sound.</summary>
		public static float Doppler(float sourceSpeed, float speedOfSound)
		{
			return speedOfSound / (speedOfSound - sourceSpeed);
		}

		/// <summary>Computes the distance attenuation using the specified model.</summary>
		public static float DistanceToAttenuation(
			float distance,
			float minDistance,
			float maxDistance,
			DistanceModel model,
			float rolloffFactor)
		{
			switch (model)
			{
				case DistanceModel.None:
					return 1f;

				case DistanceModel.Inverse:
					return InverseSquare(distance, minDistance);

				case DistanceModel.Linear:
					return Linear(distance, minDistance, maxDistance);

				case DistanceModel.Exponential:
					return Exponential(distance, minDistance);

				default:
					return 1f;
			}
		}

		/// <summary>Applies the rolloff factor to an attenuation.</summary>
		public static float ApplyRolloff(
			float attenuation,
			float rolloffFactor)
		{
			float result = attenuation * rolloffFactor;
			return Math.Max(0.0f, Math.Min(1.0f, result));
		}

		/// <summary>Computes the Doppler factor for a given source speed and speed of sound.</summary>
		public static float ComputeDoppler(
			float sourceSpeed,
			float speedOfSound)
		{
			return Doppler(sourceSpeed, speedOfSound);
		}

		/// <summary>Computes alignment (dot product) between two vectors as cosine similarity.</summary>
		public static float ComputeAlignment(Vector3 vec1, Vector3 vec2)
		{
			float mag1 = vec1.Length();
			float mag2 = vec2.Length();
			if (mag1 == 0 || mag2 == 0)
				return 0f;

			float dot = vec1.X * vec2.X + vec1.Y * vec2.Y + vec1.Z * vec2.Z;
			return Math.Clamp(dot / (mag1 * mag2), -1.0f, 1.0f);
		}
	}
}