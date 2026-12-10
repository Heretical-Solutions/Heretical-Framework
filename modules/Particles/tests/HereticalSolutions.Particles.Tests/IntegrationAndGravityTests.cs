using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// Integration (position += velocity·dt) and gravity (velocity += g·dt) behavior.
	/// These exist because an earlier pipeline revision omitted the integrate step
	/// entirely and no test caught it — they guard against regression.
	/// </summary>
	[TestFixture]
	public class IntegrationAndGravityTests
	{
		private static ParticleSystemSettings MakeSettings(float speed, float gravity)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(10f),
					StartSpeed = MinMaxCurve.FromConstant(speed),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartRotation = MinMaxCurve.FromConstant(0f),
					StartColor = MinMaxGradient.White(),
					GravityModifier = MinMaxCurve.FromConstant(gravity),
					SimulationSpace = ParticleSimulationSpace.Local,
					MaxParticles = 16,
					RandomSeed = 3u,
					FixedStepHz = 60,
					EmitterPosition = System.Numerics.Vector3.Zero,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 1) },
				},
				// Point shape emits straight up (+Y) so velocity is along +Y.
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		[Test]
		public void Velocity_MovesParticleUpward()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings(speed: 2f, gravity: 0f)))
			{
				instance.Play();
				// Simulate 1 second.
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.EqualTo(1), "one burst particle should be alive");

				// Moving up at 2 u/s for 1s from origin → y ≈ 2 (within integration tolerance).
				Assert.That(positions[0].Y, Is.GreaterThan(1.5f),
					"particle should have moved up; got y=" + positions[0].Y);
			}
		}

		[Test]
		public void Gravity_PullsParticleDown()
		{
			// Zero initial speed, gravity = 1 → after 1s, y ≈ -0.5·9.81·1² ≈ -4.9.
			using (var instance = new ParticleSystemInstance(MakeSettings(speed: 0f, gravity: 1f)))
			{
				instance.Play();
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.EqualTo(1));
				Assert.That(positions[0].Y, Is.LessThan(-3f),
					"gravity should pull the particle down; got y=" + positions[0].Y);
			}
		}

		[Test]
		public void ZeroGravity_NoUnintendedFall()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings(speed: 0f, gravity: 0f)))
			{
				instance.Play();
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.EqualTo(1));
				Assert.That(System.Math.Abs(positions[0].Y), Is.LessThan(1e-4f),
					"with zero speed and zero gravity the particle must stay put");
			}
		}
	}
}
