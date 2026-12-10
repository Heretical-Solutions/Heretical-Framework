using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	[TestFixture]
	public class RenderOutputTests
	{
		private static ParticleSystemSettings MakeSettings()
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 5f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(10f), // long-lived so nothing dies
					StartSpeed = MinMaxCurve.FromConstant(0f),     // stationary for geometry tests
					StartSize = MinMaxCurve.FromConstant(2f),
					StartRotation = MinMaxCurve.FromConstant(0f),
					StartColor = MinMaxGradient.White(),
					GravityModifier = MinMaxCurve.FromConstant(0f),
					SimulationSpace = ParticleSimulationSpace.Local,
					MaxParticles = 64,
					RandomSeed = 1u,
					FixedStepHz = 60,
					EmitterPosition = Vector3.Zero,
					EmitterScale = 1f,
				},
				Emission = new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(0f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new[] { new ParticleBurst(0f, 1) }, // exactly one particle at t=0
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings
				{
					Enabled = true,
					RenderMode = ParticleRenderMode.Billboard,
					SortMode = ParticleSortMode.None,
					MinParticleSize = 0f,
					MaxParticleSize = float.MaxValue,
					Pivot = new Vector2(0.5f, 0.5f),
				},
			};
		}

		private static ParticleRenderContext FrontCamera
		{
			get
			{
				// Camera at origin looking down +Z, up = +Y.
				return new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);
			}
		}

		[Test]
		public void CpuPath_ExpandsOneParticle_To4Verts6Indices()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				instance.Play();
				instance.Tick(1f / 60f); // spawn the burst

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(FrontCamera, sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				Assert.That(sink.Uploads[0].IsGpuPath, Is.False);
				Assert.That(sink.Uploads[0].Count, Is.EqualTo(4), "1 particle → 4 vertices");
				Assert.That(sink.Uploads[0].IndexCount, Is.EqualTo(6), "1 particle → 6 indices");
				Assert.That(sink.Draws.Count, Is.EqualTo(1));
				Assert.That(sink.Draws[0].ParticleCount, Is.EqualTo(1));
			}
		}

		[Test]
		public void GpuPath_EmitsParticleBuffer_NotVertexStream()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = true };
				instance.EmitRenderCommands(FrontCamera, sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				Assert.That(sink.Uploads[0].IsGpuPath, Is.True);
				Assert.That(sink.Uploads[0].Count, Is.EqualTo(1), "raw particle count");
				Assert.That(sink.Draws.Count, Is.EqualTo(1));
			}
		}

		[Test]
		public unsafe void BillboardQuad_ForKnownCamera_IsPlanarAndFacesCamera()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(FrontCamera, sink);

				// Read back the expanded quad. Particle at origin (point shape, zero speed).
				// Camera at origin too — degenerate, so move the particle: re-simulate with
				// an emitter offset instead.
			}

			// Use a direct pool + expander for precise placement.
			var settings = MakeSettings();
			settings.Main.EmitterPosition = new Vector3(0f, 0f, 10f);
			settings.Main.SimulationSpace = ParticleSimulationSpace.World;

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(FrontCamera, sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				ParticleVertex* verts = (ParticleVertex*)sink.Uploads[0].VertexSlice.Vertices;
				uint* idx = (uint*)sink.Uploads[0].VertexSlice.Indices;

				// All four vertices should lie on the z=10 plane, x/y = ±1 (size 2, pivot centered).
				for (int v = 0; v < 4; v++)
				{
					Assert.That(verts[v].Position.Z, Is.EqualTo(10f).Within(1e-3f), $"v{v} z");
					Assert.That(System.Math.Abs(verts[v].Position.X), Is.EqualTo(1f).Within(1e-3f), $"v{v} |x|");
					Assert.That(System.Math.Abs(verts[v].Position.Y), Is.EqualTo(1f).Within(1e-3f), $"v{v} |y|");
				}

				// Unity's front-face normal for a triangle wound (a,b,c) is
				// -cross(b-a, c-a) (left-handed rendering convention). It should point
				// toward the camera (-Z for a camera at the origin looking down +Z).
				Vector3 a = verts[idx[0]].Position;
				Vector3 b = verts[idx[1]].Position;
				Vector3 c = verts[idx[2]].Position;
				Vector3 frontNormal = Vector3.Normalize(Vector3.Cross(c - a, b - a));
				Assert.That(frontNormal.Z, Is.LessThan(0f), "billboard front face should face the camera (-Z)");
				Assert.That(
					Vector3.Dot(frontNormal, FrontCamera.CameraForward), Is.LessThan(0f),
					"billboard front face should oppose the camera's view direction");
			}
		}

		[Test]
		public unsafe void Indices_AreWoundAsTwoTriangles()
		{
			using (var instance = new ParticleSystemInstance(MakeSettings()))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(FrontCamera, sink);

				uint* idx = (uint*)sink.Uploads[0].VertexSlice.Indices;
				// Corners are stored 0=BL, 1=BR, 2=TL, 3=TR. Both triangles share the
				// BL-TR diagonal so they wind the same way (both front-facing):
				// (0,1,3) and (0,3,2).
				Assert.That(idx[0], Is.EqualTo(0u));
				Assert.That(idx[1], Is.EqualTo(1u));
				Assert.That(idx[2], Is.EqualTo(3u));
				Assert.That(idx[3], Is.EqualTo(0u));
				Assert.That(idx[4], Is.EqualTo(3u));
				Assert.That(idx[5], Is.EqualTo(2u));
			}
		}

		[Test]
		public void Sort_ByDepth_OrdersFarToNear()
		{
			// Three particles along +Z at different distances; verify draw order.
			var layout = new ParticleLayout(new[]
			{
				ParticleFields.Position, ParticleFields.Age,
			});

			using (var pool = new ParticlePool(layout, 8))
			{
				pool.TrySpawn(out var p0);
				pool.GetVector3(p0, ParticleFields.Position) = new Vector3(0f, 0f, 5f);
				pool.TrySpawn(out var p1);
				pool.GetVector3(p1, ParticleFields.Position) = new Vector3(0f, 0f, 50f);
				pool.TrySpawn(out var p2);
				pool.GetVector3(p2, ParticleFields.Position) = new Vector3(0f, 0f, 20f);

				var indices = new int[3];
				var keys = new float[3];
				ParticleSortOrder.BuildOrder(pool, 3, ParticleSortMode.ByDepth, FrontCamera, indices, keys);

				// Far-to-near: index 1 (z=50), then 2 (z=20), then 0 (z=5).
				Assert.That(indices[0], Is.EqualTo(1));
				Assert.That(indices[1], Is.EqualTo(2));
				Assert.That(indices[2], Is.EqualTo(0));
			}
		}

		[Test]
		public void Sort_ByAge_OldestInFront()
		{
			var layout = new ParticleLayout(new[]
			{
				ParticleFields.Position, ParticleFields.Age,
			});

			using (var pool = new ParticlePool(layout, 8))
			{
				pool.TrySpawn(out var p0);
				pool.GetScalar(p0, ParticleFields.Age) = 1f; // middle
				pool.TrySpawn(out var p1);
				pool.GetScalar(p1, ParticleFields.Age) = 5f; // oldest
				pool.TrySpawn(out var p2);
				pool.GetScalar(p2, ParticleFields.Age) = 0.2f; // youngest

				var indices = new int[3];
				var keys = new float[3];
				ParticleSortOrder.BuildOrder(pool, 3, ParticleSortMode.OldestInFront, FrontCamera, indices, keys);

				// Oldest first: index 1 (age 5), then 0 (age 1), then 2 (age 0.2).
				Assert.That(indices[0], Is.EqualTo(1));
				Assert.That(indices[1], Is.EqualTo(0));
				Assert.That(indices[2], Is.EqualTo(2));
			}
		}

		[Test]
		public void EmitRenderCommands_DoesNotAllocatePerParticle()
		{
			// Same invariant as the tick path: the CPU-expand emit must not allocate PER
			// PARTICLE. There is a known fixed ~40-byte-per-tick cost in the emitter tick
			// frame (particle-count-independent), so we assert the scaling invariant: per-tick
			// allocation at two very different alive counts stays equal and bounded.
			long allocSmall = MeasureEmitAlloc(rate: 100f);
			long allocLarge = MeasureEmitAlloc(rate: 2000f);

			long perTickSmall = allocSmall / 120;
			long perTickLarge = allocLarge / 120;

			Assert.That(perTickLarge, Is.EqualTo(perTickSmall).Within(1),
				$"emit-path allocation must not scale with particle count " +
				$"(low rate: {perTickSmall} B/tick, high rate: {perTickLarge} B/tick)");
		}

		private static long MeasureEmitAlloc(float rate)
		{
			var settings = MakeSettings();
			settings.Emission = new EmissionSettings
			{
				Enabled = true,
				RateOverTime = MinMaxCurve.FromConstant(rate),
				RateOverDistance = MinMaxCurve.FromConstant(0f),
				Bursts = new ParticleBurst[0],
			};

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				// Null sink: measure the production emit path, not a recording sink's List.
				var sink = NullParticleRenderSink.Instance;

				for (int i = 0; i < 120; i++)
				{
					instance.Tick(1f / 60f);
					instance.EmitRenderCommands(FrontCamera, sink);
				}

				long before = System.GC.GetAllocatedBytesForCurrentThread();
				for (int i = 0; i < 120; i++)
				{
					instance.Tick(1f / 60f);
					instance.EmitRenderCommands(FrontCamera, sink);
				}
				return System.GC.GetAllocatedBytesForCurrentThread() - before;
			}
		}

		[Test]
		public void RendererDisabled_EmitsNoCommands()
		{
			var settings = MakeSettings();
			settings.Renderer = new RendererSettings { Enabled = false };

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				for (int i = 0; i < 30; i++)
					instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink();
				instance.EmitRenderCommands(FrontCamera, sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(0));
				Assert.That(sink.Draws.Count, Is.EqualTo(0));
			}
		}

		[Test]
		public void NoAliveParticles_EmitsNoCommands()
		{
			var settings = MakeSettings();
			settings.Emission = new EmissionSettings
			{
				Enabled = true,
				RateOverTime = MinMaxCurve.FromConstant(0f),
				Bursts = new ParticleBurst[0],
			};

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink();
				instance.EmitRenderCommands(FrontCamera, sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(0));
				Assert.That(sink.Draws.Count, Is.EqualTo(0));
			}
		}
	}
}
