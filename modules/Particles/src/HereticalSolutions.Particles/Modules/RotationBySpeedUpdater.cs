namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Rotation by speed: advances rotation by an angular velocity sampled on current speed.
	/// Requires Velocity, Rotation, RandomSeed.
	/// </summary>
	public sealed class RotationBySpeedUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve angularVelocity;
		private readonly float minSpeed;
		private readonly float maxSpeed;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Rotation,
			ParticleFields.RandomSeed,
		};

		public RotationBySpeedUpdater(RotationBySpeedSettings settings)
		{
			angularVelocity = settings.AngularVelocity;
			minSpeed = settings.MinSpeed;
			maxSpeed = settings.MaxSpeed;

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
				float speed = pool.GetVector3(i, ParticleFields.Velocity).Length();
				float t = ParticleModuleUtility.NormalizedSpeed(speed, minSpeed, maxSpeed);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				float angularVelocityValue = MinMaxCurveEvaluator.Evaluate(angularVelocity, t, seed);
				pool.GetScalar(i, ParticleFields.Rotation) += angularVelocityValue * dt;
			}
		}
	}
}
