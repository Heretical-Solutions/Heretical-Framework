using UnityEngine;

namespace HereticalSolutions.Particles.Rendering.Unity
{
	/// <summary>
	/// CPU-expand render driver: consumes <see cref="IParticleRenderCommandBuffer"/>
	/// commands by filling a reused dynamic <see cref="Mesh"/> from the expanded
	/// vertex/index stream and drawing it with <see cref="Graphics.DrawMesh"/>.
	///
	/// This is the universal Unity path (works on Built-in and SRP). The GPU-expand
	/// path (structured buffer + instanced procedural draw) is a later additive variant
	/// gated behind a capability flag — <see cref="SupportsGpuExpansion"/> is false here.
	///
	/// The mesh buffers grow geometrically and are reused, so steady-state rendering
	/// allocates nothing.
	/// </summary>
	public sealed class UnityParticleMeshRenderer : IParticleRenderCommandBuffer, System.IDisposable
	{
		private readonly UnityParticleMaterialRegistry materials;

		// Reused CPU-side staging arrays (grown geometrically).
		private Vector3[] positions = new Vector3[0];
		private Color[] colors = new Color[0];
		private Vector2[] uvs = new Vector2[0];
		private int[] indices = new int[0];

		// Exact-sized arrays handed to the mesh property setters.
		private Vector3[] exactPositions = new Vector3[0];
		private Color[] exactColors = new Color[0];
		private Vector2[] exactUVs = new Vector2[0];
		private int[] exactIndices = new int[0];

		private Mesh mesh;
		private ParticleVertexSlice pendingSlice;
		private bool hasPendingSlice;
		private ParticleDrawCommand pendingDraw;
		private bool hasPendingDraw;

		/// <summary>The mesh holding the latest expanded particle geometry.</summary>
		public Mesh Mesh
		{
			get { return mesh; }
		}

		public bool SupportsGpuExpansion
		{
			get { return false; }
		}

		public UnityParticleMeshRenderer(UnityParticleMaterialRegistry materials)
		{
			this.materials = materials;

			mesh = new Mesh
			{
				name = "Particles.Mesh",
			};
			mesh.MarkDynamic();
		}

		/// <summary>This path consumes CPU-expanded vertex streams only.</summary>
		public void SetParticleBuffer(int slot, in ParticleBufferSlice slice)
		{
			// GPU-expand path is not supported by this driver; the core will not call
			// this because SupportsGpuExpansion is false.
		}

		public unsafe void SetVertexStream(int slot, in ParticleVertexSlice slice)
		{
			pendingSlice = slice;
			hasPendingSlice = true;
		}

		public void Draw(in ParticleDrawCommand command)
		{
			pendingDraw = command;
			hasPendingDraw = true;
		}

		/// <summary>
		/// Flush the latest commands into the mesh and draw it. Call once per frame from
		/// the host's render pump (after EmitRenderCommands).
		/// </summary>
		public void Render(Camera camera)
		{
			if (!hasPendingSlice || !hasPendingDraw)
				return;

			FillMesh(pendingSlice);

			var material = materials.ResolveMaterial(pendingDraw.MaterialHandle);
			var texture = materials.ResolveTexture(pendingDraw.TextureHandle);
			if (texture != null && material != null)
				material.mainTexture = texture;

			Graphics.DrawMesh(
				mesh,
				Matrix4x4.identity,
				material,
				0,      // default layer
				camera,
				0,      // submesh
				null,   // properties
				castShadows: UnityEngine.Rendering.ShadowCastingMode.Off,
				receiveShadows: false);

			hasPendingSlice = false;
			hasPendingDraw = false;
		}

		private unsafe void FillMesh(ParticleVertexSlice slice)
		{
			int vertexCount = slice.VertexCount;
			int indexCount = slice.IndexCount;

			EnsureVertexCapacity(vertexCount);
			EnsureIndexCapacity(indexCount);

			// Copy from the unmanaged slice into managed staging arrays.
			ParticleVertex* src = (ParticleVertex*)slice.Vertices;
			for (int i = 0; i < vertexCount; i++)
			{
				positions[i] = new Vector3(src[i].Position.X, src[i].Position.Y, src[i].Position.Z);
				colors[i] = new Color(src[i].Color.X, src[i].Color.Y, src[i].Color.Z, src[i].Color.W);
				uvs[i] = new Vector2(src[i].UV.X, src[i].UV.Y);
			}

			uint* srcIdx = (uint*)slice.Indices;
			for (int i = 0; i < indexCount; i++)
				indices[i] = (int)srcIdx[i];

			// Upload via the array PROPERTY setters (mesh.vertices/colors/uv/triangles),
			// copying through exact-sized temp arrays. ORDER MATTERS: Unity validates each
			// assignment against the mesh's current state — assigning a SMALLER vertices array
			// while triangles still reference larger indices throws "vertices too small", and
			// colors/uv must match vertices length. So: clear the index buffer first, then set
			// the vertex channels, then assign the new indices.
			EnsureExactArrays(vertexCount, indexCount);

			System.Array.Copy(positions, exactPositions, vertexCount);
			System.Array.Copy(colors, exactColors, vertexCount);
			System.Array.Copy(uvs, exactUVs, vertexCount);
			System.Array.Copy(indices, exactIndices, indexCount);

			// 1. Detach the old index buffer so the vertex-count change can't conflict.
			mesh.triangles = System.Array.Empty<int>();

			// 2. Vertex channels (all the same new size).
			mesh.vertices = exactPositions;
			mesh.colors = exactColors;
			mesh.uv = exactUVs;

			// 3. Index buffer referencing the (now correctly-sized) vertices.
			mesh.triangles = exactIndices;

			mesh.RecalculateBounds();
		}

		private void EnsureVertexCapacity(int count)
		{
			if (positions.Length >= count)
				return;

			int cap = NextPow2(count);
			positions = new Vector3[cap];
			colors = new Color[cap];
			uvs = new Vector2[cap];
		}

		private void EnsureIndexCapacity(int count)
		{
			if (indices.Length >= count)
				return;

			indices = new int[NextPow2(count)];
		}

		private void EnsureExactArrays(int vertexCount, int indexCount)
		{
			if (exactPositions.Length != vertexCount)
			{
				exactPositions = new Vector3[vertexCount];
				exactColors = new Color[vertexCount];
				exactUVs = new Vector2[vertexCount];
			}

			if (exactIndices.Length != indexCount)
				exactIndices = new int[indexCount];
		}

		private static int NextPow2(int v)
		{
			if (v < 1) return 1;
			v--;
			v |= v >> 1;
			v |= v >> 2;
			v |= v >> 4;
			v |= v >> 8;
			v |= v >> 16;
			return v + 1;
		}

		public void Dispose()
		{
			if (mesh != null)
			{
				if (Application.isPlaying)
					Object.Destroy(mesh);
				else
					Object.DestroyImmediate(mesh);

				mesh = null;
			}
		}
	}
}
