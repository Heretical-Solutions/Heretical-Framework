using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E5: collision (planes) — bounce, dampen, kill-on-contact.
	/// </summary>
	[TestFixture]
	public class CollisionTests
	{
		private static ParticlePool MakePool()
		{
			return new ParticlePool(new ParticleLayout(new[]
			{
				ParticleFields.Position,
				ParticleFields.Velocity,
				ParticleFields.Size,
				ParticleFields.RemainingLife,
			}), 8);
		}

		private static int Spawn(ParticlePool pool, Vector3 position, Vector3 velocity, float size = 0f)
		{
			pool.TrySpawn(out var h);
			pool.GetVector3(h, ParticleFields.Position) = position;
			pool.GetVector3(h, ParticleFields.Velocity) = velocity;
			pool.GetScalar(h, ParticleFields.Size) = size;
			pool.GetScalar(h, ParticleFields.RemainingLife) = 10f;
			return h.Index;
		}

		private static CollisionUpdater GroundPlane(float bounce, float dampen, bool kill, bool sizeAsRadius = false)
		{
			return new CollisionUpdater(new CollisionSettings
			{
				Enabled = true,
				Planes = new[] { new CollisionPlane(Vector3.Zero, Vector3.UnitY) }, // floor at y=0, +Y up
				Bounce = bounce,
				Dampen = dampen,
				KillOnContact = kill,
				UseSizeAsRadius = sizeAsRadius,
			});
		}

		[Test]
		public void Collision_BouncesOffPlane()
		{
			using (var pool = MakePool())
			{
				// Particle just below the plane, moving down.
				int i = Spawn(pool, new Vector3(0f, -0.1f, 0f), new Vector3(0f, -2f, 0f));
				var updater = GroundPlane(bounce: 1f, dampen: 0f, kill: false);

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				// Velocity should be reflected: -Y → +Y (bounce 1.0).
				Assert.That(pool.GetVector3(i, ParticleFields.Velocity).Y, Is.GreaterThan(0f),
					"velocity should reflect off the plane");
				// Position pushed back to the surface (y ≈ 0).
				Assert.That(pool.GetVector3(i, ParticleFields.Position).Y, Is.EqualTo(0f).Within(0.01f));
			}
		}

		[Test]
		public void Collision_DampenReducesTangentialSpeed()
		{
			using (var pool = MakePool())
			{
				// Moving down AND sideways; full dampen kills the sideways (tangent) part.
				int i = Spawn(pool, new Vector3(0f, -0.1f, 0f), new Vector3(3f, -2f, 0f));
				var updater = GroundPlane(bounce: 0.5f, dampen: 1f, kill: false);

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				var v = pool.GetVector3(i, ParticleFields.Velocity);
				Assert.That(System.Math.Abs(v.X), Is.LessThan(0.01f),
					"full dampen should remove tangential (X) velocity");
				Assert.That(v.Y, Is.GreaterThan(0f), "normal component should reflect");
			}
		}

		[Test]
		public void Collision_KillOnContact_MarksParticleDead()
		{
			using (var pool = MakePool())
			{
				int i = Spawn(pool, new Vector3(0f, -0.1f, 0f), new Vector3(0f, -2f, 0f));
				var updater = GroundPlane(bounce: 0f, dampen: 0f, kill: true);

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				Assert.That(pool.GetScalar(i, ParticleFields.RemainingLife), Is.EqualTo(0f),
					"kill-on-contact should zero RemainingLife (reaped next aging pass)");
			}
		}

		[Test]
		public void Collision_ParticleAbovePlane_IsUnaffected()
		{
			using (var pool = MakePool())
			{
				int i = Spawn(pool, new Vector3(0f, 5f, 0f), new Vector3(0f, 1f, 0f));
				var updater = GroundPlane(bounce: 1f, dampen: 0f, kill: false);

				var vBefore = pool.GetVector3(i, ParticleFields.Velocity);
				updater.Update(pool, pool.AliveCount, 0f, 0f);
				var vAfter = pool.GetVector3(i, ParticleFields.Velocity);

				Assert.That(vAfter, Is.EqualTo(vBefore), "particle above the plane must be untouched");
			}
		}

		[Test]
		public void Collision_SizeAsRadius_OffsetsFromPlane()
		{
			using (var pool = MakePool())
			{
				// Particle with size 1 (radius 0.5) whose center is 0.2 below the plane —
				// within radius, so it should be pushed up so its surface touches the plane.
				int i = Spawn(pool, new Vector3(0f, -0.2f, 0f), new Vector3(0f, -1f, 0f), size: 1f);
				var updater = GroundPlane(bounce: 1f, dampen: 0f, kill: false, sizeAsRadius: true);

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				Assert.That(pool.GetVector3(i, ParticleFields.Position).Y, Is.EqualTo(0.5f).Within(0.02f),
					"size-as-radius should keep the particle's surface on the plane");
			}
		}
	}
}
