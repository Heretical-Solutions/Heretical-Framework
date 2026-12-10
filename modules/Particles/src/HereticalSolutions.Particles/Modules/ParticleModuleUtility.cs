namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Shared helpers for updaters: normalized lifetime computation and a guard for
	/// "field present" fast paths.
	/// </summary>
	public static class ParticleModuleUtility
	{
		/// <summary>Normalized lifetime [0..1] = age / lifetime, clamped.</summary>
		public static float NormalizedLife(float age, float lifetime)
		{
			if (lifetime <= 1e-6f)
				return 1f;

			float t = age / lifetime;
			if (t < 0f) return 0f;
			if (t > 1f) return 1f;
			return t;
		}

		/// <summary>Remap a speed into [0..1] over [minSpeed..maxSpeed], clamped.</summary>
		public static float NormalizedSpeed(float speed, float minSpeed, float maxSpeed)
		{
			float range = maxSpeed - minSpeed;
			if (range <= 1e-6f)
				return speed >= maxSpeed ? 1f : 0f;

			float t = (speed - minSpeed) / range;
			if (t < 0f) return 0f;
			if (t > 1f) return 1f;
			return t;
		}
	}
}
