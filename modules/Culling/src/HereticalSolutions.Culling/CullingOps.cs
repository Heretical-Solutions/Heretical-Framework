using System;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Shared built-in filter chain (mask, distance bands, frustum, volumes,
	/// extra visibility filters) and broadphase-envelope computation used by
	/// <see cref="FrustumCuller"/>, <see cref="DistanceCuller"/> and
	/// <see cref="CompositeVisibilityFilter"/>. One evaluation per candidate — this is
	/// the single pass every culler backend feeds.
	/// </summary>
	public static class CullingOps
	{
		/// <summary>
		/// Classifies one item against the full filter chain of
		/// <paramref name="view"/> followed by <paramref name="extraFilters"/>.
		/// Evaluation order is cheapest-first with short-circuiting: mask,
		/// distance bands, frustum, volumes, then extra filters in list
		/// order. Once an item is <see cref="ECullClassification.Culled"/> no
		/// further filter runs.
		/// </summary>
		/// <param name="view">The cull parameters.</param>
		/// <param name="item">The item.</param>
		/// <param name="bounds">
		/// World-space bounds of the item (already fetched by the caller).
		/// </param>
		/// <param name="extraFilters">
		/// Additional visibility filters (may be null or empty).
		/// </param>
		/// <returns>The combined classification.</returns>
		public static ECullClassification Classify(
			in CullingView view,
			ICullable item,
			in AABB3 bounds,
			IVisibilityFilter[] extraFilters)
		{
			// Mask.
			if ((item.CullingMask & view.CullingMask) == 0UL)
			{
				return ECullClassification.Culled;
			}

			// Distance bands (item band AND view band).
			float effectiveMax = EffectiveMaxDistance(view.MaxDistance, item.MaxViewDistance);

			if (effectiveMax < float.PositiveInfinity)
			{
				float distanceSq = SquaredDistanceToAABB(view.ViewPosition, in bounds);

				if (distanceSq > effectiveMax * effectiveMax)
				{
					return ECullClassification.Culled;
				}
			}

			ECullClassification result = ECullClassification.Visible;

			// Frustum.
			if (view.HasFrustum)
			{
				switch (FrustumQueries.ClassifyAABB(in view.Frustum, in bounds))
				{
					case EFrustumClassification.Outside:
						return ECullClassification.Culled;

					case EFrustumClassification.Intersecting:
						result = ECullClassification.Intersecting;
						break;
				}
			}

			// Volumes (AND-composed inclusion regions).
			var volumes = view.Volumes;

			if (volumes != null)
			{
				for (int i = 0; i < volumes.Count; i++)
				{
					switch (volumes[i].Classify(in bounds))
					{
						case EVolumeClassification.Outside:
							return ECullClassification.Culled;

						case EVolumeClassification.Intersecting:
							result = ECullClassification.Intersecting;
							break;
					}
				}
			}

			// Extra filters (the occlusion seam).
			if (extraFilters != null)
			{
				for (int i = 0; i < extraFilters.Length; i++)
				{
					result = extraFilters[i].Filter(in view, item, in bounds, result);

					if (result == ECullClassification.Culled)
					{
						return ECullClassification.Culled;
					}
				}
			}

			return result;
		}

		/// <summary>
		/// The effective far distance for an item: the smaller of the
		/// view-wide band and the item's own band. Non-finite or negative
		/// values are treated as unlimited (no band).
		/// </summary>
		public static float EffectiveMaxDistance(float viewMax, float itemMax)
		{
			if (float.IsNaN(viewMax) || viewMax < 0f)
			{
				viewMax = float.PositiveInfinity;
			}

			if (float.IsNaN(itemMax) || itemMax < 0f)
			{
				itemMax = float.PositiveInfinity;
			}

			return viewMax < itemMax ? viewMax : itemMax;
		}

		/// <summary>
		/// Squared distance from a point to the closest point of a box
		/// (zero when the point is inside). Conservative for distance
		/// culling: an item is only culled when even its nearest point is
		/// beyond the band.
		/// </summary>
		public static float SquaredDistanceToAABB(Vector3 point, in AABB3 bounds)
		{
			float dx = MathF.Max(bounds.Min.X - point.X, MathF.Max(0f, point.X - bounds.Max.X));
			float dy = MathF.Max(bounds.Min.Y - point.Y, MathF.Max(0f, point.Y - bounds.Max.Y));
			float dz = MathF.Max(bounds.Min.Z - point.Z, MathF.Max(0f, point.Z - bounds.Max.Z));

			return dx * dx + dy * dy + dz * dz;
		}

		/// <summary>
		/// Computes the broadphase query envelope for a view: the bounding
		/// box of the frustum corners, intersected with the view-position-
		/// centered distance-band box when a finite view band is set.
		/// </summary>
		/// <returns>
		/// False when no finite envelope exists (no frustum, or a degenerate
		/// frustum with no well-defined corners, and no finite view band).
		/// Callers must then fall back to an all-items traversal.
		/// </returns>
		public static bool TryComputeBroadphaseBounds(in CullingView view, out AABB3 envelope)
		{
			bool hasEnvelope = false;
			envelope = default;

			if (view.HasFrustum
				&& TryComputeFrustumBounds(in view.Frustum, out envelope))
			{
				hasEnvelope = true;
			}

			float band = view.MaxDistance;

			if (!float.IsNaN(band)
				&& band >= 0f
				&& band < float.PositiveInfinity)
			{
				// The band box is centered on the view position, so finite
				// view positions always produce a finite box here.
				var bandBox = new AABB3(
					view.ViewPosition - new Vector3(band),
					view.ViewPosition + new Vector3(band));

				envelope = hasEnvelope && TryIntersect(in envelope, in bandBox, out AABB3 clipped)
					? clipped
					: bandBox;

				hasEnvelope = true;
			}

			return hasEnvelope;
		}

		/// <summary>
		/// Bounding box of the eight frustum corners. Returns false for
		/// degenerate frusta (near-parallel meeting planes, e.g. an infinite
		/// far plane).
		/// </summary>
		public static bool TryComputeFrustumBounds(in Frustum3 frustum, out AABB3 bounds)
		{
			Vector3 min;
			Vector3 max;

			bool valid = FrustumOperations.TryIntersectPlanes(
				in frustum.Near, in frustum.Bottom, in frustum.Left, out min);

			max = min;

			Accumulate(in frustum.Near, in frustum.Bottom, in frustum.Right, ref min, ref max, ref valid);
			Accumulate(in frustum.Near, in frustum.Top, in frustum.Right, ref min, ref max, ref valid);
			Accumulate(in frustum.Near, in frustum.Top, in frustum.Left, ref min, ref max, ref valid);
			Accumulate(in frustum.Far, in frustum.Bottom, in frustum.Left, ref min, ref max, ref valid);
			Accumulate(in frustum.Far, in frustum.Bottom, in frustum.Right, ref min, ref max, ref valid);
			Accumulate(in frustum.Far, in frustum.Top, in frustum.Right, ref min, ref max, ref valid);
			Accumulate(in frustum.Far, in frustum.Top, in frustum.Left, ref min, ref max, ref valid);

			if (!valid)
			{
				bounds = default;
				return false;
			}

			bounds = new AABB3(min, max);
			return true;
		}

		/// <summary>
		/// Intersection of two boxes. False when they are disjoint.
		/// </summary>
		public static bool TryIntersect(in AABB3 a, in AABB3 b, out AABB3 intersection)
		{
			Vector3 min = Vector3.Max(a.Min, b.Min);
			Vector3 max = Vector3.Min(a.Max, b.Max);

			if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
			{
				intersection = default;
				return false;
			}

			intersection = new AABB3(min, max);
			return true;
		}

		private static void Accumulate(
			in Plane3 a,
			in Plane3 b,
			in Plane3 c,
			ref Vector3 min,
			ref Vector3 max,
			ref bool valid)
		{
			if (FrustumOperations.TryIntersectPlanes(in a, in b, in c, out Vector3 corner))
			{
				min = Vector3.Min(min, corner);
				max = Vector3.Max(max, corner);
			}
			else
			{
				valid = false;
			}
		}
	}
}
