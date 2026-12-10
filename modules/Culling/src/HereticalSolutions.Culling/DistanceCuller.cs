namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Distance-band filter: applies mask, distance bands (view-wide and
	/// per-item) and extra visibility filters, but NOT the frustum and
	/// volume filters. Intended for consumers that only need radial
	/// culling (LOD/streaming metrics, AI activation radii) and as the
	/// reference implementation the differential tests compare
	/// <see cref="FrustumCuller"/> against.
	/// </summary>
	/// <remarks>
	/// Linear sets are scanned in order; indexed sets are queried with the
	/// view-position-centered band envelope when a finite view band exists,
	/// and linearly otherwise. Allocation-free after warmup, same as
	/// <see cref="FrustumCuller"/>.
	/// </remarks>
	public sealed class DistanceCuller : ICuller
	{
		/// <summary>
		/// Shared instance; see <see cref="FrustumCuller.Instance"/> for
		/// the threading contract.
		/// </summary>
		public static readonly DistanceCuller Instance = new DistanceCuller();

		private readonly FrustumCuller _inner;

		/// <summary>
		/// Creates a distance culler applying the built-in mask/distance
		/// filters plus <paramref name="extraFilters"/> (may be null).
		/// </summary>
		public DistanceCuller(IVisibilityFilter[] extraFilters = null)
		{
			_inner = new FrustumCuller(extraFilters);
		}

		/// <inheritdoc/>
		public void Cull<TItem, TVisitor>(
			in CullingView view,
			System.Collections.Generic.IReadOnlyList<TItem> items,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			var bandView = view.WithoutFrustum();

			_inner.Cull(in bandView, items, ref visitor);
		}

		/// <inheritdoc/>
		public void Cull<TItem, TVisitor>(
			in CullingView view,
			HereticalSolutions.SpacePartitioning.ISpatialIndex<TItem, HereticalSolutions.SpacePartitioning.AABB3, System.Numerics.Vector3> index,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			var bandView = view.WithoutFrustum();

			_inner.Cull(in bandView, index, ref visitor);
		}
	}
}
