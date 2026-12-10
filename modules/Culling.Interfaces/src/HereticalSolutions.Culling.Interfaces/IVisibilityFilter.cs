using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Pluggable per-item visibility filter: the seam where a future
	/// occlusion-culling module (portal/PVS/depth reprojection results)
	/// registers without changing this module.
	/// </summary>
	/// <remarks>
	/// Filters are applied after the built-in mask/distance/frustum/volume
	/// chain, inside the same single traversal. A filter may only RESTRICT
	/// visibility (return <see cref="ECullClassification.Culled"/>) or
	/// downgrade it to <see cref="ECullClassification.Intersecting"/>; it
	/// must not upgrade a result (returning
	/// <see cref="ECullClassification.Visible"/> when
	/// <c>current</c> is less is ignored by the composition).
	/// Implementations must be allocation-free and thread-confined to the
	/// cull call.
	/// </remarks>
	public interface IVisibilityFilter
	{
		/// <summary>
		/// Refines the current classification of one item.
		/// </summary>
		/// <param name="view">The active cull parameters.</param>
		/// <param name="item">The candidate item.</param>
		/// <param name="bounds">
		/// World-space bounds of the item (re-read by the caller; supplied so
		/// the filter needs no second property access).
		/// </param>
		/// <param name="current">
		/// The classification produced by the built-in filters and every
		/// earlier filter in the chain. Guaranteed to be non-
		/// <see cref="ECullClassification.Culled"/> (the chain short-circuits).
		/// </param>
		/// <returns>
		/// The refined classification; never higher than
		/// <paramref name="current"/>.
		/// </returns>
		ECullClassification Filter(
			in CullingView view,
			ICullable item,
			in AABB3 bounds,
			ECullClassification current);
	}
}
