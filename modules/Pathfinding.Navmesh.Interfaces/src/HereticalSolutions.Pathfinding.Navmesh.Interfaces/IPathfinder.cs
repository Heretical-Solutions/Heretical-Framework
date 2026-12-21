using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Stateless pathfinding service over a queryable navmesh.
	/// </summary>
	/// <remarks>
	/// Implementations hold no per-call mutable state — concurrent
	/// <see cref="FindPathAsync"/> calls are race-free, and status lives on the
	/// returned <see cref="IPathResult"/>, not on the finder.
	/// </remarks>
	public interface IPathfinder
	{
		/// <summary>Finds a path synchronously.</summary>
		IPathResult FindPath(PathRequest request, IQueryableNavmesh navmesh);

		/// <summary>
		/// Finds a path on a background thread. Cancellation is cooperative:
		/// a cancelled request throws <see cref="System.OperationCanceledException"/>.
		/// </summary>
		Task<IPathResult> FindPathAsync(
			PathRequest request,
			IQueryableNavmesh navmesh,
			CancellationToken cancellationToken = default);
	}
}