using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Velocity over lifetime: adds a velocity offset (X/Y/Z curves) and a speed
	/// multiplier over normalized lifetime. Requires Velocity, Age, Lifetime, RandomSeed.
	/// </summary>
	public sealed class VelocityOverLifetimeUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve x;
		private readonly MinMaxCurve y;
		private readonly MinMaxCurve z;
		private readonly MinMaxCurve speedModifier;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public VelocityOverLifetimeUpdater(VelocityOverLifetimeSettings settings)
		{
			x = settings.X;
			y = settings.Y;
			z = settings.Z;
			speedModifier = settings.SpeedModifier;

			SortKeys(x);
			SortKeys(y);
			SortKeys(z);
			SortKeys(speedModifier);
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
			// Hoist the constant-over-time case: X/Y/Z/SpeedModifier independent of life.
			bool constantOverTime =
				MinMaxCurveEvaluator.IsConstantOverTime(x) &&
				MinMaxCurveEvaluator.IsConstantOverTime(y) &&
				MinMaxCurveEvaluator.IsConstantOverTime(z) &&
				MinMaxCurveEvaluator.IsConstantOverTime(speedModifier);

			for (int i = start; i < end; i++)
			{
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);
				float t = constantOverTime
					? 0f
					: ParticleModuleUtility.NormalizedLife(
						pool.GetScalar(i, ParticleFields.Age),
						pool.GetScalar(i, ParticleFields.Lifetime));

				var offset = new Vector3(
					MinMaxCurveEvaluator.Evaluate(x, t, seed),
					MinMaxCurveEvaluator.Evaluate(y, t, seed),
					MinMaxCurveEvaluator.Evaluate(z, t, seed));

				float speedMul = MinMaxCurveEvaluator.Evaluate(speedModifier, t, seed);

				ref var velocity = ref pool.GetVector3(i, ParticleFields.Velocity);
				velocity = (velocity + offset * dt) * (1f + (speedMul - 1f) * dt);
			}
		}

		private static void SortKeys(in MinMaxCurve curve)
		{
			if (curve.CurveMin != null)
				FloatCurveEvaluator.SortKeys(curve.CurveMin);
			if (curve.CurveMax != null)
				FloatCurveEvaluator.SortKeys(curve.CurveMax);
		}
	}
}
