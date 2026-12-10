using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E5: sub-emitters — a child effect fires a burst at each parent particle's death position.
	/// </summary>
	[TestFixture]
	public class SubEmitterTests
	{
		private static ParticleSystemSettings MakeChildSettings()
		{
			// A child that fires a fixed burst at spawn position and lives briefly.
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = false,
					StartLifetime = MinMaxCurve.FromConstant(1f),
					StartSpeed = MinMaxCurve.FromConstant(0f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.White(),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 64,
					RandomSeed = 2u,
					FixedStepHz = 60,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 5) }, // 5 per trigger
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		private static ParticleSystemSettings MakeParentWithDeathSubEmitter(ParticleSystemSettings child)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(0.5f), // die fast
					StartSpeed = MinMaxCurve.FromConstant(0f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.White(),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 16,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterPosition = new Vector3(10f, 0f, 0f),
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 1) }, // one parent particle
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
				SubEmitters = new SubEmittersSettings
				{
					Enabled = true,
					Bindings = new[]
					{
						new SubEmitterBinding { Trigger = SubEmitterTrigger.OnDeath, Child = child, BurstCount = 5 },
					},
				},
			};
		}

		[Test]
		public void DeathSubEmitter_SpawnsChildBurstOnParentDeath()
		{
			using (var parent = new ParticleSystemInstance(MakeParentWithDeathSubEmitter(MakeChildSettings())))
			{
				parent.Play();

				// Tick past the parent's 0.5s lifetime so the particle dies and triggers the child.
				for (int i = 0; i < 90; i++) // 1.5s
					parent.Tick(1f / 60f);

				// The child should have spawned particles at the parent's death position.
				var children = parent.SubEmitterChildren;
				Assert.That(children.Count, Is.EqualTo(1), "one child sub-emitter");

				int childAlive = children[0].Stats.AliveCount;
				Assert.That(childAlive, Is.GreaterThan(0),
					"child should have spawned particles on parent death");
			}
		}

		[Test]
		public void DeathSubEmitter_ChildSpawnsNearParentDeathPosition()
		{
			using (var parent = new ParticleSystemInstance(MakeParentWithDeathSubEmitter(MakeChildSettings())))
			{
				parent.Play();
				parent.SetEmitterTransform(ParticleEmitterTransform.FromPosition(new Vector3(10f, 0f, 0f)));

				for (int i = 0; i < 90; i++)
					parent.Tick(1f / 60f);

				var children = parent.SubEmitterChildren;
				Assert.That(children.Count, Is.EqualTo(1));

				var childPositions = children[0].Buffer.Positions;
				if (childPositions.Length > 0)
				{
					// Child particles should be near the parent's death position (x≈10).
					Assert.That(childPositions[0].X, Is.GreaterThan(8f),
						"child burst should spawn near the parent's death position (x≈10)");
				}
			}
		}

		[Test]
		public void SubEmitters_Disabled_NoChildren()
		{
			var settings = MakeParentWithDeathSubEmitter(MakeChildSettings());
			settings.SubEmitters.Enabled = false;

			using (var parent = new ParticleSystemInstance(settings))
			{
				parent.Play();
				for (int i = 0; i < 60; i++)
					parent.Tick(1f / 60f);

				Assert.That(parent.SubEmitterChildren.Count, Is.EqualTo(0));
			}
		}
	}
}
