using System;
using System.Numerics;
using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Classification and distance queries against a <see cref="Frustum3"/>.
	/// </summary>
	/// <remarks>
	/// All classification queries are conservative: a volume that may be even
	/// partially visible is NEVER classified as
	/// <see cref="EFrustumClassification.Outside"/> (no false negatives).
	/// Classifying a fully-outside volume as
	/// <see cref="EFrustumClassification.Intersecting"/> (false positive) is
	/// allowed — both the AABB and OBB plane tests are conservative
	/// supersets that may report Intersecting for some fully-outside boxes.
	/// All queries are allocation-free.
	/// </remarks>
	public static class FrustumQueries
	{
		private const float CANDIDATE_CONTAINMENT_EPSILON = 1e-5f;

		#region Point

		/// <summary>
		/// Classifies a point: Inside when it lies on the positive side of
		/// (or on) every plane, Outside otherwise. Points are never
		/// Intersecting.
		/// </summary>
		public static EFrustumClassification ClassifyPoint(
			in Frustum3 frustum,
			Vector3 point)
		{
			if (frustum.Left.SignedDistanceTo(point) < 0f
				|| frustum.Right.SignedDistanceTo(point) < 0f
				|| frustum.Bottom.SignedDistanceTo(point) < 0f
				|| frustum.Top.SignedDistanceTo(point) < 0f
				|| frustum.Near.SignedDistanceTo(point) < 0f
				|| frustum.Far.SignedDistanceTo(point) < 0f)
			{
				return EFrustumClassification.Outside;
			}

			return EFrustumClassification.Inside;
		}

		/// <summary>
		/// True when the point lies inside or on the frustum boundary.
		/// </summary>
		public static bool ContainsPoint(in Frustum3 frustum, Vector3 point)
		{
			return ClassifyPoint(in frustum, point) != EFrustumClassification.Outside;
		}

		#endregion

		#region Sphere

		/// <summary>
		/// Classifies a sphere. Exact test: signed distance of the center
		/// against each plane compared to the radius.
		/// </summary>
		public static EFrustumClassification ClassifySphere(
			in Frustum3 frustum,
			Vector3 center,
			float radius)
		{
			bool intersecting = false;

			float distance;

			distance = frustum.Left.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			distance = frustum.Right.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			distance = frustum.Bottom.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			distance = frustum.Top.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			distance = frustum.Near.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			distance = frustum.Far.SignedDistanceTo(center);
			if (distance < -radius) return EFrustumClassification.Outside;
			if (distance < radius) intersecting = true;

			return intersecting
				? EFrustumClassification.Intersecting
				: EFrustumClassification.Inside;
		}

		#endregion

		#region AABB3

		/// <summary>
		/// Classifies an axis-aligned box using the p-vertex / n-vertex test:
		/// for each plane, the p-vertex is the box corner farthest along the
		/// plane normal and the n-vertex the corner farthest against it.
		/// If the p-vertex is outside, the whole box is outside; if the
		/// n-vertex is inside, the whole box is inside that plane. Passing all
		/// six plane tests is conservative, not an exact frustum/box intersection
		/// test: a fully-outside box may be reported as Intersecting.
		/// </summary>
		public static EFrustumClassification ClassifyAABB(
			in Frustum3 frustum,
			in AABB3 bounds)
		{
			bool intersecting = false;

			if (ClassifyAABBAgainstPlane(in frustum.Left, in bounds, ref intersecting)
				|| ClassifyAABBAgainstPlane(in frustum.Right, in bounds, ref intersecting)
				|| ClassifyAABBAgainstPlane(in frustum.Bottom, in bounds, ref intersecting)
				|| ClassifyAABBAgainstPlane(in frustum.Top, in bounds, ref intersecting)
				|| ClassifyAABBAgainstPlane(in frustum.Near, in bounds, ref intersecting)
				|| ClassifyAABBAgainstPlane(in frustum.Far, in bounds, ref intersecting))
			{
				return EFrustumClassification.Outside;
			}

			return intersecting
				? EFrustumClassification.Intersecting
				: EFrustumClassification.Inside;
		}

		/// <summary>
		/// Tests the box against one plane. Returns true when the box is
		/// fully outside the plane (frustum-outside); sets
		/// <paramref name="intersecting"/> when the box straddles the plane.
		/// </summary>
		private static bool ClassifyAABBAgainstPlane(
			in Plane3 plane,
			in AABB3 bounds,
			ref bool intersecting)
		{
			Vector3 normal = plane.Normal;

			// P-vertex: corner farthest along the normal.
			Vector3 pVertex = new Vector3(
				normal.X >= 0f ? bounds.Max.X : bounds.Min.X,
				normal.Y >= 0f ? bounds.Max.Y : bounds.Min.Y,
				normal.Z >= 0f ? bounds.Max.Z : bounds.Min.Z);

			if (plane.SignedDistanceTo(pVertex) < 0f)
			{
				return true;
			}

			// N-vertex: corner farthest against the normal.
			Vector3 nVertex = new Vector3(
				normal.X >= 0f ? bounds.Min.X : bounds.Max.X,
				normal.Y >= 0f ? bounds.Min.Y : bounds.Max.Y,
				normal.Z >= 0f ? bounds.Min.Z : bounds.Max.Z);

			if (plane.SignedDistanceTo(nVertex) < 0f)
			{
				intersecting = true;
			}

			return false;
		}

		#endregion

		#region OBB

		/// <summary>
		/// Classifies an oriented box given by its center, half extents and
		/// orientation (box-local axes are the rotated world axes).
		/// </summary>
		/// <remarks>
		/// Plane test via the projected radius:
		/// <c>r = ex*|dot(n, ax)| + ey*|dot(n, ay)| + ez*|dot(n, az)|</c>.
		/// This is a necessary-but-not-sufficient outside test for OBBs
		/// (the frustum-vs-OBB separating axis set includes edge cross
		/// products this test omits), so it may report Intersecting for some
		/// fully-outside boxes — never Outside for a visible one.
		/// </remarks>
		public static EFrustumClassification ClassifyOBB(
			in Frustum3 frustum,
			Vector3 center,
			Vector3 halfExtents,
			Quaternion orientation)
		{
			Vector3 axisX = Vector3.Transform(Vector3.UnitX, orientation);
			Vector3 axisY = Vector3.Transform(Vector3.UnitY, orientation);
			Vector3 axisZ = Vector3.Transform(Vector3.UnitZ, orientation);

			return ClassifyOBB(
				in frustum,
				center,
				halfExtents,
				axisX,
				axisY,
				axisZ);
		}

		/// <summary>
		/// Classifies an oriented box given by its center, half extents and
		/// orthonormal box axes in world space.
		/// </summary>
		public static EFrustumClassification ClassifyOBB(
			in Frustum3 frustum,
			Vector3 center,
			Vector3 halfExtents,
			Vector3 axisX,
			Vector3 axisY,
			Vector3 axisZ)
		{
			bool intersecting = false;

			if (ClassifyOBBAgainstPlane(in frustum.Left, center, halfExtents, axisX, axisY, axisZ, ref intersecting)
				|| ClassifyOBBAgainstPlane(in frustum.Right, center, halfExtents, axisX, axisY, axisZ, ref intersecting)
				|| ClassifyOBBAgainstPlane(in frustum.Bottom, center, halfExtents, axisX, axisY, axisZ, ref intersecting)
				|| ClassifyOBBAgainstPlane(in frustum.Top, center, halfExtents, axisX, axisY, axisZ, ref intersecting)
				|| ClassifyOBBAgainstPlane(in frustum.Near, center, halfExtents, axisX, axisY, axisZ, ref intersecting)
				|| ClassifyOBBAgainstPlane(in frustum.Far, center, halfExtents, axisX, axisY, axisZ, ref intersecting))
			{
				return EFrustumClassification.Outside;
			}

			return intersecting
				? EFrustumClassification.Intersecting
				: EFrustumClassification.Inside;
		}

		private static bool ClassifyOBBAgainstPlane(
			in Plane3 plane,
			Vector3 center,
			Vector3 halfExtents,
			Vector3 axisX,
			Vector3 axisY,
			Vector3 axisZ,
			ref bool intersecting)
		{
			Vector3 normal = plane.Normal;

			// Projected radius of the box onto the plane normal.
			float projectedRadius =
				halfExtents.X * MathF.Abs(Vector3.Dot(normal, axisX))
				+ halfExtents.Y * MathF.Abs(Vector3.Dot(normal, axisY))
				+ halfExtents.Z * MathF.Abs(Vector3.Dot(normal, axisZ));

			float distance = plane.SignedDistanceTo(center);

			if (distance < -projectedRadius)
			{
				return true;
			}

			if (distance < projectedRadius)
			{
				intersecting = true;
			}

			return false;
		}

		#endregion

		#region Distances and closest points

		/// <summary>
		/// Signed distance of the point to a frustum plane. Positive inside.
		/// </summary>
		public static float SignedDistanceToPlane(
			in Frustum3 frustum,
			EFrustumPlane plane,
			Vector3 point)
		{
			return frustum[plane].SignedDistanceTo(point);
		}

		/// <summary>
		/// Writes the signed distances of the point to all six planes into
		/// <paramref name="destination"/> in <see cref="EFrustumPlane"/>
		/// order. Allocation-free.
		/// </summary>
		public static void SignedDistancesToPlanes(
			in Frustum3 frustum,
			Vector3 point,
			float[] destination)
		{
			destination[0] = frustum.Left.SignedDistanceTo(point);
			destination[1] = frustum.Right.SignedDistanceTo(point);
			destination[2] = frustum.Bottom.SignedDistanceTo(point);
			destination[3] = frustum.Top.SignedDistanceTo(point);
			destination[4] = frustum.Near.SignedDistanceTo(point);
			destination[5] = frustum.Far.SignedDistanceTo(point);
		}

		/// <summary>
		/// The smallest signed distance of the point to any frustum plane.
		/// Positive when inside, zero on the boundary, negative when outside;
		/// its magnitude then underestimates the true distance to the frustum
		/// volume (distance to the nearest plane, not to the solid).
		/// </summary>
		public static float MinSignedDistance(in Frustum3 frustum, Vector3 point)
		{
			float min = frustum.Left.SignedDistanceTo(point);

			min = Min(min, frustum.Right.SignedDistanceTo(point));
			min = Min(min, frustum.Bottom.SignedDistanceTo(point));
			min = Min(min, frustum.Top.SignedDistanceTo(point));
			min = Min(min, frustum.Near.SignedDistanceTo(point));
			min = Min(min, frustum.Far.SignedDistanceTo(point));

			return min;
		}

		/// <summary>
		/// The point of a valid normalized finite frustum closest to
		/// <paramref name="point"/>. An inside point is returned unchanged;
		/// otherwise bounded face, edge-line, and vertex candidate enumeration
		/// finds the exact Euclidean minimum without managed allocations.
		/// Degenerate or empty plane sets retain the conservative two-pass
		/// projection fallback.
		/// </summary>
		public static Vector3 ClosestPoint(in Frustum3 frustum, Vector3 point)
		{
			if (ContainsPoint(in frustum, point))
			{
				return point;
			}

			Vector3 best = Vector3.Zero;
			float bestDistanceSquared = float.PositiveInfinity;
			bool found = false;

			// Evaluate six face projections and 15 edge-line projections,
			// followed by all 20 vertex candidates below.
			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				Plane3 plane = frustum[(EFrustumPlane)i];
				Vector3 candidate = plane.ClosestPoint(point);

				ConsiderCandidate(
					in frustum,
					point,
					candidate,
					ref best,
					ref bestDistanceSquared,
					ref found);
			}

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				Plane3 a = frustum[(EFrustumPlane)i];

				for (int j = i + 1; j < Frustum3.PlaneCount; j++)
				{
					Plane3 b = frustum[(EFrustumPlane)j];
					Vector3 direction = Vector3.Cross(a.Normal, b.Normal);
					float normalDot = Vector3.Dot(a.Normal, b.Normal);
					float denominator = 1f - normalDot * normalDot;
					float directionLengthSquared = direction.LengthSquared();

					if (!(denominator > 1e-12f)
						|| !(directionLengthSquared > 1e-12f)
						|| float.IsInfinity(denominator)
						|| float.IsInfinity(directionLengthSquared))
					{
						continue;
					}

					// Closest point on the intersection line to the origin,
					// expressed in the two plane normals' span.
					float aScale = (b.Distance * normalDot - a.Distance) / denominator;
					float bScale = (a.Distance * normalDot - b.Distance) / denominator;
					Vector3 lineOrigin = a.Normal * aScale + b.Normal * bScale;
					float along = Vector3.Dot(point - lineOrigin, direction)
						/ directionLengthSquared;
					Vector3 candidate = lineOrigin + direction * along;

					ConsiderCandidate(
						in frustum,
						point,
						candidate,
						ref best,
						ref bestDistanceSquared,
						ref found);
				}
			}

			// Infinite edge-line projections do not explicitly include segment
			// endpoints, so enumerate every three-plane intersection as well.
			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				Plane3 a = frustum[(EFrustumPlane)i];

				for (int j = i + 1; j < Frustum3.PlaneCount; j++)
				{
					Plane3 b = frustum[(EFrustumPlane)j];

					for (int k = j + 1; k < Frustum3.PlaneCount; k++)
					{
						Plane3 c = frustum[(EFrustumPlane)k];
						Vector3 bCrossC = Vector3.Cross(b.Normal, c.Normal);
						float denominator = Vector3.Dot(a.Normal, bCrossC);

						if (!(MathF.Abs(denominator) > 1e-12f)
							|| float.IsInfinity(denominator))
						{
							continue;
						}

						// Solve dot(n, p) + distance = 0 for all three planes.
						Vector3 numerator =
							-a.Distance * bCrossC
							- b.Distance * Vector3.Cross(c.Normal, a.Normal)
							- c.Distance * Vector3.Cross(a.Normal, b.Normal);
						Vector3 candidate = numerator / denominator;

						ConsiderCandidate(
							in frustum,
							point,
							candidate,
							ref best,
							ref bestDistanceSquared,
							ref found);
					}
				}
			}

			return found
				? best
				: FallbackClosestPoint(in frustum, point);
		}

		private static void ConsiderCandidate(
			in Frustum3 frustum,
			Vector3 point,
			Vector3 candidate,
			ref Vector3 best,
			ref float bestDistanceSquared,
			ref bool found)
		{
			if (!IsFinite(candidate) || !IsInsideCandidate(in frustum, candidate))
			{
				return;
			}

			float distanceSquared = Vector3.DistanceSquared(point, candidate);

			if (!found || distanceSquared < bestDistanceSquared)
			{
				best = candidate;
				bestDistanceSquared = distanceSquared;
				found = true;
			}
		}

		private static bool IsInsideCandidate(in Frustum3 frustum, Vector3 point)
		{
			return frustum.Left.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON
				&& frustum.Right.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON
				&& frustum.Bottom.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON
				&& frustum.Top.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON
				&& frustum.Near.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON
				&& frustum.Far.SignedDistanceTo(point) >= -CANDIDATE_CONTAINMENT_EPSILON;
		}

		private static bool IsFinite(Vector3 point)
		{
			return !float.IsNaN(point.X) && !float.IsInfinity(point.X)
				&& !float.IsNaN(point.Y) && !float.IsInfinity(point.Y)
				&& !float.IsNaN(point.Z) && !float.IsInfinity(point.Z);
		}

		private static Vector3 FallbackClosestPoint(in Frustum3 frustum, Vector3 point)
		{
			Vector3 result = point;

			for (int pass = 0; pass < 2; pass++)
			{
				result = ClampToPlane(in frustum.Left, result);
				result = ClampToPlane(in frustum.Right, result);
				result = ClampToPlane(in frustum.Bottom, result);
				result = ClampToPlane(in frustum.Top, result);
				result = ClampToPlane(in frustum.Near, result);
				result = ClampToPlane(in frustum.Far, result);
			}

			return result;
		}

		private static Vector3 ClampToPlane(in Plane3 plane, Vector3 point)
		{
			float distance = plane.SignedDistanceTo(point);

			if (distance >= 0f)
			{
				return point;
			}

			return point - plane.Normal * distance;
		}

		private static float Min(float a, float b) => a < b ? a : b;

		#endregion
	}
}
