using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// CPU-expand path for <see cref="ParticleRenderMode.Mesh"/>: appends the source mesh's
	/// triangles transformed per particle (position / rotation / scale) into a reused scratch
	/// buffer. Unlike the billboard expander (fixed 4 verts/6 indices per particle), mesh mode
	/// has a variable vertex/index count per particle, so it uses its own scratch sized by the
	/// source mesh's geometry × alive count.
	///
	/// Source geometry is resolved through an <see cref="IParticleMeshProvider"/> (host driver)
	/// so the core stays engine-free. Allocation-free in steady state (geometric growth).
	/// </summary>
	public sealed unsafe class ParticleMeshExpander : IDisposable
	{
		private ParticleVertex* vertices;
		private uint* indices;
		private int vertexCapacity;
		private int indexCapacity;

		private int[] sortIndices;
		private float[] sortKeys;
		private int sortCapacity;

		public ParticleMeshExpander(int initialVertexCapacity = 256, int initialIndexCapacity = 384)
		{
			vertexCapacity = Math.Max(1, initialVertexCapacity);
			indexCapacity = Math.Max(1, initialIndexCapacity);
			vertices = (ParticleVertex*)Marshal.AllocHGlobal((IntPtr)((long)vertexCapacity * ParticleVertex.SizeInBytes));
			indices = (uint*)Marshal.AllocHGlobal((IntPtr)((long)indexCapacity * sizeof(uint)));
			sortIndices = new int[64];
			sortKeys = new float[64];
			sortCapacity = 64;
		}

		public IntPtr VerticesPointer
		{
			get { return (IntPtr)vertices; }
		}

		public IntPtr IndicesPointer
		{
			get { return (IntPtr)indices; }
		}

		/// <summary>
		/// Expand alive particles into the scratch using the given source mesh, and return a
		/// slice over it. Returns an empty slice when the mesh handle is invalid.
		/// </summary>
		public unsafe ParticleVertexSlice Expand(
			ParticlePool pool,
			in ParticleRenderContext ctx,
			in RendererSettings settings,
			IParticleMeshProvider meshProvider,
			ParticleSimulationSpace simulationSpace = ParticleSimulationSpace.World)
		{
			int count = pool.AliveCount;
			if (count == 0 || meshProvider == null)
				return EmptySlice();

			var mesh = meshProvider.GetMesh(settings.MeshHandle);
			if (mesh == null || mesh.Vertices.Length == 0 || mesh.Indices.Length == 0)
				return EmptySlice();

			int srcVertCount = mesh.Vertices.Length;
			int srcIndexCount = mesh.Indices.Length;

			EnsureVertexCapacity(count * srcVertCount);
			EnsureIndexCapacity(count * srcIndexCount);
			EnsureSortCapacity(count);

			// Sort (uses the same order helper as billboards).
			ParticleSortOrder.BuildOrder(pool, count, settings.SortMode, ctx, sortIndices, sortKeys);

			bool applyEmitterTransform = simulationSpace == ParticleSimulationSpace.Local;
			bool hasRotation3D = pool.HasField(ParticleFields.Rotation3D);

			int vertexCursor = 0;
			int indexCursor = 0;

			for (int n = 0; n < count; n++)
			{
				int i = sortIndices[n];

				Vector3 position = pool.GetVector3(i, ParticleFields.Position);
				float size = pool.GetScalar(i, ParticleFields.Size);
				Vector4 color = pool.GetVector4(i, ParticleFields.Color);

				// 3D orientation: use Rotation3D when present, else the 2D billboard Rotation
				// about +Z, else identity.
				Quaternion orientation = Quaternion.Identity;
				if (hasRotation3D)
				{
					Vector4 q = pool.GetVector4(i, ParticleFields.Rotation3D);
					orientation = new Quaternion(q.X, q.Y, q.Z, q.W);
				}
				else if (pool.HasField(ParticleFields.Rotation))
				{
					float rot = pool.GetScalar(i, ParticleFields.Rotation);
					orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rot);
				}

				if (applyEmitterTransform)
				{
					position = Vector3.Transform(position, ctx.EmitterLocalToWorld);
					float emitterScale = Math.Abs(ctx.EmitterLocalToWorld.M11);
					size *= emitterScale;
				}

				size = ClampSize(size, settings.MinParticleSize, settings.MaxParticleSize);

				// Append this particle's copy of the source mesh, transformed.
				uint baseVertex = (uint)vertexCursor;
				var srcVerts = mesh.Vertices;
				for (int sv = 0; sv < srcVertCount; sv++)
				{
					Vector3 local = srcVerts[sv] * size;
					Vector3 rotated = Vector3.Transform(local, orientation);
					Vector3 world = rotated + position;
					vertices[vertexCursor++] = new ParticleVertex(world, color, Vector2.Zero);
				}

				var srcIdx = mesh.Indices;
				for (int si = 0; si < srcIndexCount; si++)
					indices[indexCursor++] = baseVertex + (uint)srcIdx[si];
			}

			return new ParticleVertexSlice(
				(IntPtr)vertices,
				(IntPtr)indices,
				vertexCursor,
				indexCursor,
				ParticleVertex.SizeInBytes);
		}

		private unsafe ParticleVertexSlice EmptySlice()
		{
			return new ParticleVertexSlice(IntPtr.Zero, IntPtr.Zero, 0, 0, ParticleVertex.SizeInBytes);
		}

		private unsafe void EnsureVertexCapacity(int count)
		{
			if (count <= vertexCapacity)
				return;
			while (vertexCapacity < count)
				vertexCapacity *= 2;
			Marshal.FreeHGlobal((IntPtr)vertices);
			vertices = (ParticleVertex*)Marshal.AllocHGlobal((IntPtr)((long)vertexCapacity * ParticleVertex.SizeInBytes));
		}

		private unsafe void EnsureIndexCapacity(int count)
		{
			if (count <= indexCapacity)
				return;
			while (indexCapacity < count)
				indexCapacity *= 2;
			Marshal.FreeHGlobal((IntPtr)indices);
			indices = (uint*)Marshal.AllocHGlobal((IntPtr)((long)indexCapacity * sizeof(uint)));
		}

		private void EnsureSortCapacity(int count)
		{
			if (count <= sortCapacity)
				return;
			while (sortCapacity < count)
				sortCapacity *= 2;
			sortIndices = new int[sortCapacity];
			sortKeys = new float[sortCapacity];
		}

		private static float ClampSize(float size, float min, float max)
		{
			if (size < min) return min;
			if (size > max) return max;
			return size;
		}

		public unsafe void Dispose()
		{
			if (vertices != null)
			{
				Marshal.FreeHGlobal((IntPtr)vertices);
				vertices = null;
			}
			if (indices != null)
			{
				Marshal.FreeHGlobal((IntPtr)indices);
				indices = null;
			}
		}
	}
}
