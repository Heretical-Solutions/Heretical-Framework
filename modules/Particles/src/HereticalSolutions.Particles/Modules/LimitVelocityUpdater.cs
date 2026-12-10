using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Limit velocity over lifetime: applies drag (dampen) and clamps speed to a
	/// magnitude cap sampled over normalized lifetime. Requires Velocity, Age,
	/// Lifetime, RandomSeed.
	/// </summary>
	public sealed class LimitVelocityUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve magnitude;
		private readonly float dampen;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public LimitVelocityUpdater(LimitVelocitySettings settings)
		{
			magnitude = settings.Magnitude;
			dampen = settings.Dampen;

			if (magnitude.CurveMin != null)
				FloatCurveEvaluator.SortKeys(magnitude.CurveMin);
			if (magnitude.CurveMax != null)
				FloatCurveEvaluator.SortKeys(magnitude.CurveMax);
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
			float dampenFactor = 1f - Clamp01(dampen) * dt;
			bool constantOverTime = MinMaxCurveEvaluator.IsConstantOverTime(magnitude);

			for (int i = start; i < end; i++)
			{
				ref var velocity = ref pool.GetVector3(i, ParticleFields.Velocity);

				// Drag.
				velocity *= dampenFactor;

				// Magnitude cap.
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);
				float t = constantOverTime
					? 0f
					: ParticleModuleUtility.NormalizedLife(
						pool.GetScalar(i, ParticleFields.Age),
						pool.GetScalar(i, ParticleFields.Lifetime));

				float maxMagnitude = MinMaxCurveEvaluator.Evaluate(magnitude, t, seed);
				float speed = velocity.Length();
				if (speed > maxMagnitude && speed > 1e-6f)
					velocity *= maxMagnitude / speed;
			}
		}

		private static float Clamp01(float v)
		{
			if (v < 0f) return 0f;
			if (v > 1f) return 1f;
			return v;
		}
	}
}
