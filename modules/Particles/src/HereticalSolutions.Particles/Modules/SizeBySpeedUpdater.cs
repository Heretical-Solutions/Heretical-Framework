namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Size by speed: sets size = startSize × curve(normalizedSpeed). Requires Velocity,
	/// Size, StartSize, RandomSeed.
	/// </summary>
	public sealed class SizeBySpeedUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve size;
		private readonly float minSpeed;
		private readonly float maxSpeed;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Size,
			ParticleFields.StartSize,
			ParticleFields.RandomSeed,
		};

		public SizeBySpeedUpdater(SizeBySpeedSettings settings)
		{
			size = settings.Size;
			minSpeed = settings.MinSpeed;
			maxSpeed = settings.MaxSpeed;

			if (size.CurveMin != null)
				FloatCurveEvaluator.SortKeys(size.CurveMin);
			if (size.CurveMax != null)
				FloatCurveEvaluator.SortKeys(size.CurveMax);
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
			bool constantOverTime = MinMaxCurveEvaluator.IsConstantOverTime(size);

			for (int i = start; i < end; i++)
			{
				float speed = pool.GetVector3(i, ParticleFields.Velocity).Length();
				float t = ParticleModuleUtility.NormalizedSpeed(speed, minSpeed, maxSpeed);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				float multiplier = MinMaxCurveEvaluator.Evaluate(size, t, seed);
				float startSize = pool.GetScalar(i, ParticleFields.StartSize);
				pool.GetScalar(i, ParticleFields.Size) = startSize * multiplier;
			}
		}
	}
}
