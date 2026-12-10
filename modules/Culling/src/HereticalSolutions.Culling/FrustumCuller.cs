using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Frustum/distance/mask/volume culler over item sets. Two backends:
	/// <list type="bullet">
	/// <item>
	/// Linear fallback — classifies every element of an
	/// <see cref="IReadOnlyList{TItem}"/>; the right choice for small sets
	/// where a broadphase pays nothing.
	/// </item>
	/// <item>
	/// Indexed — one broadphase traversal of an
	/// <see cref="ISpatialIndex{TItem, AABB3, Vector3}"/> over the view
	/// envelope (frustum bounds intersected with the view distance band),
	/// then narrow-phase classification per candidate via
	/// <see cref="CullingOps.Classify"/>.
	/// </item>
	/// </list>
	/// </summary>
	/// <remarks>
	/// <para>
	/// Query paths are allocation-free after the first indexed cull has grown
	/// the internal traversal stack: visitors are structs passed by
	/// <c>ref</c>, the candidate visitor allocates nothing, and
	/// <see cref="StaticBVH{TItem, AABB3, Vector3, AABB3Ops}"/> indices are
	/// traversed through their flat node arrays with a culler-owned reusable
	/// stack instead of the per-query <c>Stack&lt;int&gt;</c> allocation of
	/// <c>StaticBVH.Query</c>.
	/// </para>
	/// <para>
	/// When no finite broadphase envelope exists (no frustum and no view
	/// distance band, or a degenerate frustum), the indexed overload falls
	/// back to a linear pass over the whole index contents.
	/// </para>
	/// </remarks>
	public sealed class FrustumCuller : ICuller
	{
		/// <summary>
		/// Shared instance. The culler keeps only per-query traversal scratch
		/// (a stack for the StaticBVH fast path) that is used and released
		/// inside each call, so a single instance is safe for any number of
		/// sequential culls; concurrent culls on different threads must use
		/// separate instances.
		/// </summary>
		public static readonly FrustumCuller Instance = new FrustumCuller();

		private readonly IVisibilityFilter[] _extraFilters;

		private int[] _bvhStack;
		private int _bvhStackIndex;

		/// <summary>
		/// Creates a culler applying the built-in filters plus
		/// <paramref name="extraFilters"/> (may be null or empty).
		/// </summary>
		public FrustumCuller(IVisibilityFilter[] extraFilters = null)
		{
			_extraFilters = extraFilters;
		}

		/// <summary>
		/// The extra visibility filters applied after the built-in chain.
		/// </summary>
		public IVisibilityFilter[] ExtraFilters => _extraFilters;

		#region Linear backend

		/// <inheritdoc/>
		public void Cull<TItem, TVisitor>(
			in CullingView view,
			IReadOnlyList<TItem> items,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			if (items == null)
			{
				throw new ArgumentNullException(nameof(items));
			}

			var adapter = new LinearVisitor<TItem, TVisitor>(visitor, view, _extraFilters);

			int count = items.Count;

			for (int i = 0; i < count; i++)
			{
				TItem item = items[i];

				if (!adapter.VisitItem(item, item.Bounds))
				{
					break;
				}
			}

			visitor = adapter.Inner;
		}

		#endregion

		#region Indexed backend

		/// <inheritdoc/>
		public void Cull<TItem, TVisitor>(
			in CullingView view,
			ISpatialIndex<TItem, AABB3, Vector3> index,
			ref TVisitor visitor)
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			if (index == null)
			{
				throw new ArgumentNullException(nameof(index));
			}

			var adapter = new IndexedVisitor<TItem, TVisitor>(visitor, view, _extraFilters);

			if (CullingOps.TryComputeBroadphaseBounds(in view, out AABB3 envelope))
			{
				if (index is StaticBVH<TItem, AABB3, Vector3, AABB3Ops> bvh)
				{
					// Fast path: the flat node array is traversed with a
					// reusable stack, so repeated culls allocate nothing.
					CullFlatBVH(bvh, in envelope, ref adapter);
				}
				else
				{
					var spatialAdapter =
						new SpatialAdapter<TItem, IndexedVisitor<TItem, TVisitor>>(adapter);

					index.Query(in envelope, ref spatialAdapter);

					adapter = spatialAdapter.Inner;
				}
			}
			else
			{
				CullAllLinear(index, ref adapter);
			}

			visitor = adapter.Inner;
		}

		/// <summary>
		/// No finite envelope: classify every indexed item linearly. Static
		/// indices expose their flat value arrays; anything else is scraped
		/// through one unbounded-bounds query (correct for LooseOctree3D,
		/// whose node geometry is computed from finite floats; a frustum
		/// envelope this large is never finite anyway, so this path only
		/// ever runs for views without a frustum).
		/// </summary>
		private static void CullAllLinear<TItem, TAdapter>(
			ISpatialIndex<TItem, AABB3, Vector3> index,
			ref TAdapter adapter)
			where TItem : ICullable
			where TAdapter : IIndexedAdapter<TItem>
		{
			if (index is StaticBVH<TItem, AABB3, Vector3, AABB3Ops> bvh)
			{
				TItem[] values = bvh.Values;
				AABB3[] bounds = bvh.ValueBounds;

				int count = bvh.Count;

				for (int i = 0; i < count; i++)
				{
					if (!adapter.VisitItem(values[i], bounds[i]))
					{
						return;
					}
				}

				return;
			}

			var all = new AABB3(
				new Vector3(-float.MaxValue),
				new Vector3(float.MaxValue));

			var spatialAdapter =
				new SpatialAdapter<TItem, TAdapter>(adapter);

			index.Query(in all, ref spatialAdapter);

			adapter = spatialAdapter.Inner;
		}

		/// <summary>
		/// Traverses the flat node array of a static BVH with a reusable
		/// culler-owned stack. Depth-first; candidates are visited when
		/// their leaf node and value bounds both intersect the envelope.
		/// </summary>
		private void CullFlatBVH<TItem, TAdapter>(
			StaticBVH<TItem, AABB3, Vector3, AABB3Ops> bvh,
			in AABB3 envelope,
			ref TAdapter adapter)
			where TItem : ICullable
			where TAdapter : IIndexedAdapter<TItem>
		{
			var nodes = bvh.Nodes;

			if (nodes.Length == 0)
			{
				return;
			}

			if (_bvhStackIndex != 0)
			{
				throw new InvalidOperationException(
					"[FrustumCuller] Re-entrant indexed cull detected on a shared culler instance. "
					+ "Use a separate FrustumCuller instance for culls started from within a visitor.");
			}

			TItem[] values = bvh.Values;
			AABB3[] valueBounds = bvh.ValueBounds;

			EnsureBvhStackCapacity(64);

			_bvhStack[_bvhStackIndex++] = 0;

			while (_bvhStackIndex > 0)
			{
				int nodeIndex = _bvhStack[--_bvhStackIndex];

				ref StaticBVH<TItem, AABB3, Vector3, AABB3Ops>.FlatNode node =
					ref nodes[nodeIndex];

				if (!node.Bounds.Intersects(in envelope))
				{
					continue;
				}

				if (node.IsLeaf)
				{
					int end = node.LeftOrValueStart + node.RightOrValueCount;

					for (int i = node.LeftOrValueStart; i < end; i++)
					{
						if (valueBounds[i].Intersects(in envelope)
							&& !adapter.VisitItem(values[i], valueBounds[i]))
						{
							// Early-out: unwind so the stack is reusable.
							_bvhStackIndex = 0;
							return;
						}
					}
				}
				else
				{
					EnsureBvhStackCapacity(_bvhStackIndex + 2);

					_bvhStack[_bvhStackIndex++] = node.LeftOrValueStart;
					_bvhStack[_bvhStackIndex++] = -node.RightOrValueCount;
				}
			}
		}

		private void EnsureBvhStackCapacity(int capacity)
		{
			if (_bvhStack == null)
			{
				_bvhStack = new int[System.Math.Max(64, capacity)];
			}
			else if (_bvhStack.Length < capacity)
			{
				Array.Resize(ref _bvhStack, System.Math.Max(_bvhStack.Length * 2, capacity));
			}
		}

		#endregion

		#region Visitors and adapters

		/// <summary>
		/// Candidate sink used by the indexed traversal paths.
		/// </summary>
		private interface IIndexedAdapter<TItem>
		{
			bool VisitItem(TItem item, in AABB3 bounds);
		}

		/// <summary>
		/// Linear-backend candidate sink: classifies and forwards.
		/// </summary>
		private struct LinearVisitor<TItem, TVisitor>
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			public TVisitor Inner;

			private readonly CullingView _view;
			private readonly IVisibilityFilter[] _extraFilters;

			public LinearVisitor(
				TVisitor inner,
				in CullingView view,
				IVisibilityFilter[] extraFilters)
			{
				Inner = inner;
				_view = view;
				_extraFilters = extraFilters;
			}

			public bool VisitItem(TItem item, in AABB3 bounds)
			{
				ECullClassification classification = CullingOps.Classify(
					in _view,
					item,
					in bounds,
					_extraFilters);

				return Inner.Visit(item, classification);
			}
		}

		/// <summary>
		/// Indexed-backend candidate sink: identical to the linear one (kept
		/// separate so the adapter chain stays monomorphic).
		/// </summary>
		private struct IndexedVisitor<TItem, TVisitor>
			: IIndexedAdapter<TItem>
			where TItem : ICullable
			where TVisitor : ICullVisitor<TItem>
		{
			public TVisitor Inner;

			private readonly CullingView _view;
			private readonly IVisibilityFilter[] _extraFilters;

			public IndexedVisitor(
				TVisitor inner,
				in CullingView view,
				IVisibilityFilter[] extraFilters)
			{
				Inner = inner;
				_view = view;
				_extraFilters = extraFilters;
			}

			public bool VisitItem(TItem item, in AABB3 bounds)
			{
				ECullClassification classification = CullingOps.Classify(
					in _view,
					item,
					in bounds,
					_extraFilters);

				return Inner.Visit(item, classification);
			}
		}

		/// <summary>
		/// Bridges a spatial-index broadphase query into a candidate sink.
		/// </summary>
		private struct SpatialAdapter<TItem, TAdapter>
			: ISpatialQueryVisitor<TItem, AABB3, Vector3>
			where TItem : ICullable
			where TAdapter : IIndexedAdapter<TItem>
		{
			public TAdapter Inner;

			public SpatialAdapter(TAdapter inner)
			{
				Inner = inner;
			}

			public bool Visit(TItem value, in AABB3 bounds)
			{
				return Inner.VisitItem(value, in bounds);
			}
		}

		#endregion
	}
}
