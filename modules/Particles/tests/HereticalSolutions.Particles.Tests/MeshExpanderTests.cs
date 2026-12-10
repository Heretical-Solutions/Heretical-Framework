using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E3: mesh render mode — the CPU mesh expander appends the source mesh's triangles
	/// transformed per particle.
	/// </summary>
	[TestFixture]
	public class MeshExpanderTests
	{
		/// <summary>A minimal in-memory mesh: a single triangle.</summary>
		private sealed class TestMeshSource : IParticleMeshSource
		{
			private readonly Vector3[] vertices;
			private readonly int[] indices;

			public TestMeshSource(Vector3[] vertices, int[] indices)
			{
				this.vertices = vertices;
				this.indices = indices;
			}

			public System.ReadOnlySpan<Vector3> Vertices
			{
				get { return vertices; }
			}

			public System.ReadOnlySpan<int> Indices
			{
				get { return indices; }
			}
		}

		private sealed class TestMeshProvider : IParticleMeshProvider
		{
			private readonly IParticleMeshSource source;
			public TestMeshProvider(IParticleMeshSource source) { this.source = source; }
			public IParticleMeshSource GetMesh(int meshHandle)
			{
				return meshHandle == 1 ? source : null;
			}
		}

		private static ParticleSystemSettings MakeMeshSettings()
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
					MaxParticles = 8,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 2) }, // 2 particles
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings
				{
					Enabled = true,
					RenderMode = ParticleRenderMode.Mesh,
					MeshHandle = 1,
					MaxParticleSize = float.MaxValue,
				},
			};
		}

		[Test]
		public void MeshMode_AppendsSourceTrianglesPerParticle()
		{
			// Source: a single triangle.
			var meshSource = new TestMeshSource(
				new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY },
				new[] { 0, 1, 2 });
			var provider = new TestMeshProvider(meshSource);

			using (var instance = new ParticleSystemInstance(MakeMeshSettings()))
			{
				instance.MeshProvider = provider;
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(
					new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1), "one vertex stream upload");
				// 2 particles × 3 verts = 6 vertices; 2 particles × 3 indices = 6 indices.
				Assert.That(sink.Uploads[0].Count, Is.EqualTo(6), "2 particles × 3 verts");
				Assert.That(sink.Uploads[0].IndexCount, Is.EqualTo(6), "2 particles × 3 indices");
				Assert.That(sink.Draws.Count, Is.EqualTo(1));
				Assert.That(sink.Draws[0].RenderMode, Is.EqualTo(ParticleRenderMode.Mesh));
			}
		}

		[Test]
		public unsafe void MeshMode_TransformsVerticesByParticlePosition()
		{
			var meshSource = new TestMeshSource(
				new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY },
				new[] { 0, 1, 2 });
			var provider = new TestMeshProvider(meshSource);

			var settings = MakeMeshSettings();
			settings.Main.EmitterPosition = new Vector3(5f, 0f, 0f); // emitter at x=5, world space

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.MeshProvider = provider;
				instance.Play();
				instance.SetEmitterTransform(
					ParticleEmitterTransform.FromPosition(new Vector3(5f, 0f, 0f)));
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(
					new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads[0].Count, Is.GreaterThan(0));
				ParticleVertex* verts = (ParticleVertex*)sink.Uploads[0].VertexSlice.Vertices;

				// The first particle's first vertex should be near the emitter (x≈5), since
				// source vertex 0 is at origin and the particle sits at the emitter.
				Assert.That(verts[0].Position.X, Is.GreaterThan(4f),
					"mesh vertices should be translated to the particle's world position");
			}
		}

		[Test]
		public void MeshMode_InvalidMeshHandle_EmitsNothing()
		{
			var provider = new TestMeshProvider(null);

			using (var instance = new ParticleSystemInstance(MakeMeshSettings()))
			{
				instance.MeshProvider = provider;
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(
					new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(0), "invalid mesh handle → no draw");
				Assert.That(sink.Draws.Count, Is.EqualTo(0));
			}
		}
	}
}
