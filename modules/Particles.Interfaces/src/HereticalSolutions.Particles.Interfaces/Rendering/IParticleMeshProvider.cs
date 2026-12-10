using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A read-only view of a source mesh's geometry for mesh-mode particle rendering.
	/// Provided by the host driver (e.g. a Unity mesh registry); the core reads it to
	/// append transformed triangles per particle.
	/// </summary>
	public interface IParticleMeshSource
	{
		/// <summary>Source mesh vertex positions (local space).</summary>
		ReadOnlySpan<Vector3> Vertices { get; }

		/// <summary>Source mesh triangle indices.</summary>
		ReadOnlySpan<int> Indices { get; }
	}

	/// <summary>
	/// Resolves a mesh handle (from renderer settings) into a readable mesh source.
	/// Implemented by the host driver's mesh registry.
	/// </summary>
	public interface IParticleMeshProvider
	{
		/// <summary>Get the mesh source for a handle, or null if the handle is invalid.</summary>
		IParticleMeshSource GetMesh(int meshHandle);
	}
}
