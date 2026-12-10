using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Collision updater: tests each particle against the configured planes after
	/// integration. On a crossing (particle passed to the solid side of a plane), it
	/// reflects the velocity (bounce/dampen), pushes the particle back to the plane
	/// surface, and optionally marks it dead (kill-on-contact → RemainingLife = 0, reaped
	/// next aging pass). Requires Position, Velocity; uses Size when UseSizeAsRadius.
	/// </summary>
	public sealed class CollisionUpdater : IParticleUpdater
	{
		private readonly CollisionPlane[] planes;
		private readonly float bounce;
		private readonly float dampen;
		private readonly bool killOnContact;
		private readonly bool useSizeAsRadius;

		private static readonly ParticleField[] requiredFields =
		{
			ParticleFields.Position,
			ParticleFields.Velocity,
			ParticleFields.Size,
			ParticleFields.RemainingLife,
		};

		public CollisionUpdater(CollisionSettings settings)
		{
			planes = settings.Planes ?? new CollisionPlane[0];
			bounce = settings.Bounce;
			dampen = settings.Dampen;
			killOnContact = settings.KillOnContact;
			useSizeAsRadius = settings.UseSizeAsRadius;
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
			if (planes.Length == 0)
				return;

			for (int i = start; i < end; i++)
			{
				ref var position = ref pool.GetVector3(i, ParticleFields.Position);
				ref var velocity = ref pool.GetVector3(i, ParticleFields.Velocity);

				float radius = useSizeAsRadius
					? pool.GetScalar(i, ParticleFields.Size) * 0.5f
					: 0f;

				for (int p = 0; p < planes.Length; p++)
				{
					Vector3 normal = planes[p].Normal;
					// Signed distance from the particle to the plane (positive = free side).
					float distance = Vector3.Dot(position - planes[p].Point, normal) - radius;

					if (distance >= 0f)
						continue; // still on the free side

					// The particle crossed into the solid side.
					if (killOnContact)
					{
						pool.GetScalar(i, ParticleFields.RemainingLife) = 0f;
						break;
					}

					// Push back to the surface.
					position -= normal * distance;

					// Reflect velocity: v' = v - (1+bounce)·(v·n)·n, then dampen the
					// tangential component.
					float vn = Vector3.Dot(velocity, normal);
					if (vn < 0f) // only reflect when moving into the plane
					{
						Vector3 normalComponent = normal * vn;
						Vector3 tangentComponent = velocity - normalComponent;

						velocity = tangentComponent * (1f - dampen) - normalComponent * bounce;
					}
				}
			}
		}
	}
}
