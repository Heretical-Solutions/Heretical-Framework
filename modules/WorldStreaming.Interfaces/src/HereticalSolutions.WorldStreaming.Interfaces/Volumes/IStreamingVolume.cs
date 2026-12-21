using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Query shape attached to an anchor: frustum, radius shell, AABB, or
	/// composite ("inside radius AND inside frustum"). Shapes come from the
	/// Volumes module, frusta from the Frustum module; this is the
	/// streaming-specific contract the orchestrator consumes (spec §4.1).
	/// </summary>
	/// <remarks>
	/// All bounds passed to the queries are in the same space as the volume
	/// (streaming space at the orchestrator boundary).
	/// </remarks>
	public interface IStreamingVolume
	{
		/// <summary>
		/// Conservative world-space axis-aligned bounds of the shape. Must
		/// contain every point the volume can intersect.
		/// </summary>
		AABB3 Bounds { get; }

		/// <summary>True when the volume intersects the box (coarse).</summary>
		bool Intersects(in AABB3 bounds);

		/// <summary>
		/// True when the volume fully contains the box (promotion
		/// decisions).
		/// </summary>
		bool FullyContains(in AABB3 bounds);

		/// <summary>
		/// Unsigned distance from the volume to the box: 0 when
		/// intersecting. Implementations may return a documented
		/// conservative overestimate where exact distance is impractical
		/// (frusta, CSG composites) — never an underestimate.
		/// </summary>
		float DistanceTo(in AABB3 bounds);
	}
}
