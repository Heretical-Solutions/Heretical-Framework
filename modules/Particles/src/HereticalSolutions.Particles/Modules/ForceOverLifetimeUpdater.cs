using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Force over lifetime: applies an acceleration (X/Y/Z curves) to velocity over
	/// normalized lifetime. Requires Velocity, Age, Lifetime, RandomSeed.
	/// </summary>
	public sealed class ForceOverLifetimeUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve x;
		private readonly MinMaxCurve y;
		private readonly MinMaxCurve z;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public ForceOverLifetimeUpdater(ForceOverLifetimeSettings settings)
		{
			x = settings.X;
			y = settings.Y;
			z = settings.Z;

			SortKeys(x);
			SortKeys(y);
			SortKeys(z);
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
			bool constantOverTime =
				MinMaxCurveEvaluator.IsConstantOverTime(x) &&
				MinMaxCurveEvaluator.IsConstantOverTime(y) &&
				MinMaxCurveEvaluator.IsConstantOverTime(z);

			for (int i = start; i < end; i++)
			{
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);
				float t = constantOverTime
					? 0f
					: ParticleModuleUtility.NormalizedLife(
						pool.GetScalar(i, ParticleFields.Age),
						pool.GetScalar(i, ParticleFields.Lifetime));

				var acceleration = new Vector3(
					MinMaxCurveEvaluator.Evaluate(x, t, seed),
					MinMaxCurveEvaluator.Evaluate(y, t, seed),
					MinMaxCurveEvaluator.Evaluate(z, t, seed));

				pool.GetVector3(i, ParticleFields.Velocity) += acceleration * dt;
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
