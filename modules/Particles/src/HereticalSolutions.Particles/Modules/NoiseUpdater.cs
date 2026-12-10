using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Noise / turbulence: displaces particles along a curl-noise field. Strength and
	/// position-amount are sampled over normalized lifetime. Requires Position, Age,
	/// Lifetime, RandomSeed. (Operates on position directly; a velocity-coupled variant
	/// is a later refinement.)
	/// </summary>
	public sealed class NoiseUpdater : IParticleUpdater
	{
		private readonly MinMaxCurve strength;
		private readonly MinMaxCurve positionAmount;
		private readonly float frequency;
		private readonly float scrollSpeed;
		private readonly int octaves;
		private readonly bool octaveDamping;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Position,
			ParticleFields.Age,
			ParticleFields.Lifetime,
			ParticleFields.RandomSeed,
		};

		public NoiseUpdater(NoiseSettings settings)
		{
			strength = settings.Strength;
			positionAmount = settings.PositionAmount;
			frequency = settings.Frequency;
			scrollSpeed = settings.ScrollSpeed;
			octaves = settings.Quality.ToOctaves();
			octaveDamping = settings.OctaveDamping;

			SortKeys(strength);
			SortKeys(positionAmount);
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
			float time = totalTime * scrollSpeed;

			for (int i = start; i < end; i++)
			{
				float age = pool.GetScalar(i, ParticleFields.Age);
				float lifetime = pool.GetScalar(i, ParticleFields.Lifetime);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);
				float t = ParticleModuleUtility.NormalizedLife(age, lifetime);

				float strengthValue = MinMaxCurveEvaluator.Evaluate(strength, t, seed);
				float positionAmountValue = MinMaxCurveEvaluator.Evaluate(positionAmount, t, seed);

				ref var position = ref pool.GetVector3(i, ParticleFields.Position);

				// Sample curl noise at the particle's frequency-scaled position.
				Vector3 p = position * frequency;
				Vector3 displacement = PerlinNoise.Curl3(p.X, p.Y, p.Z, time);

				position += displacement * (strengthValue * positionAmountValue) * dt;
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
