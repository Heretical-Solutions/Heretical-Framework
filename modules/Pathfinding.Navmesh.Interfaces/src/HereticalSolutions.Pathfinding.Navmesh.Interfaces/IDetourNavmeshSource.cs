using HereticalSolutions.Navmesh;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Capability of a baked navmesh to produce a queryable native navmesh.
	/// </summary>
	/// <remarks>
	/// <see cref="CreateQueryable"/> is called exactly once per bake or
	/// deserialize; the result is cached by the caller and shared by all queries.
	/// Implementations that cannot produce a queryable (pure data without native
	/// backing) must return an invalid <see cref="IQueryableNavmesh"/> rather
	/// than throwing.
	/// </remarks>
	public interface IDetourNavmeshSource
	{
		/// <summary>Builds the queryable native navmesh from this bake result.</summary>
		IQueryableNavmesh CreateQueryable();
	}
}