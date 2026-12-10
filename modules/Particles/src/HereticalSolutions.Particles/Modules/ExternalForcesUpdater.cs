using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// External forces: applies a constant wind acceleration plus an optional point
	/// attraction/repulsion force to each particle's velocity. Requires Velocity, Position.
	/// </summary>
	public sealed class ExternalForcesUpdater : IParticleUpdater
	{
		private readonly Vector3 wind;
		private readonly Vector3 attractionPoint;
		private readonly float attractionStrength;
		private readonly float attractionRadius;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Velocity,
			ParticleFields.Position,
		};

		public ExternalForcesUpdater(ExternalForcesSettings settings)
		{
			wind = settings.Wind;
			attractionPoint = settings.AttractionPoint;
			attractionStrength = settings.AttractionStrength;
			attractionRadius = settings.AttractionRadius;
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
			bool hasWind = wind != Vector3.Zero;
			bool hasAttraction = attractionStrength != 0f;
			bool hasRadius = attractionRadius > 1e-4f;

			for (int i = start; i < end; i++)
			{
				ref var velocity = ref pool.GetVector3(i, ParticleFields.Velocity);

				if (hasWind)
					velocity += wind * dt;

				if (hasAttraction)
				{
					Vector3 toPoint = attractionPoint - pool.GetVector3(i, ParticleFields.Position);
					float distance = toPoint.Length();

					if (distance > 1e-6f && (!hasRadius || distance <= attractionRadius))
					{
						// Normalize and scale by strength; fall off linearly within the radius.
						float falloff = hasRadius ? 1f - (distance / attractionRadius) : 1f;
						velocity += (toPoint / distance) * (attractionStrength * falloff) * dt;
					}
				}
			}
		}
	}
}
