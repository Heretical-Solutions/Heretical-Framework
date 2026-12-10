using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A CPU-expanded vertex/index stream handed to the driver for upload.
	/// Vertices are <see cref="ParticleVertex"/>[VertexCount]; indices are
	/// <see cref="uint"/>[IndexCount] (6 per quad: 0,1,2,2,3,0; front face points
	/// toward the camera for the built-in expansions — drivers flip winding only if
	/// their rasterizer convention requires it).
	/// Memory is owned by the emitting instance and valid only until its next
	/// EmitRenderCommands call.
	/// </summary>
	public readonly struct ParticleVertexSlice
	{
		/// <summary>Pointer to the vertex block (<see cref="ParticleVertex"/> array).</summary>
		public readonly IntPtr Vertices;

		/// <summary>Pointer to the index block (<see cref="uint"/> array).</summary>
		public readonly IntPtr Indices;

		/// <summary>Number of vertices (4 per drawn particle).</summary>
		public readonly int VertexCount;

		/// <summary>Number of indices (6 per drawn particle).</summary>
		public readonly int IndexCount;

		/// <summary>Vertex stride in bytes (<see cref="ParticleVertex.SizeInBytes"/>).</summary>
		public readonly int VertexStride;

		public ParticleVertexSlice(
			IntPtr vertices,
			IntPtr indices,
			int vertexCount,
			int indexCount,
			int vertexStride)
		{
			Vertices = vertices;
			Indices = indices;
			VertexCount = vertexCount;
			IndexCount = indexCount;
			VertexStride = vertexStride;
		}
	}
}
