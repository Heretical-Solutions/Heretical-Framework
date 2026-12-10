using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// The opt-in Parallel.For updater path must produce identical per-particle results
	/// to the serial path (updaters touch only their own particle, so partitioning is
	/// deterministic). This guards that contract.
	/// </summary>
	[TestFixture]
	public class ParallelUpdaterTests
	{
		private static ParticleSystemSettings MakeSettings(bool parallel)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 30f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(30f),
					StartSpeed = MinMaxCurve.FromConstants(1f, 3f),
					StartSize = MinMaxCurve.FromConstant(1f),
					StartRotation = MinMaxCurve.FromConstant(0f),
					StartColor = MinMaxGradient.White(),
					GravityModifier = MinMaxCurve.FromConstant(1f),
					SimulationSpace = ParticleSimulationSpace.World,
					MaxParticles = 5000,
					RandomSeed = 77u,
					FixedStepHz = 60,
					EmitterPosition = System.Numerics.Vector3.Zero,
					EmitterScale = 1f,
					ParallelUpdaters = parallel,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 5000) },
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Sphere, Radius = 1f, RadiusThickness = 1f, Scale = System.Numerics.Vector3.One },
				ColorOverLifetime = new ColorOverLifetimeSettings { Enabled = true, Gradient = MinMaxGradient.FromGradient(Gradient.White()) },
				SizeOverLifetime = new SizeOverLifetimeSettings { Enabled = true, Size = MinMaxCurve.FromCurve(FloatCurve.One()) },
				VelocityOverLifetime = new VelocityOverLifetimeSettings { Enabled = true, X = MinMaxCurve.FromConstant(0.1f) },
				Renderer = new RendererSettings { Enabled = false },
			};
		}

		[Test]
		public void Parallel_MatchesSerial_PerParticleState()
		{
			long serialHash = RunAndHash(parallel: false);
			long parallelHash = RunAndHash(parallel: true);

			Assert.That(parallelHash, Is.EqualTo(serialHash),
				"parallel updater path must produce identical per-particle state to serial");
		}

		private static long RunAndHash(bool parallel)
		{
			using (var instance = new ParticleSystemInstance(MakeSettings(parallel)))
			{
				instance.Play();
				long hash = unchecked((long)1469598103934665603UL);
				for (int i = 0; i < 30; i++)
				{
					instance.Tick(1f / 60f);
					unchecked
					{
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
	}
}
