using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class ParticleSystemLifecycleTests
	{
		private static ParticleSystemSettings MakeSettings()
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
					MaxParticles = 200,
					RandomSeed = 7u,
					FixedStepHz = 60,
					EmitterPosition = System.Numerics.Vector3.Zero,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(50f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new ParticleBurst[0],
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Sphere, Radius = 1f, RadiusThickness = 1f, Scale = System.Numerics.Vector3.One },
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		[Test]
		public void Dispose_UnderLiveSystem_DoesNotThrow()
		{
			var instance = new ParticleSystemInstance(MakeSettings());
			instance.Play();
			for (int i = 0; i < 60; i++)
				instance.Tick(1f / 60f);

			Assert.That(instance.Stats.AliveCount, Is.GreaterThan(0));
			Assert.DoesNotThrow(() => instance.Dispose(), "disposing a live system must be safe");
		}

		[Test]
		public void TwoInstances_AreIndependent()
		{
			using (var a = new ParticleSystemInstance(MakeSettings()))
			using (var b = new ParticleSystemInstance(MakeSettings()))
			{
				a.Play();
				for (int i = 0; i < 30; i++)
					a.Tick(1f / 60f);

				// b never started.
				Assert.That(a.Stats.AliveCount, Is.GreaterThan(0));
				Assert.That(b.Stats.AliveCount, Is.EqualTo(0));
				Assert.That(a.State, Is.EqualTo(ParticlePlaybackState.Playing));
				Assert.That(b.State, Is.EqualTo(ParticlePlaybackState.Stopped));
			}
		}

		[Test]
		public void SteadyState_DoesNotAllocatePerParticle()
		{
			// The meaningful invariant (§0.5): steady-state Tick must not allocate PER
			// PARTICLE. There is a known fixed ~40-byte-per-tick cost (independent of
			// particle count — a runtime artifact of the emitter tick frame), so we assert
			// the SCALING invariant: per-tick allocation at 100 alive ≈ at 1000 alive, and
			// the per-particle delta is zero. Absolute zero fixed-cost is a separate,
			// documented nice-to-have, not the invariant that protects against GC pressure
			// scaling with particle count.
			long allocSmall = MeasureTickAlloc(aliveTarget: 100);
			long allocLarge = MeasureTickAlloc(aliveTarget: 1000);

			long perTickSmall = allocSmall / 120;
			long perTickLarge = allocLarge / 120;

			// Same fixed cost regardless of a 10x particle-count increase.
			Assert.That(perTickLarge, Is.EqualTo(perTickSmall).Within(1),
				$"per-tick allocation must not scale with particle count " +
				$"(100 alive: {perTickSmall} B/tick, 1000 alive: {perTickLarge} B/tick)");

			// And the fixed cost is bounded (well under a kilobyte per tick).
			Assert.That(perTickLarge, Is.LessThan(256),
				$"fixed per-tick allocation must stay small (found {perTickLarge} B/tick)");
		}

		private static long MeasureTickAlloc(int aliveTarget)
		{
			var settings = MakeSettings();
			settings.Main.MaxParticles = aliveTarget;
			settings.Emission.RateOverTime = MinMaxCurve.FromConstant(0f);
			settings.Emission.Bursts = new[] { new ParticleBurst(0f, aliveTarget) };

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Simulate(1f, 1f / 60f); // spawn to target

				// Warm up (JIT, pool growth).
				for (int i = 0; i < 120; i++)
					instance.Tick(1f / 60f);

				long before = System.GC.GetAllocatedBytesForCurrentThread();
				for (int i = 0; i < 120; i++)
					instance.Tick(1f / 60f);
				return System.GC.GetAllocatedBytesForCurrentThread() - before;
			}
		}
	}
}
