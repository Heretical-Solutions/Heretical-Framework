using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E4 module batch 1: by-speed updaters, external forces, HDR intensity, flipbook UVs.
	/// </summary>
	[TestFixture]
	public class ModuleBatch1Tests
	{
		private static ParticlePool MakePool(params ParticleField[] fields)
		{
			// Always include the fields the Spawn helper writes.
			var list = new System.Collections.Generic.List<ParticleField>(fields);
			foreach (var f in new[]
			{
				ParticleFields.RemainingLife,
				ParticleFields.Lifetime,
				ParticleFields.Age,
				ParticleFields.RandomSeed,
			})
			{
				if (!list.Contains(f))
					list.Add(f);
			}
			return new ParticlePool(new ParticleLayout(list), 8);
		}

		private static int Spawn(ParticlePool pool, Vector3 velocity, float seed = 0.5f)
		{
			pool.TrySpawn(out var h);
			pool.GetVector3(h, ParticleFields.Velocity) = velocity;
			pool.GetScalar(h, ParticleFields.RandomSeed) = seed;
			pool.GetScalar(h, ParticleFields.Lifetime) = 10f;
			pool.GetScalar(h, ParticleFields.Age) = 0f;
			pool.GetScalar(h, ParticleFields.RemainingLife) = 10f;
			return h.Index;
		}

		[Test]
		public void ColorBySpeed_SamplesGradientBySpeed()
		{
			using (var pool = MakePool(ParticleFields.Velocity, ParticleFields.Color,
				ParticleFields.StartColor, ParticleFields.RandomSeed))
			{
				// Gradient: black at slow, white at fast.
				var g = new Gradient
				{
					ColorKeys = new[]
					{
						new GradientColorKey(0f, 0f, 0f, 0f),
						new GradientColorKey(1f, 1f, 1f, 1f),
					},
					AlphaKeys = new[] { new GradientAlphaKey(0f, 1f), new GradientAlphaKey(1f, 1f) },
				};
				var settings = new ColorBySpeedSettings
				{
					Enabled = true,
					Gradient = MinMaxGradient.FromGradient(g),
					MinSpeed = 0f,
					MaxSpeed = 10f,
				};
				var updater = new ColorBySpeedUpdater(settings);

				int i = Spawn(pool, new Vector3(10f, 0f, 0f)); // speed 10 → t=1 → white
				pool.GetVector4(i, ParticleFields.StartColor) = Vector4.One;

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				var color = pool.GetVector4(i, ParticleFields.Color);
				Assert.That(color.X, Is.EqualTo(1f).Within(0.02f), "fast particle should be white");
			}
		}

		[Test]
		public void SizeBySpeed_ScalesSizeBySpeed()
		{
			using (var pool = MakePool(ParticleFields.Velocity, ParticleFields.Size,
				ParticleFields.StartSize, ParticleFields.RandomSeed))
			{
				// Curve 0→1 over speed: at max speed multiplier ≈ 1.
				var curve = FloatCurve.LinearZeroToOne();
				FloatCurveEvaluator.SortKeys(curve);
				var settings = new SizeBySpeedSettings
				{
					Enabled = true,
					Size = MinMaxCurve.FromCurve(curve, 1f),
					MinSpeed = 0f,
					MaxSpeed = 10f,
				};
				var updater = new SizeBySpeedUpdater(settings);

				int i = Spawn(pool, new Vector3(10f, 0f, 0f)); // speed 10 → t=1 → mult 1
				pool.GetScalar(i, ParticleFields.StartSize) = 4f;

				updater.Update(pool, pool.AliveCount, 0f, 0f);

				Assert.That(pool.GetScalar(i, ParticleFields.Size), Is.EqualTo(4f).Within(0.05f),
					"max-speed particle should be full size");
			}
		}

		[Test]
		public void RotationBySpeed_AdvancesRotationBySpeed()
		{
			using (var pool = MakePool(ParticleFields.Velocity, ParticleFields.Rotation,
				ParticleFields.RandomSeed))
			{
				var settings = new RotationBySpeedSettings
				{
					Enabled = true,
					AngularVelocity = MinMaxCurve.FromConstant(2f), // 2 rad/s at any speed≥min
					MinSpeed = 0f,
					MaxSpeed = 1f,
				};
				var updater = new RotationBySpeedUpdater(settings);

				int i = Spawn(pool, new Vector3(1f, 0f, 0f)); // speed 1 → t=1
				pool.GetScalar(i, ParticleFields.Rotation) = 0f;

				updater.Update(pool, pool.AliveCount, 0.5f, 0f);

				Assert.That(pool.GetScalar(i, ParticleFields.Rotation), Is.EqualTo(1f).Within(1e-3f));
			}
		}

		[Test]
		public void ExternalForces_WindAcceleratesVelocity()
		{
			using (var pool = MakePool(ParticleFields.Velocity, ParticleFields.Position))
			{
				var settings = new ExternalForcesSettings
				{
					Enabled = true,
					Wind = new Vector3(0f, 0f, 5f),
					AttractionStrength = 0f,
				};
				var updater = new ExternalForcesUpdater(settings);

				int i = Spawn(pool, Vector3.Zero);

				updater.Update(pool, pool.AliveCount, 1f, 0f);

				Assert.That(pool.GetVector3(i, ParticleFields.Velocity).Z, Is.EqualTo(5f).Within(1e-3f));
			}
		}

		[Test]
		public void ExternalForces_AttractionPullsTowardPoint()
		{
			using (var pool = MakePool(ParticleFields.Velocity, ParticleFields.Position))
			{
				var settings = new ExternalForcesSettings
				{
					Enabled = true,
					Wind = Vector3.Zero,
					AttractionPoint = new Vector3(10f, 0f, 0f),
					AttractionStrength = 3f,
					AttractionRadius = 0f, // infinite
				};
				var updater = new ExternalForcesUpdater(settings);

				int i = Spawn(pool, Vector3.Zero);
				pool.GetVector3(i, ParticleFields.Position) = Vector3.Zero;

				updater.Update(pool, pool.AliveCount, 0.5f, 0f);

				// Velocity should now point toward +X (toward the attraction point).
				Assert.That(pool.GetVector3(i, ParticleFields.Velocity).X, Is.GreaterThan(0.1f),
					"attraction should pull velocity toward the point");
			}
		}

		[Test]
		public void HdrIntensity_ScalesStartColorRgb()
		{
			var settings = new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 30f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(30f),
					StartSpeed = MinMaxCurve.FromConstant(0f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.FromColor(1f, 1f, 1f, 1f),
					StartColorIntensity = 3f,
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 8,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 1) },
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
			};

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var colors = instance.Buffer.Colors;
				Assert.That(colors.Length, Is.GreaterThan(0));
				Assert.That(colors[0].X, Is.EqualTo(3f).Within(1e-3f), "HDR intensity should scale RGB");
				Assert.That(colors[0].W, Is.EqualTo(1f).Within(1e-3f), "alpha unchanged");
			}
		}
	}
}
