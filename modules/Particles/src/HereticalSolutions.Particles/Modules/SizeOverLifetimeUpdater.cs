namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Size over lifetime: sets size = startSize × curve(normalizedLifetime, seed).
	/// Requires Size, StartSize, Age, Lifetime, RandomSeed.
	/// </summary>
	public sealed class SizeOverLifetimeUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve size;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Size,
			ParticleFields.StartSize,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public SizeOverLifetimeUpdater(SizeOverLifetimeSettings settings)
		{
			size = settings.Size;
			SortCurveKeys(size);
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
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				float multiplier = constantOverTime
					? MinMaxCurveEvaluator.Evaluate(size, 0f, seed)
					: MinMaxCurveEvaluator.Evaluate(size, NormalizedLife(pool, i), seed);

				float startSize = pool.GetScalar(i, ParticleFields.StartSize);
				pool.GetScalar(i, ParticleFields.Size) = startSize * multiplier;
			}
		}

		private static float NormalizedLife(ParticlePool pool, int i)
		{
			float age = pool.GetScalar(i, ParticleFields.Age);
			float lifetime = pool.GetScalar(i, ParticleFields.Lifetime);
			return ParticleModuleUtility.NormalizedLife(age, lifetime);
		}

		private static void SortCurveKeys(in MinMaxCurve curve)
		{
			if (curve.CurveMin != null)
				FloatCurveEvaluator.SortKeys(curve.CurveMin);
			if (curve.CurveMax != null)
				FloatCurveEvaluator.SortKeys(curve.CurveMax);
		}
	}
}
