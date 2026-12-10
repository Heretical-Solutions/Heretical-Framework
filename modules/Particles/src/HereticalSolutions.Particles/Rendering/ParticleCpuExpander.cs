using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// CPU-expand path: turns alive particles into quads (4 vertices + 6 indices each)
	/// written into a reused scratch buffer. Supports all four render modes, pivot,
	/// billboard rotation, and stretched-billboard length/velocity scaling. Sorting is
	/// applied upstream via the draw order passed in.
	///
	/// Allocation-free in steady state (the scratch grows geometrically during warm-up
	/// only). Deterministic given the same pool state, camera and settings.
	/// </summary>
	public sealed class ParticleCpuExpander
	{
		private readonly ParticleVertexScratch scratch;

		public ParticleCpuExpander(int initialParticleCapacity = 64)
		{
			scratch = new ParticleVertexScratch(initialParticleCapacity);
		}

		/// <summary>The underlying scratch (for capacity introspection in tests).</summary>
		public ParticleVertexScratch Scratch
		{
			get { return scratch; }
		}

		/// <summary>
		/// Expand the pool's alive particles into the scratch and return a slice over it.
		/// <paramref name="simulationSpace"/> controls whether particle positions are
		/// transformed by <c>ctx.EmitterLocalToWorld</c> (local) or used as-is (world).
		/// </summary>
		public unsafe ParticleVertexSlice Expand(
			ParticlePool pool,
			in ParticleRenderContext ctx,
			in RendererSettings settings,
			ParticleSimulationSpace simulationSpace = ParticleSimulationSpace.World,
			in TextureSheetAnimationSettings textureSheet = default)
		{
			int count = pool.AliveCount;
			scratch.EnsureCapacity(count);

			// Draw order (identity unless a sort mode is set). For local-space systems we
			// sort in world space (post-transform) so depth order is correct for a moved
			// emitter — the transform is monotonic (TRS), so sorting local positions by
			// camera distance would be wrong once the emitter moves.
			bool applyEmitterTransform = simulationSpace == ParticleSimulationSpace.Local;

			ParticleSortOrder.BuildOrder(
				pool, count, settings.SortMode, ctx, scratch.SortIndices, scratch.SortKeys);

			ParticleVertex* vertices = scratch.Vertices;
			uint* indices = scratch.Indices;

			// Precompute the shared billboard basis. Unity uses a LEFT-handed coordinate
			// system, so the camera's right axis is cross(up, forward) — cross(forward, up)
			// yields the negated (mirrored) axis, which flips the quad's facing and makes
			// back-face culling drop half of each quad.
			Vector3 cameraRight = Vector3.Cross(ctx.CameraUp, ctx.CameraForward);
			if (cameraRight.LengthSquared() > 1e-12f)
				cameraRight = Vector3.Normalize(cameraRight);
			else
				cameraRight = Vector3.UnitX;

			Vector3 cameraUp = ctx.CameraUp;

			// Flipbook setup: precompute tile grid dimensions (per-particle UV transform is
			// computed in the loop from Age/Lifetime when the module is enabled).
			bool flipbook = textureSheet.Enabled && textureSheet.TilesX > 0 && textureSheet.TilesY > 0;
			float uvScaleX = 1f, uvScaleY = 1f;
			if (flipbook)
			{
				uvScaleX = 1f / textureSheet.TilesX;
				uvScaleY = 1f / textureSheet.TilesY;
			}

			int quadIndex = 0;
			for (int n = 0; n < count; n++)
			{
				int i = scratch.SortIndices[n];

				Vector3 position = pool.GetVector3(i, ParticleFields.Position);
				float size = pool.GetScalar(i, ParticleFields.Size);
				float rotation = pool.GetScalar(i, ParticleFields.Rotation);
				Vector4 color = pool.GetVector4(i, ParticleFields.Color);
				Vector3 velocity = pool.GetVector3(i, ParticleFields.Velocity);

				// Local-space systems store emitter-relative positions; transform to world
				// (and scale size/velocity-aligned length by the emitter's uniform scale).
				if (applyEmitterTransform)
				{
					position = Vector3.Transform(position, ctx.EmitterLocalToWorld);
					float emitterScale = Math.Abs(ctx.EmitterLocalToWorld.M11); // uniform X scale
					size *= emitterScale;
				}

				size = ClampSize(size, settings.MinParticleSize, settings.MaxParticleSize);

				Vector3 right;
				Vector3 up;
				float halfWidth = size * 0.5f;
				float halfHeight = size * 0.5f;

				switch (settings.RenderMode)
				{
					case ParticleRenderMode.HorizontalBillboard:
						// Flat on the XZ plane, facing +Y.
						right = Vector3.UnitX;
						up = Vector3.UnitZ;
						break;

					case ParticleRenderMode.VerticalBillboard:
					{
						// Upright quad rotating around world Y to face the camera.
						Vector3 toCamera = ctx.CameraPosition - position;
						toCamera.Y = 0f;
						if (toCamera.LengthSquared() > 1e-12f)
							toCamera = Vector3.Normalize(toCamera);
						else
							toCamera = Vector3.UnitZ;

						right = Vector3.Cross(Vector3.UnitY, toCamera);
						right = right.LengthSquared() > 1e-12f
							? Vector3.Normalize(right)
							: Vector3.UnitX;
						up = Vector3.UnitY;
						break;
					}

					case ParticleRenderMode.StretchedBillboard:
					{
						float speed = velocity.Length();
						if (speed < 1e-6f)
						{
							// No direction to stretch along — fall back to billboard.
							right = cameraRight;
							up = cameraUp;
							break;
						}

						Vector3 along = velocity / speed;
						float length = size * settings.LengthScale + speed * settings.VelocityScale;

						Vector3 viewDir = ctx.CameraPosition - position;
						if (viewDir.LengthSquared() > 1e-12f)
							viewDir = Vector3.Normalize(viewDir);
						else
							viewDir = Vector3.UnitZ;

						Vector3 perp = Vector3.Cross(along, viewDir);
						perp = perp.LengthSquared() > 1e-12f
							? Vector3.Normalize(perp)
							: cameraUp;

						halfWidth = size * 0.5f;
						halfHeight = length * 0.5f;
						right = perp;
						up = along;
						break;
					}

					case ParticleRenderMode.Billboard:
					default:
						right = cameraRight;
						up = cameraUp;
						break;
				}

				// 2D rotation of corner offsets in the quad plane.
				float cosR = (float)Math.Cos(rotation);
				float sinR = (float)Math.Sin(rotation);

				// Flipbook: compute this particle's tile UV offset from its normalized life.
				Vector2 uvOffset = Vector2.Zero;
				float uvSX = 1f, uvSY = 1f;
				if (flipbook)
				{
					float age = pool.GetScalar(i, ParticleFields.Age);
					float lifetime = pool.GetScalar(i, ParticleFields.Lifetime);
					float seed = pool.GetScalar(i, ParticleFields.RandomSeed);
					float lifeT = ParticleModuleUtility.NormalizedLife(age, lifetime);

					uvOffset = ComputeFlipbookOffset(textureSheet, lifeT, seed);
					uvSX = uvScaleX;
					uvSY = uvScaleY;
				}

				// Corners in (x, y) ∈ {(0,0), (1,0), (1,1), (0,1)} relative to pivot.
				WriteQuad(
					vertices, indices, quadIndex,
					position, right, up,
					halfWidth, halfHeight,
					settings.Pivot, cosR, sinR,
					color, uvOffset, uvSX, uvSY);

				quadIndex++;
			}

			return new ParticleVertexSlice(
				scratch.VerticesPointer,
				scratch.IndicesPointer,
				count * 4,
				count * 6,
				ParticleVertex.SizeInBytes);
		}

		private static unsafe void WriteQuad(
			ParticleVertex* vertices,
			uint* indices,
			int quadIndex,
			Vector3 center,
			Vector3 right,
			Vector3 up,
			float halfWidth,
			float halfHeight,
			Vector2 pivot,
			float cosR,
			float sinR,
			Vector4 color,
			Vector2 uvOffset,
			float uvScaleX,
			float uvScaleY)
		{
			int v = quadIndex * 4;
			int ii = quadIndex * 6;

			// Pivot maps (0..1) corner space so pivot=(0.5,0.5) is centered.
			// Offsets are in units of half-extents: x/y ∈ {0,1} → offset ∈ [-1, 1]
			// around (pivot*2 - 1).
			for (int corner = 0; corner < 4; corner++)
			{
				float cx = ((corner & 1) == 0) ? 0f : 1f;          // 0,1,1,0
				float cy = (corner < 2) ? 0f : 1f;                 // 0,0,1,1

				float ox = (cx - pivot.X) * 2f;
				float oy = (cy - pivot.Y) * 2f;

				// Rotate in the quad plane.
				float rx = ox * cosR - oy * sinR;
				float ry = ox * sinR + oy * cosR;

				Vector3 pos = center
					+ right * (rx * halfWidth)
					+ up * (ry * halfHeight);

				// Apply flipbook UV tiling: base corner UV → tile-scaled + offset.
				Vector2 uv = new Vector2(
					uvOffset.X + cx * uvScaleX,
					uvOffset.Y + cy * uvScaleY);

				vertices[v + corner] = new ParticleVertex(pos, color, uv);
			}

			// Winding: corners are stored 0=BL, 1=BR, 2=TL, 3=TR (right = cross(up, forward)).
			// The two triangles must be wound CONSISTENTLY, i.e. both front-facing. Sharing
			// the BL-TR diagonal gives (0,1,3) and (0,3,2); both have the same-facing normal.
			// The previous (0,1,2)/(2,3,0) pairing wound the second triangle the opposite way,
			// so back-face culling dropped it and each particle rendered as a notched "K".
			uint baseVertex = (uint)v;
			indices[ii + 0] = baseVertex + 0;
			indices[ii + 1] = baseVertex + 1;
			indices[ii + 2] = baseVertex + 3;
			indices[ii + 3] = baseVertex + 0;
			indices[ii + 4] = baseVertex + 3;
			indices[ii + 5] = baseVertex + 2;
		}

		private static float ClampSize(float size, float min, float max)
		{
			if (size < min) return min;
			if (size > max) return max;
			return size;
		}

		/// <summary>
		/// Compute the UV offset of a particle's flipbook tile. Frame progression comes from
		/// <c>FrameOverTime</c> (0..1 across the grid) × <c>Cycles</c>; the result wraps around
		/// the tile grid. Row order is top-to-bottom in UV space (Y flipped, matching Unity
		/// texture coordinates).
		/// </summary>
		private static Vector2 ComputeFlipbookOffset(
			in TextureSheetAnimationSettings settings, float lifeT, float seed)
		{
			float totalTiles = settings.TilesX * settings.TilesY;
			if (totalTiles < 1f)
				return Vector2.Zero;

			// Frame progression 0..1 across the grid, cycled.
			float frameT = MinMaxCurveEvaluator.Evaluate(settings.FrameOverTime, lifeT, seed);
			float wrapped = (frameT * settings.Cycles) % 1f;
			if (wrapped < 0f)
				wrapped += 1f;

			int tileIndex = (int)(wrapped * totalTiles);
			if (tileIndex >= (int)totalTiles)
				tileIndex = (int)totalTiles - 1;

			int tileX = tileIndex % settings.TilesX;
			int tileY = tileIndex / settings.TilesX;

			// UV origin is bottom-left; tile rows run top-to-bottom, so flip Y.
			float offsetX = tileX / (float)settings.TilesX;
			float offsetY = 1f - (tileY + 1) / (float)settings.TilesY;

			return new Vector2(offsetX, offsetY);
		}
	}
}
