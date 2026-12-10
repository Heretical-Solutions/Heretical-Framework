using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Inherit velocity: at spawn, adds a fraction of the emitter's current velocity to
	/// the particle. Applied as a spawn initializer (not a per-step updater) so it needs
	/// the emitter velocity at spawn time. Requires Velocity, RandomSeed.
	/// </summary>
	public sealed class InheritVelocityInitializer : IParticleModule
	{
		private readonly MinMaxCurve multiplier;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.RandomSeed,
		};

		public InheritVelocityInitializer(InheritVelocitySettings settings)
		{
			multiplier = settings.Multiplier;

			if (multiplier.CurveMin != null)
				FloatCurveEvaluator.SortKeys(multiplier.CurveMin);
			if (multiplier.CurveMax != null)
				FloatCurveEvaluator.SortKeys(multiplier.CurveMax);
		}

		public ParticleField[] GetRequiredFields()
		{
			return requiredFields;
		}

		/// <summary>Apply inherited velocity to a freshly-spawned particle.</summary>
		public void Apply(ParticlePool pool, int index, Vector3 emitterVelocity)
		{
			float seed = pool.GetScalar(index, ParticleFields.RandomSeed);
			float mul = MinMaxCurveEvaluator.Evaluate(multiplier, 0f, seed);

			pool.GetVector3(index, ParticleFields.Velocity) += emitterVelocity * mul;
		}
	}
}
