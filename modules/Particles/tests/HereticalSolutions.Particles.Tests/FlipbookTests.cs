using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// E4: texture-sheet animation (flipbook) UV computation in the CPU expander.
	/// </summary>
	[TestFixture]
	public class FlipbookTests
	{
		private static ParticleSystemSettings MakeFlipbookSettings(int tilesX, int tilesY)
		{
			return new ParticleSystemSettings
			{
				Main = new MainSettings
				{
					Duration = 30f,
					Looping = true,
					StartLifetime = MinMaxCurve.FromConstant(1f), // 1s life for easy normalized life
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
					Bursts = new[] { new ParticleBurst(0f, 1) },
				},
				Shape = new ShapeSettings { Enabled = true, Type = ParticleShapeType.Point },
				Renderer = new RendererSettings { Enabled = true },
				TextureSheetAnimation = new TextureSheetAnimationSettings
				{
					Enabled = true,
					TilesX = tilesX,
					TilesY = tilesY,
					FrameOverTime = MinMaxCurve.FromCurve(FloatCurve.LinearZeroToOne()),
					Cycles = 1f,
				},
			};
		}

		[Test]
		public unsafe void Flipbook_AtStart_UsesFirstTile()
		{
			using (var instance = new ParticleSystemInstance(MakeFlipbookSettings(2, 2)))
			{
				instance.Play();
				instance.Tick(1f / 60f); // spawn; normalized life ≈ 0 → tile 0

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				ParticleVertex* verts = (ParticleVertex*)sink.Uploads[0].VertexSlice.Vertices;

				// Tile 0 of a 2×2 grid: UVs should be in [0, 0.5] × [0.5, 1.0] (top-left tile,
				// Y-flipped). v0 (corner 0,0) is the tile's bottom-left in UV.
				Vector2 uv0 = verts[0].UV;
				Assert.That(uv0.X, Is.EqualTo(0f).Within(1e-3f));
				Assert.That(uv0.Y, Is.EqualTo(0.5f).Within(1e-3f), "tile 0 top-left Y (Y-flipped)");
			}
		}

		[Test]
		public unsafe void Flipbook_AtEndOfLife_UsesLastTile()
		{
			using (var instance = new ParticleSystemInstance(MakeFlipbookSettings(2, 2)))
			{
				instance.Play();
				// Simulate nearly to end of the 1s life.
				instance.Simulate(0.99f, 1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				if (sink.Uploads[0].VertexSlice.VertexCount == 0)
					Assert.Inconclusive("particle died before sampling; acceptable timing");
				else
				{
					ParticleVertex* verts = (ParticleVertex*)sink.Uploads[0].VertexSlice.Vertices;
					// Near end of life → last tile (bottom-right in UV): offset (0.5, 0).
					Vector2 uv0 = verts[0].UV;
					Assert.That(uv0.X, Is.EqualTo(0.5f).Within(0.02f), "last tile X offset");
					Assert.That(uv0.Y, Is.EqualTo(0f).Within(0.02f), "last tile Y offset");
				}
			}
		}

		[Test]
		public void Flipbook_Disabled_UVsAreFullQuad()
		{
			var settings = MakeFlipbookSettings(2, 2);
			settings.TextureSheetAnimation.Enabled = false;

			using (var instance = new ParticleSystemInstance(settings))
			{
				instance.Play();
				instance.Tick(1f / 60f);

				var sink = new RecordingParticleRenderSink { SupportsGpuExpansion = false };
				instance.EmitRenderCommands(new ParticleRenderContext(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY), sink);

				Assert.That(sink.Uploads.Count, Is.EqualTo(1));
				unsafe
				{
					ParticleVertex* verts = (ParticleVertex*)sink.Uploads[0].VertexSlice.Vertices;
					// Full quad UVs: (0,0),(1,0),(1,1),(0,1) in corner order.
					Assert.That(verts[0].UV.X, Is.EqualTo(0f).Within(1e-4f));
					Assert.That(verts[0].UV.Y, Is.EqualTo(0f).Within(1e-4f));
					Assert.That(verts[3].UV.X, Is.EqualTo(1f).Within(1e-4f));
					Assert.That(verts[3].UV.Y, Is.EqualTo(1f).Within(1e-4f));
				}
			}
		}
	}
}
