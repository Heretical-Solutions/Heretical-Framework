namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Rotation over lifetime: advances rotation by an angular velocity sampled over
	/// normalized lifetime. Requires Rotation, Age, Lifetime, RandomSeed.
	/// </summary>
	public sealed class RotationOverLifetimeUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve angularVelocity;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Rotation,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public RotationOverLifetimeUpdater(RotationOverLifetimeSettings settings)
		{
			angularVelocity = settings.AngularVelocity;
			if (angularVelocity.CurveMin != null)
				FloatCurveEvaluator.SortKeys(angularVelocity.CurveMin);
			if (angularVelocity.CurveMax != null)
				FloatCurveEvaluator.SortKeys(angularVelocity.CurveMax);
		}

		public ParticleField[] GetRequiredFields()
		{
			return requiredFields;
		}

		public void Update(ParticlePool pool, int count, float dt, float totalTime)
		{
			UpdateRange(pool, 0, count, dt, totalTime);
		}

		public void UpdateRange(ParticlePool pool, int start, int end, float dt, float totalTime)
		{
			for (int i = start; i < end; i++)
			{
				float age = pool.GetScalar(i, ParticleFields.Age);
				float lifetime = pool.GetScalar(i, ParticleFields.Lifetime);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				float t = ParticleModuleUtility.NormalizedLife(age, lifetime);
				float angularVelocityValue = MinMaxCurveEvaluator.Evaluate(angularVelocity, t, seed);

				pool.GetScalar(i, ParticleFields.Rotation) += angularVelocityValue * dt;
			}
		}
	}
}
