namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Color over lifetime: multiplies each particle's start color by a gradient
	/// sampled at its normalized lifetime. Requires Color, StartColor, Age, Lifetime,
	/// RandomSeed (the per-particle random for the gradient's random modes).
	/// </summary>
	public sealed class ColorOverLifetimeUpdater : IParticleUpdater
	{
		private readonly MinMaxGradient gradient;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Color,
			ParticleFields.StartColor,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public ColorOverLifetimeUpdater(ColorOverLifetimeSettings settings)
		{
			gradient = settings.Gradient;

			// Sort gradient keys once at build so evaluation is branch-light.
			if (gradient.GradientMin != null)
				GradientEvaluator.SortKeys(gradient.GradientMin);
			if (gradient.GradientMax != null)
				GradientEvaluator.SortKeys(gradient.GradientMax);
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
			// Fast path: gradient constant over time → per-particle value depends only on
			// the seed, so skip the normalized-life computation entirely.
			bool constantOverTime = MinMaxGradientEvaluator.IsConstantOverTime(gradient);

			for (int i = start; i < end; i++)
			{
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				var multiplier = constantOverTime
					? MinMaxGradientEvaluator.Evaluate(gradient, 0f, seed)
					: MinMaxGradientEvaluator.Evaluate(gradient, NormalizedLife(pool, i), seed);

				ref var startColor = ref pool.GetVector4(i, ParticleFields.StartColor);
				ref var color = ref pool.GetVector4(i, ParticleFields.Color);

				color = startColor * multiplier;
			}
		}

		private static float NormalizedLife(ParticlePool pool, int i)
		{
			float age = pool.GetScalar(i, ParticleFields.Age);
			float lifetime = pool.GetScalar(i, ParticleFields.Lifetime);
			return ParticleModuleUtility.NormalizedLife(age, lifetime);
		}
	}
}
