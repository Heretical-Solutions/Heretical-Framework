using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E6: playback speed (TimeScale) and lifecycle events.
	/// </summary>
	[TestFixture]
	public class PlaybackAndEventsTests
	{
		private static ParticleSystemSettings MakeSettings(int maxParticles = 16)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(0.5f), // short life so particles die
					StartSpeed = MinMaxCurve.FromConstant(1f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.White(),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = maxParticles,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(50f),
					Bursts = new ParticleBurst[0],
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		[Test]
		public void TimeScale_Double_AdvancesTwiceAsFast()
		{
			using (var normal = new ParticleSystemInstance(MakeSettings()))
			using (var fast = new ParticleSystemInstance(MakeSettings()))
			{
				fast.TimeScale = 2f;

				normal.Play();
				fast.Play();

				for (int i = 0; i < 60; i++)
				{
					normal.Tick(1f / 60f);
					fast.Tick(1f / 60f);
				}

				// Fast (2x) should have simulated roughly twice the time.
				Assert.That(fast.Time, Is.GreaterThan(normal.Time * 1.5f),
					$"2x timescale should advance ~2x time (normal={normal.Time:F2}, fast={fast.Time:F2})");
			}
		}

		[Test]
		public void TimeScale_Zero_FreezesSimulation()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				instance.Play();
				instance.TimeScale = 0f;

				float timeBefore = instance.Time;
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				Assert.That(instance.Time, Is.EqualTo(timeBefore), "TimeScale=0 must freeze the clock");
			}
		}

		[Test]
		public void Events_OnStarted_OnStopped_Fire()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				bool started = false;
				bool stopped = false;
				instance.OnStarted += () => started = true;
				instance.OnStopped += () => stopped = true;

				instance.Play();
				Assert.That(started, Is.True, "OnStarted should fire on Play");

				instance.Stop(true);
				Assert.That(stopped, Is.True, "OnStopped should fire on Stop");
			}
		}

		[Test]
		public void Events_OnParticlesDied_FiresWithCount()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				int totalDied = 0;
				instance.OnParticlesDied += (n) => totalDied += n;

				instance.Play();
				// Run past the 0.5s lifetime so particles die.
				for (int i = 0; i < 90; i++)
					instance.Tick(1f / 60f);

				Assert.That(totalDied, Is.GreaterThan(0), "OnParticlesDied should fire as particles expire");
			}
		}

		[Test]
		public void Events_OnPoolExhausted_FiresOnOverflow()
		{
			var settings = MakeSettings(maxParticles: 5);
			settings.Emission.RateOverTime = MinMaxCurve.FromConstant(1000f); // flood

			using (var instance = new ParticleSystemInstance(settings))
			{
				bool exhausted = false;
				instance.OnPoolExhausted += () => exhausted = true;

				instance.Play();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				Assert.That(exhausted, Is.True, "OnPoolExhausted should fire when the pool caps out");
			}
		}
	}
}
