using System;
using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E1: emitter transform support (position/rotation/scale), hot settings, and the
	/// structural-rebuild detection that keeps hot edits free.
	/// </summary>
	[TestFixture]
	public class EmitterTransformTests
	{
		private static ParticleSystemSettings MakeWorldSettings()
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 30f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(30f),
					StartSpeed = MinMaxCurve.FromConstant(0f), // stationary so we read raw spawn pos
					StartSize = MinMaxCurve.FromConstant(1f),
					StartColor = MinMaxGradient.White(),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 32,
					RandomSeed = 5u,
					FixedStepHz = 60,
					EmitterPosition = Vector3.Zero,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 1) },
				},
				Shape = new ShapeSettings
				{
					Enabled = true,
					Type = ParticleShapeType.Point, // spawns at local origin
					Radius = 0f,
					RadiusThickness = 1f,
					PositionOffset = Vector3.Zero,
					RotationOffsetDegrees = Vector3.Zero,
					Scale = Vector3.One,
				},
				Renderer = new RendererSettings { Enabled = true },
			};
		}

		[Test]
		public void SetEmitterTransform_Position_MovesWorldSpaceSpawn()
		{
			using (var instance = new ParticleSystemInstance(MakeWorldSettings()))
			{
				instance.Play();
				instance.SetEmitterTransform(
					ParticleEmitterTransform.FromPosition(new Vector3(10f, 0f, 0f)));
				instance.Tick(1f / 60f);

				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.GreaterThan(0));
				Assert.That(positions[0].X, Is.EqualTo(10f).Within(0.1f),
					"world-space spawn should follow the emitter position");
			}
		}

		[Test]
		public void SetEmitterTransform_Rotation_RotatesSpawnDirection()
		{
			var settings = MakeWorldSettings();
			settings.Shape.Type = ParticleShapeType.Point; // direction = +Y by default
			settings.Main.StartSpeed = MinMaxCurve.FromConstant(1f);

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				// Rotate 90° around Z: +Y should map to -X.
				var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
				instance.SetEmitterTransform(new ParticleEmitterTransform(Vector3.Zero, rot, Vector3.One));
				// The spawn happens AFTER integrate in the pipeline, so the particle moves
				// on the SECOND tick. Tick twice.
				instance.Tick(1f / 60f);
				instance.Tick(1f / 60f);

				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.GreaterThan(0));
				// After moving, position ≈ velocity * dt along the rotated direction (-X).
				Assert.That(positions[0].X, Is.LessThan(-0.005f),
					"rotated emitter should send particles along -X; got x=" + positions[0].X);
			}
		}

		[Test]
		public void LocalSpace_ParticlesAreEmitterRelative()
		{
			var settings = MakeWorldSettings();
			settings.Main.SimulationSpace = ParticleSimulationSpace.Local;

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.SetEmitterTransform(
					ParticleEmitterTransform.FromPosition(new Vector3(50f, 0f, 0f)));
				instance.Tick(1f / 60f);

				// Local-space storage: position is emitter-relative, so ~0 regardless of the
				// emitter being at x=50.
				var positions = instance.Buffer.Positions;
				Assert.That(positions.Length, Is.GreaterThan(0));
				Assert.That(System.Math.Abs(positions[0].X), Is.LessThan(1f),
					"local-space particle should be emitter-relative (near 0), not at x=50");
			}
		}

		[Test]
		public void ApplyHotSettings_ValueChange_AppliesWithoutRebuild()
		{
			using (var instance = new ParticleSystemInstance(MakeWorldSettings()))
			{
				instance.Play();
				var before = instance.Stats;

				var next = MakeWorldSettings();
				next.Emission.RateOverTime = MinMaxCurve.FromConstant(500f); // hot value change

				bool needsRebuild = instance.ApplyHotSettings(next);

				Assert.That(needsRebuild, Is.False, "a rate change is hot-safe, no rebuild");
				Assert.That(instance.State, Is.EqualTo(ParticlePlaybackState.Playing),
					"hot apply must not interrupt playback");
			}
		}

		[Test]
		public void ApplyHotSettings_ModuleToggle_RequiresRebuild()
		{
			using (var instance = new ParticleSystemInstance(MakeWorldSettings()))
			{
				var next = MakeWorldSettings();
				next.Noise.Enabled = true; // structural: adds fields

				Assert.That(instance.ApplyHotSettings(next), Is.True,
					"toggling a module on must require a rebuild");
			}
		}

		[Test]
		public void ApplyHotSettings_CapacityChange_RequiresRebuild()
		{
			using (var instance = new ParticleSystemInstance(MakeWorldSettings()))
			{
				var next = MakeWorldSettings();
				next.Main.MaxParticles = 999;

				Assert.That(instance.ApplyHotSettings(next), Is.True,
					"changing MaxParticles must require a rebuild");
			}
		}

		[Test]
		public void ApplyHotSettings_HotRateChange_ActuallyChangesSpawnRate()
		{
			var settings = MakeWorldSettings();
			settings.Emission.Bursts = new ParticleBurst[0];
			settings.Emission.RateOverTime = MinMaxCurve.FromConstant(0f);

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				for (int i = 0; i < 30; i++) instance.Tick(1f / 60f);
				int baselineAlive = instance.Stats.AliveCount;
				Assert.That(baselineAlive, Is.EqualTo(0), "rate 0 should spawn nothing");

				// Hot-apply a high rate.
				var next = MakeWorldSettings();
				next.Emission.Bursts = new ParticleBurst[0];
				next.Emission.RateOverTime = MinMaxCurve.FromConstant(600f);
				Assert.That(instance.ApplyHotSettings(next), Is.False);

				for (int i = 0; i < 30; i++) instance.Tick(1f / 60f);
				Assert.That(instance.Stats.AliveCount, Is.GreaterThan(0),
					"hot-applied rate should start spawning without a rebuild");
			}
		}
	}
}
