namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Builds a navmesh from triangle geometry inside a volume.
	/// </summary>
	/// <remarks>
	/// Synchronous by design: callers that need it off the main thread wrap it in
	/// a task themselves. Implementations must be deterministic — identical inputs
	/// produce identical output buffers — and must not throw for empty or invalid
	/// sources (yield an invalid <see cref="INavmesh"/> instead).
	/// </remarks>
	public interface INavmeshBuilder
	{
		/// <summary>
		/// Voxelizes <paramref name="source"/> geometry within
		/// <paramref name="bounds"/> and returns the generated navmesh. Never
		/// returns null; check <see cref="INavmesh.IsValid"/>.
		/// </summary>
		INavmesh Build(
			NavmeshBounds bounds,
			INavmeshSettings settings,
			INavmeshGeometrySource source);
	}
}