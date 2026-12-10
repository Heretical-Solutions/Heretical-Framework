using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E5: lights — the core emits capped light descriptors for a subset of particles.
	/// </summary>
	[TestFixture]
	public class LightsTests
	{
		private static ParticleSystemSettings MakeLightsSettings(int maxLights, float ratio)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 30f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(30f),
					StartSpeed = MinMaxCurve.FromConstant(0f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.White(),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 64,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 50) }, // 50 particles
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
				Lights = new LightsSettings
				{
					Enabled = true,
					Ratio = ratio,
					MaxLights = maxLights,
					Intensity = MinMaxCurve.FromConstant(2f),
					Range = MinMaxCurve.FromConstant(3f),
					UseParticleColor = true,
				},
			};
		}

		[Test]
		public void Lights_CapsAtMaxLights()
		{
			using (var instance = new ParticleSystemInstance(MakeLightsSettings(maxLights: 5, ratio: 1f)))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var lights = new List<ParticleLightDescriptor>();
				int count = instance.GetLightDescriptors(lights);

				Assert.That(count, Is.LessThanOrEqualTo(5), "must respect the max-lights cap");
				Assert.That(count, Is.GreaterThan(0), "should place at least one light");
			}
		}

		[Test]
		public void Lights_RatioLimitsCount()
		{
			// 50 particles, ratio 0.2 → 10 lights (under the cap of 50).
			using (var instance = new ParticleSystemInstance(MakeLightsSettings(maxLights: 50, ratio: 0.2f)))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var lights = new List<ParticleLightDescriptor>();
				int count = instance.GetLightDescriptors(lights);

				Assert.That(count, Is.EqualTo(10).Within(2), "ratio should limit the light count");
			}
		}

		[Test]
		public void Lights_DescriptorsCarryIntensityAndRange()
		{
			using (var instance = new ParticleSystemInstance(MakeLightsSettings(maxLights: 10, ratio: 1f)))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var lights = new List<ParticleLightDescriptor>();
				int count = instance.GetLightDescriptors(lights);

				Assert.That(count, Is.GreaterThan(0));
				Assert.That(lights[0].Intensity, Is.EqualTo(2f).Within(1e-3f));
				Assert.That(lights[0].Range, Is.EqualTo(3f).Within(1e-3f));
			}
		}

		[Test]
		public void Lights_Disabled_EmitsNothing()
		{
			var settings = MakeLightsSettings(10, 1f);
			settings.Lights.Enabled = false;

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var lights = new List<ParticleLightDescriptor>();
				int count = instance.GetLightDescriptors(lights);

				Assert.That(count, Is.EqualTo(0));
			}
		}
	}
}
