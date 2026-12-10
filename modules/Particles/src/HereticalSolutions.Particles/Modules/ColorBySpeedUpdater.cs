using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Color by speed: multiplies the particle's start color by a gradient sampled on its
	/// current speed (remapped over the configured range). Requires Velocity, Color,
	/// StartColor, RandomSeed.
	/// </summary>
	public sealed class ColorBySpeedUpdater : IParticleUpdater
	{
		private readonly MinMaxGradient gradient;
		private readonly float minSpeed;
		private readonly float maxSpeed;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Color,
			ParticleFields.StartColor,
			ParticleFields.RandomSeed,
		};

		public ColorBySpeedUpdater(ColorBySpeedSettings settings)
		{
			gradient = settings.Gradient;
			minSpeed = settings.MinSpeed;
			maxSpeed = settings.MaxSpeed;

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
			bool constantOverTime = MinMaxGradientEvaluator.IsConstantOverTime(gradient);

			for (int i = start; i < end; i++)
			{
				float speed = pool.GetVector3(i, ParticleFields.Velocity).Length();
				float t = ParticleModuleUtility.NormalizedSpeed(speed, minSpeed, maxSpeed);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				var multiplier = MinMaxGradientEvaluator.Evaluate(gradient, t, seed);

				ref var startColor = ref pool.GetVector4(i, ParticleFields.StartColor);
				ref var color = ref pool.GetVector4(i, ParticleFields.Color);

				color = startColor * multiplier;
			}
		}
	}
}
