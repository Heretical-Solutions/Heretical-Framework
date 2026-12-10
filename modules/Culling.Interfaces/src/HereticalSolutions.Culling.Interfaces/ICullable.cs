using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Contract for a bounded, cullable thing: conservative world-space bounds
	/// plus the coarse per-item filters (layer mask, max view distance) that a
	/// <see cref="CullingView"/> is tested against.
	/// </summary>
	/// <remarks>
	/// Bounds must be CONSERVATIVE: they must contain every point of the
	/// represented object, so that a culler never produces false negatives.
	/// Bounds are re-read on every cull pass — implementations may move.
	/// </remarks>
	public interface ICullable
	{
		/// <summary>
		/// Conservative world-space axis-aligned bounds of the item.
		/// </summary>
		AABB3 Bounds { get; }

		/// <summary>
		/// Layer/category bitmask the item belongs to. The item passes the
		/// mask filter of a <see cref="CullingView"/> when
		/// <c>(view.CullingMask &amp; CullingMask) != 0</c>. Typically a
		/// single-bit mask (<c>1UL &lt;&lt; layer</c>).
		/// </summary>
		ulong CullingMask { get; }

		/// <summary>
		/// Per-item maximum view distance, in world units. When the distance
		/// from the view position to the closest point of
		/// <see cref="Bounds"/> exceeds this value the item is distance-culled.
		/// <see cref="float.PositiveInfinity"/> disables per-item distance
		/// culling; non-finite or negative values are also treated as
		/// unlimited. The item is additionally culled when it exceeds the
		/// view-wide <see cref="CullingView.MaxDistance"/> band — the
		/// effective maximum is the smaller of the two.
		/// </summary>
		float MaxViewDistance { get; }
	}
}
