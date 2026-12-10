using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// A visibility policy: given a <see cref="CullingView"/> and an item
	/// set (linear list or spatial index), visits every CANDIDATE item with
	/// its combined classification. One pass, all filters: broadphase
	/// candidates are traversed exactly once and the full filter chain
	/// (mask, distance bands, frustum, volumes, extra visibility filters)
	/// is applied per candidate.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Candidate contract: for the linear overload every list item is a
	/// candidate and is visited exactly once. For the indexed overload only
	/// items whose bounds intersect the view's broadphase envelope are
	/// candidates — items outside the envelope are implicitly culled and
	/// NOT visited (enumerating them would defeat the broadphase; consumers
	/// tracking membership, like <see cref="ICullingGroup"/>, treat
	/// non-reported members as culled).
	/// </para>
	/// <para>
	/// Query paths are allocation-free: results flow through the
	/// <see cref="ICullVisitor{TItem}"/> struct-callback pattern — no LINQ,
	/// no closures, no per-call buffers on hot paths.
	/// </para>
	/// </remarks>
	public interface ICuller
	{
		/// <summary>
		/// Classifies every item of a linear set against the view.
		/// </summary>
		/// <typeparam name="TItem">Cullable item type.</typeparam>
		/// <typeparam name="TVisitor">Visitor struct receiving results.</typeparam>
		/// <param name="view">The cull parameters.</param>
		/// <param name="items">The items to classify (must not be null).</param>
		/// <param name="visitor">
		/// Result sink; return false from
		/// <see cref="ICullVisitor{TItem}.Visit"/> to early-out.
		/// </param>
		void Cull<TItem, TVisitor>(
			in CullingView view,
			System.Collections.Generic.IReadOnlyList<TItem> items,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>;

		/// <summary>
		/// Classifies the items of a spatial index against the view. The
		/// index is traversed once with a broadphase envelope covering the
		/// view (frustum bounds intersected with the view-wide distance
		/// band); narrow-phase classification happens per candidate. Items
		/// whose bounds do not intersect the envelope are implicitly culled
		/// and are NOT reported to the visitor.
		/// </summary>
		/// <typeparam name="TItem">Cullable item type.</typeparam>
		/// <typeparam name="TVisitor">Visitor struct receiving results.</typeparam>
		/// <param name="view">The cull parameters.</param>
		/// <param name="index">
		/// Spatial index over the items (e.g. LooseOctree3D for dynamic sets,
		/// StaticBVH for static manifests). Indexed bounds are assumed to
		/// match <see cref="ICullable.Bounds"/>.
		/// </param>
		/// <param name="visitor">
		/// Result sink; return false from
		/// <see cref="ICullVisitor{TItem}.Visit"/> to early-out.
		/// </param>
		void Cull<TItem, TVisitor>(
			in CullingView view,
			ISpatialIndex<TItem, AABB3, System.Numerics.Vector3> index,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>;
	}
}
