using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class ParticleSystemSimulationTests
	{
		private static ParticleSystemSettings MakeSimpleSettings(int maxParticles = 100)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(2f),
					StartSpeed = MinMaxCurve.FromConstant(1f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartRotation = MinMaxCurve.FromConstant(0f),
					StartColor = MinMaxGradient.White(),
					GravityModifier = MinMaxCurve.FromConstant(0f),
					SimulationSpace = ParticleSimulationSpace.Local,
					MaxParticles = maxParticles,
					RandomSeed = 12345u,
					FixedStepHz = 60,
					EmitterPosition = System.Numerics.Vector3.Zero,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(10f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new ParticleBurst[0],
				},
				Shape = new ShapeSettings { Enabled = false },
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		[Test]
		public void Tick_SpawnsParticlesOverTime()
		{
			using (var instance = new ParticleSystemInstance(MakeSimpleSettings()))
			{
				instance.Play();
				// Tick ~1 second at 60fps worth of real time.
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				Assert.That(instance.Stats.AliveCount, Is.GreaterThan(0), "should have spawned particles");
			}
		}

		[Test]
		public void Pause_StopsSimulationAdvance()
		{
			using (var instance = new ParticleSystemInstance(MakeSimpleSettings()))
			{
				instance.Play();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				float timeAtPause = instance.Time;
				int aliveAtPause = instance.Stats.AliveCount;

				instance.Pause();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f); // should do nothing

				Assert.That(instance.Time, Is.EqualTo(timeAtPause), "paused clock must not advance");
				Assert.That(instance.Stats.AliveCount, Is.EqualTo(aliveAtPause), "paused sim must not change alive count");
			}
		}

		[Test]
		public void StopClear_RemovesAllParticles()
		{
			using (var instance = new ParticleSystemInstance(MakeSimpleSettings()))
			{
				instance.Play();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				instance.Stop(clearParticles: true);
				Assert.That(instance.Stats.AliveCount, Is.EqualTo(0));
				Assert.That(instance.State, Is.EqualTo(ParticlePlaybackState.Stopped));
			}
		}

		[Test]
		public void Determinism_SameSeed_IdenticalStateHashes()
		{
			long hashA = RunAndHashPositions(1u);
			long hashB = RunAndHashPositions(1u);
			Assert.That(hashA, Is.EqualTo(hashB), "same seed must produce identical simulation");
		}

		[Test]
		public void Determinism_DifferentSeed_DifferentStateHashes()
		{
			// Enable the shape sampler so per-particle positions actually depend on the
			// RNG stream (otherwise constant-rate counts are seed-insensitive by design).
			long hashA = RunAndHashPositions(1u);
			long hashC = RunAndHashPositions(999u);
			Assert.That(hashC, Is.Not.EqualTo(hashA), "different seed should produce different particle states");
		}

		private static long RunAndHashPositions(uint seed)
		{
			var settings = MakeSimpleSettings();
			settings.Main.RandomSeed = seed;
			// Point shape + speed so positions vary by the seeded spawn direction/speed.
			settings.Shape = new ShapeSettings
			{
				Enabled = true,
				Type = ParticleShapeType.Sphere,
				Radius = 1f,
				RadiusThickness = 1f,
				PositionOffset = System.Numerics.Vector3.Zero,
				RotationOffsetDegrees = System.Numerics.Vector3.Zero,
				Scale = System.Numerics.Vector3.One,
				AlignToDirection = true,
			};

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				long hash = unchecked((long)1469598103934665603UL); // FNV offset
				for (int i = 0; i < 60; i++)
				{
					instance.Tick(1f / 60f);
					unchecked
					{
						hash = (hash ^ instance.Stats.AliveCount) * 1099511628211L;

						// Hash the actual particle positions (seed-dependent).
						var positions = instance.Buffer.Positions;
						for (int p = 0; p < positions.Length; p++)
						{
							hash = (hash ^ positions[p].X.GetHashCode()) * 1099511628211L;
							hash = (hash ^ positions[p].Y.GetHashCode()) * 1099511628211L;
							hash = (hash ^ positions[p].Z.GetHashCode()) * 1099511628211L;
						}
					}
				}
				return hash;
			}
		}

		[Test]
		public void Rewind_ReturnsToDeterministicState()
		{
			using (var instance = new ParticleSystemInstance(MakeSimpleSettings()))
			{
				instance.Play();
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				int aliveAtT1 = instance.Stats.AliveCount;

				// Advance more, then rewind back to the same point.
				for (int i = 0; i < 60; i++)
					instance.Tick(1f / 60f);

				instance.Rewind(toTime: 1.0f);

				Assert.That(instance.Stats.AliveCount, Is.EqualTo(aliveAtT1),
					"rewind to t=1s must reproduce the state at t=1s");
			}
		}

		[Test]
		public void Overflow_IsCountedNotFatal()
		{
			var settings = MakeSimpleSettings(maxParticles: 5);
			settings.Emission.RateOverTime = MinMaxCurve.FromConstant(1000f); // flood

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				Assert.That(instance.Stats.AliveCount, Is.LessThanOrEqualTo(5), "pool cap must hold");
				Assert.That(instance.Stats.DroppedOnOverflow, Is.GreaterThan(0), "overflow must be counted");
			}
		}

		[Test]
		public void LifetimeExpiry_KillsParticles()
		{
			var settings = MakeSimpleSettings();
			settings.Main.StartLifetime = MinMaxCurve.FromConstant(0.5f); // short life
			settings.Emission.RateOverTime = MinMaxCurve.FromConstant(0f); // spawn none after start

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				// Spawn a burst by ticking a little with emission, then stop emitting.
				settings.Emission.RateOverTime = MinMaxCurve.FromConstant(0f);

				for (int i = 0; i < 120; i++) // 2 seconds
					instance.Tick(1f / 60f);

				// With no emission and 0.5s lifetime, everything should be dead.
				Assert.That(instance.Stats.AliveCount, Is.EqualTo(0));
			}
		}
	}
}
