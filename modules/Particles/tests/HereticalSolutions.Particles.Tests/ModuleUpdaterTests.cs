using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// Numeric behavior of the per-lifetime module updaters, verified against a pool
	/// with a hand-built layout and directly-seeded particles.
	/// </summary>
	[TestFixture]
	public class ModuleUpdaterTests
	{
		private static ParticlePool MakePool(params ParticleField[] fields)
		{
			// Always include RemainingLife (SpawnWithAge writes it).
			var list = new System.Collections.Generic.List<ParticleField>(fields);
			if (!list.Contains(ParticleFields.RemainingLife))
				list.Add(ParticleFields.RemainingLife);
			return new ParticlePool(new ParticleLayout(list), 8);
		}

		private static int SpawnWithAge(ParticlePool pool, float age, float lifetime)
		{
			pool.TrySpawn(out var h);
			pool.GetScalar(h, ParticleFields.Age) = age;
			pool.GetScalar(h, ParticleFields.Lifetime) = lifetime;
			pool.GetScalar(h, ParticleFields.RemainingLife) = lifetime - age;
			pool.GetScalar(h, ParticleFields.RandomSeed) = 0.5f; // neutral random
			return h.Index;
		}

		[Test]
		public void ColorOverLifetime_MultipliesStartColorByGradient()
		{
			using (var pool = MakePool(ParticleFields.Color, ParticleFields.StartColor,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				// Gradient fades red 1 → 0 over lifetime.
				var gradient = new Gradient
				{
					ColorKeys = new[]
					{
						new GradientColorKey(0f, 1f, 1f, 1f),
						new GradientColorKey(1f, 0f, 1f, 1f),
					},
					AlphaKeys = new[] { new GradientAlphaKey(0f, 1f), new GradientAlphaKey(1f, 1f) },
				};

				var settings = new ColorOverLifetimeSettings
				{
					Enabled = true,
					Gradient = MinMaxGradient.FromGradient(gradient),
				};

				var updater = new ColorOverLifetimeUpdater(settings);

				int i = SpawnWithAge(pool, age: 0.5f, lifetime: 1f); // t = 0.5
				pool.GetVector4(i, ParticleFields.StartColor) =
					new System.Numerics.Vector4(1f, 1f, 1f, 1f);

				updater.Update(pool, pool.AliveCount, dt: 0f, totalTime: 0f);

				var color = pool.GetVector4(i, ParticleFields.Color);
				Assert.That(color.X, Is.EqualTo(0.5f).Within(0.02f), "R should be ~0.5 at mid-life");
				Assert.That(color.Y, Is.EqualTo(1f).Within(0.02f), "G stays 1");
			}
		}

		[Test]
		public void SizeOverLifetime_ScalesStartSizeByCurve()
		{
			using (var pool = MakePool(ParticleFields.Size, ParticleFields.StartSize,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				var curve = FloatCurve.LinearOneToZero(); // 1 → 0
				FloatCurveEvaluator.SortKeys(curve);

				var settings = new SizeOverLifetimeSettings
				{
					Enabled = true,
					Size = MinMaxCurve.FromCurve(curve, scale: 1f),
				};

				var updater = new SizeOverLifetimeUpdater(settings);

				int i = SpawnWithAge(pool, age: 0.5f, lifetime: 1f); // t = 0.5 → curve ≈ 0.5
				pool.GetScalar(i, ParticleFields.StartSize) = 4f;

				updater.Update(pool, pool.AliveCount, dt: 0f, totalTime: 0f);

				Assert.That(pool.GetScalar(i, ParticleFields.Size), Is.EqualTo(2f).Within(0.1f));
			}
		}

		[Test]
		public void RotationOverLifetime_AdvancesRotationByAngularVelocity()
		{
			using (var pool = MakePool(ParticleFields.Rotation,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				var settings = new RotationOverLifetimeSettings
				{
					Enabled = true,
					AngularVelocity = MinMaxCurve.FromConstant(2f), // 2 rad/s
				};

				var updater = new RotationOverLifetimeUpdater(settings);

				int i = SpawnWithAge(pool, age: 0f, lifetime: 10f);
				pool.GetScalar(i, ParticleFields.Rotation) = 0f;

				updater.Update(pool, pool.AliveCount, dt: 0.5f, totalTime: 0f);

				Assert.That(pool.GetScalar(i, ParticleFields.Rotation), Is.EqualTo(1f).Within(1e-3f));
			}
		}

		[Test]
		public void LimitVelocity_DampenReducesSpeed()
		{
			using (var pool = MakePool(ParticleFields.Velocity,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				var settings = new LimitVelocitySettings
				{
					Enabled = true,
					Magnitude = MinMaxCurve.FromConstant(1000f), // no cap
					Dampen = 0.5f, // remove 50% per second
				};

				var updater = new LimitVelocityUpdater(settings);

				int i = SpawnWithAge(pool, age: 0f, lifetime: 10f);
				pool.GetVector3(i, ParticleFields.Velocity) = new System.Numerics.Vector3(10f, 0f, 0f);

				updater.Update(pool, pool.AliveCount, dt: 1f, totalTime: 0f);

				float speed = pool.GetVector3(i, ParticleFields.Velocity).Length();
				Assert.That(speed, Is.EqualTo(5f).Within(0.01f), "50% dampen over 1s should halve speed");
			}
		}

		[Test]
		public void LimitVelocity_CapsSpeedAtMagnitude()
		{
			using (var pool = MakePool(ParticleFields.Velocity,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				var settings = new LimitVelocitySettings
				{
					Enabled = true,
					Magnitude = MinMaxCurve.FromConstant(3f), // cap at 3
					Dampen = 0f,
				};

				var updater = new LimitVelocityUpdater(settings);

				int i = SpawnWithAge(pool, age: 0f, lifetime: 10f);
				pool.GetVector3(i, ParticleFields.Velocity) = new System.Numerics.Vector3(30f, 0f, 0f);

				updater.Update(pool, pool.AliveCount, dt: 0.016f, totalTime: 0f);

				float speed = pool.GetVector3(i, ParticleFields.Velocity).Length();
				Assert.That(speed, Is.EqualTo(3f).Within(0.01f), "speed must be clamped to the cap");
			}
		}

		[Test]
		public void ForceOverLifetime_AcceleratesVelocity()
		{
			using (var pool = MakePool(ParticleFields.Velocity,
				ParticleFields.Age, ParticleFields.Lifetime, ParticleFields.RandomSeed))
			{
				var settings = new ForceOverLifetimeSettings
				{
					Enabled = true,
					X = MinMaxCurve.FromConstant(10f),
					Y = MinMaxCurve.FromConstant(0f),
					Z = MinMaxCurve.FromConstant(0f),
					Space = ParticleSimulationSpace.World,
				};

				var updater = new ForceOverLifetimeUpdater(settings);

				int i = SpawnWithAge(pool, age: 0f, lifetime: 10f);
				pool.GetVector3(i, ParticleFields.Velocity) = System.Numerics.Vector3.Zero;

				updater.Update(pool, pool.AliveCount, dt: 0.5f, totalTime: 0f);

				Assert.That(pool.GetVector3(i, ParticleFields.Velocity).X, Is.EqualTo(5f).Within(1e-3f));
			}
		}
	}
}
