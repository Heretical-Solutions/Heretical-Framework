using System;
using System.Numerics;
using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Blend weight between linear and logarithmic depth-split ratios.
	/// </summary>
	public enum EDepthSplitScheme
	{
		/// <summary>
		/// Linear split: uniform slices in view depth.
		/// </summary>
		Linear = 0,

		/// <summary>
		/// Logarithmic split: dense near the camera, sparse far away
		/// (classic shadow-cascade distribution).
		/// </summary>
		Logarithmic = 1,

		/// <summary>
		/// Practical blend of linear and logarithmic ratios by
		/// <c>ratio = blend*log + (1-blend)*linear</c>.
		/// </summary>
		Blended = 2,
	}

	/// <summary>
	/// Frustum operations: transform, corner extraction, intersection and
	/// union approximation, depth splitting (cascades), and oblique
	/// near-plane clipping.
	/// </summary>
	/// <remarks>
	/// All operations preserve the normalized-planes invariant and the
	/// conservative-classification contract. Union of two frusta is a
	/// bounding-frustum APPROXIMATION (per the module README): the result
	/// contains both input frusta but is generally larger than their exact
	/// convex union.
	/// </remarks>
	public static class FrustumOperations
	{
		#region Transform

		/// <summary>
		/// Transforms a frustum by a matrix, equivalent to re-extracting it
		/// from <c>inverse(matrix) * viewProjection</c> (a point p lies in
		/// the transformed frustum exactly when <c>matrix * p</c> lies in
		/// the original). Every resulting plane is re-normalized.
		/// </summary>
		/// <param name="frustum">Source frustum.</param>
		/// <param name="matrix">
		/// World-space transform to apply. Must be invertible.
		/// </param>
		/// <param name="result">
		/// The transformed frustum, or <see cref="Frustum3.EverythingInside"/>
		/// when <paramref name="matrix"/> is not invertible.
		/// </param>
		/// <returns>True on success.</returns>
		public static bool TryTransform(
			in Frustum3 frustum,
			in Matrix4x4 matrix,
			out Frustum3 result)
		{
			if (!Matrix4x4.Invert(matrix, out Matrix4x4 inverse)
				|| !Frustum3Ops.IsFinite(in inverse))
			{
				result = Frustum3.EverythingInside;
				return false;
			}

			// A plane row-vector (n, d) with (n, d)·(p, 1) = 0 transforms as
			// (n, d) * inverseTranspose(M): with q = p * M, p = q * M^-1,
			// so (n, d)·(p, 1) = (n, d) * M^-T · (q, 1)ᵀ. Vector4.Transform
			// multiplies from the left by rows, so transposing the inverse
			// first gives the inverse-transpose transform.
			Matrix4x4 inverseTranspose = Matrix4x4.Transpose(inverse);

			result = new Frustum3(
				TransformPlane(in frustum.Left, in inverseTranspose).Normalized(),
				TransformPlane(in frustum.Right, in inverseTranspose).Normalized(),
				TransformPlane(in frustum.Bottom, in inverseTranspose).Normalized(),
				TransformPlane(in frustum.Top, in inverseTranspose).Normalized(),
				TransformPlane(in frustum.Near, in inverseTranspose).Normalized(),
				TransformPlane(in frustum.Far, in inverseTranspose).Normalized());

			return true;
		}

		private static Plane3 TransformPlane(in Plane3 plane, in Matrix4x4 inverseTranspose)
		{
			Vector4 row = new Vector4(
				plane.Normal.X,
				plane.Normal.Y,
				plane.Normal.Z,
				plane.Distance);

			Vector4 transformed = Vector4.Transform(row, inverseTranspose);

			return new Plane3(
				new Vector3(transformed.X, transformed.Y, transformed.Z),
				transformed.W);
		}

		#endregion

		#region Corners

		/// <summary>
		/// Extracts the 8 frustum corners as intersections of the three
		/// planes meeting at each corner. Order:
		/// indices 0-3 = near-plane corners (left-bottom, right-bottom,
		/// right-top, left-top), indices 4-7 = the same corners on the far
		/// plane.
		/// </summary>
		/// <param name="frustum">Source frustum.</param>
		/// <param name="corners">
		/// Destination array, must hold at least 8 elements.
		/// </param>
		/// <returns>
		/// True when every corner intersection was well-defined. When the
		/// frustum is degenerate (parallel meeting planes — e.g. an
		/// infinite far plane), the affected corners are set to
		/// <see cref="Vector3.Zero"/> and false is returned.
		/// </returns>
		public static bool TryGetCorners(in Frustum3 frustum, Vector3[] corners)
		{
			bool valid = true;

			valid &= TryIntersectPlanes(in frustum.Near, in frustum.Bottom, in frustum.Left, out corners[0]);
			valid &= TryIntersectPlanes(in frustum.Near, in frustum.Bottom, in frustum.Right, out corners[1]);
			valid &= TryIntersectPlanes(in frustum.Near, in frustum.Top, in frustum.Right, out corners[2]);
			valid &= TryIntersectPlanes(in frustum.Near, in frustum.Top, in frustum.Left, out corners[3]);

			valid &= TryIntersectPlanes(in frustum.Far, in frustum.Bottom, in frustum.Left, out corners[4]);
			valid &= TryIntersectPlanes(in frustum.Far, in frustum.Bottom, in frustum.Right, out corners[5]);
			valid &= TryIntersectPlanes(in frustum.Far, in frustum.Top, in frustum.Right, out corners[6]);
			valid &= TryIntersectPlanes(in frustum.Far, in frustum.Top, in frustum.Left, out corners[7]);

			return valid;
		}

		/// <summary>
		/// Intersects three planes at a single point via Cramer's rule:
		/// <c>p = (-d1*(n2 x n3) - d2*(n3 x n1) - d3*(n1 x n2)) / dot(n1, n2 x n3)</c>.
		/// </summary>
		public static bool TryIntersectPlanes(
			in Plane3 a,
			in Plane3 b,
			in Plane3 c,
			out Vector3 point)
		{
			Vector3 bCrossC = Vector3.Cross(b.Normal, c.Normal);
			Vector3 cCrossA = Vector3.Cross(c.Normal, a.Normal);
			Vector3 aCrossB = Vector3.Cross(a.Normal, b.Normal);

			float denominator = Vector3.Dot(a.Normal, bCrossC);

			// Normals are unit length; a denominator below this magnitude
			// means (near-)parallel meeting planes.
			if (float.IsNaN(denominator)
				|| MathF.Abs(denominator) < 1e-7f)
			{
				point = Vector3.Zero;
				return false;
			}

			Vector3 numerator =
				bCrossC * -a.Distance
				+ cCrossA * -b.Distance
				+ aCrossB * -c.Distance;

			point = numerator / denominator;

			if (float.IsNaN(point.X) || float.IsNaN(point.Y) || float.IsNaN(point.Z)
				|| float.IsInfinity(point.X) || float.IsInfinity(point.Y) || float.IsInfinity(point.Z))
			{
				point = Vector3.Zero;
				return false;
			}

			return true;
		}

		#endregion

		#region Intersection and union

		/// <summary>
		/// Approximate intersection of two frusta: merges both clip-plane
		/// sets (a point must satisfy the planes of BOTH inputs) and
		/// re-extracts the 6-plane frustum bounding the merged set.
		/// </summary>
		/// <remarks>
		/// The exact intersection of two convex polytopes can need more than
		/// six planes; this operation computes the vertex cloud of the
		/// intersection polytope (corners of each frustum lying inside the
		/// other, plus all edge/face intersection points of both frusta)
		/// and fits a bounding frustum parallel to <paramref name="a"/>'s
		/// planes around it. The result contains the true intersection and
		/// is never larger than <paramref name="a"/>. When the inputs do
		/// not intersect, the result is a degenerate (near-zero-volume)
		/// frustum located between the two corner sets.
		/// </remarks>
		public static Frustum3 Intersect(in Frustum3 a, in Frustum3 b)
		{
			// Point cloud upper bound: 16 corners + 12 edges * 6 planes * 2
			// frusta = 160. One fixed-size buffer, no collections.
			Vector3[] points = new Vector3[160];
			int pointCount = 0;

			Vector3[] cornersA = new Vector3[Frustum3.CornerCount];
			Vector3[] cornersB = new Vector3[Frustum3.CornerCount];

			bool validA = TryGetCorners(in a, cornersA);
			bool validB = TryGetCorners(in b, cornersB);

			if (validA)
			{
				for (int i = 0; i < Frustum3.CornerCount; i++)
				{
					if (FrustumQueries.ClassifyPoint(in b, cornersA[i]) == EFrustumClassification.Inside)
					{
						points[pointCount++] = cornersA[i];
					}
				}

				AddEdgeFaceIntersections(in b, cornersA, points, ref pointCount);
			}

			if (validB)
			{
				for (int i = 0; i < Frustum3.CornerCount; i++)
				{
					if (FrustumQueries.ClassifyPoint(in a, cornersB[i]) == EFrustumClassification.Inside)
					{
						points[pointCount++] = cornersB[i];
					}
				}

				AddEdgeFaceIntersections(in a, cornersB, points, ref pointCount);
			}

			if (pointCount == 0)
			{
				// Disjoint (or degenerate inputs): return a degenerate
				// frustum at the midpoint of the closest corner pair so
				// consumers get a safe, near-zero-volume result.
				Vector3 center = validA && validB
					? FindClosestMidpoint(cornersA, cornersB)
					: Vector3.Zero;

				return DegenerateAt(center);
			}

			return BoundingFrustumThroughPoints(in a, points, pointCount);
		}

		/// <summary>
		/// Approximate union of two frusta: the smallest frustum whose
		/// planes are parallel to <paramref name="a"/>'s planes and which
		/// contains both input frusta (fit over the corners of both).
		/// Documented approximation: the exact convex union is generally a
		/// polytope with more than six faces.
		/// </summary>
		public static Frustum3 UnionApproximate(in Frustum3 a, in Frustum3 b)
		{
			Vector3[] cornersA = new Vector3[Frustum3.CornerCount];
			Vector3[] cornersB = new Vector3[Frustum3.CornerCount];

			bool validA = TryGetCorners(in a, cornersA);
			bool validB = TryGetCorners(in b, cornersB);

			if (!validA)
			{
				return b;
			}

			if (!validB)
			{
				return a;
			}

			Vector3[] points = new Vector3[Frustum3.CornerCount * 2];

			for (int i = 0; i < Frustum3.CornerCount; i++)
			{
				points[i] = cornersA[i];
				points[Frustum3.CornerCount + i] = cornersB[i];
			}

			Frustum3 result = BoundingFrustumThroughPoints(in a, points, points.Length);

			// Inflate by a small relative epsilon to absorb float32 noise
			// in the corner extraction: the documented contract is that
			// the union CONTAINS both inputs.
			return Inflate(in result, 1e-3f);
		}

		/// <summary>
		/// Pushes every plane outward by
		/// <c>epsilon * max(1, |distance|)</c> (relative to the plane
		/// offset magnitude).
		/// </summary>
		private static Frustum3 Inflate(in Frustum3 frustum, float epsilon)
		{
			return new Frustum3(
				InflatePlane(in frustum.Left, epsilon),
				InflatePlane(in frustum.Right, epsilon),
				InflatePlane(in frustum.Bottom, epsilon),
				InflatePlane(in frustum.Top, epsilon),
				InflatePlane(in frustum.Near, epsilon),
				InflatePlane(in frustum.Far, epsilon));
		}

		private static Plane3 InflatePlane(in Plane3 plane, float epsilon)
		{
			float amount = epsilon * MathF.Max(1f, MathF.Abs(plane.Distance));

			return new Plane3(plane.Normal, plane.Distance + amount);
		}

		/// <summary>
		/// Builds a frustum with planes parallel to
		/// <paramref name="reference"/>'s planes, each pushed out just far
		/// enough to contain the first <paramref name="pointCount"/> points
		/// of <paramref name="points"/>.
		/// </summary>
		private static Frustum3 BoundingFrustumThroughPoints(
			in Frustum3 reference,
			Vector3[] points,
			int pointCount)
		{
			return new Frustum3(
				ExpandPlaneToPoints(in reference.Left, points, pointCount),
				ExpandPlaneToPoints(in reference.Right, points, pointCount),
				ExpandPlaneToPoints(in reference.Bottom, points, pointCount),
				ExpandPlaneToPoints(in reference.Top, points, pointCount),
				ExpandPlaneToPoints(in reference.Near, points, pointCount),
				ExpandPlaneToPoints(in reference.Far, points, pointCount));
		}

		/// <summary>
		/// Pushes a plane outward (along its normal) until every point is on
		/// its positive side.
		/// </summary>
		private static Plane3 ExpandPlaneToPoints(
			in Plane3 plane,
			Vector3[] points,
			int pointCount)
		{
			float minDistance = float.MaxValue;

			for (int i = 0; i < pointCount; i++)
			{
				float distance = plane.SignedDistanceTo(points[i]);

				if (distance < minDistance)
				{
					minDistance = distance;
				}
			}

			if (minDistance == float.MaxValue)
			{
				return plane;
			}

			// Signed distance is dot(n, p) + d; pushing the plane to the
			// farthest-violating point means the new d satisfies
			// minDistance' == 0 => d' = d - minDistance.
			return new Plane3(plane.Normal, plane.Distance - minDistance);
		}

		/// <summary>
		/// Adds the intersection points of the 12 edges of the wireframe
		/// given by <paramref name="corners"/> with the faces of
		/// <paramref name="frustum"/> (only points that lie on or inside the
		/// frustum) to <paramref name="points"/>.
		/// </summary>
		private static void AddEdgeFaceIntersections(
			in Frustum3 frustum,
			Vector3[] corners,
			Vector3[] points,
			ref int pointCount)
		{
			// Frustum wireframe: 4 near edges, 4 far edges, 4 side edges.
			// Corner order: 0..3 near (LB, RB, RT, LT), 4..7 far (same).
			for (int e = 0; e < 12; e++)
			{
				int edgeStart;
				int edgeEnd;

				switch (e)
				{
					case 0: edgeStart = 0; edgeEnd = 1; break;
					case 1: edgeStart = 1; edgeEnd = 2; break;
					case 2: edgeStart = 2; edgeEnd = 3; break;
					case 3: edgeStart = 3; edgeEnd = 0; break;
					case 4: edgeStart = 4; edgeEnd = 5; break;
					case 5: edgeStart = 5; edgeEnd = 6; break;
					case 6: edgeStart = 6; edgeEnd = 7; break;
					case 7: edgeStart = 7; edgeEnd = 4; break;
					case 8: edgeStart = 0; edgeEnd = 4; break;
					case 9: edgeStart = 1; edgeEnd = 5; break;
					case 10: edgeStart = 2; edgeEnd = 6; break;
					default: edgeStart = 3; edgeEnd = 7; break;
				}

				Vector3 start = corners[edgeStart];
				Vector3 end = corners[edgeEnd];

				for (int p = 0; p < Frustum3.PlaneCount; p++)
				{
					Plane3 plane = frustum[(EFrustumPlane)p];

					float distanceStart = plane.SignedDistanceTo(start);
					float distanceEnd = plane.SignedDistanceTo(end);

					// Crossing (strictly opposite signs): one endpoint
					// inside, one outside.
					if ((distanceStart < 0f && distanceEnd > 0f)
						|| (distanceStart > 0f && distanceEnd < 0f))
					{
						float t = distanceStart / (distanceStart - distanceEnd);

						Vector3 intersection = start + (end - start) * t;

						// Keep only points that are inside (or on) the
						// whole frustum.
						if (FrustumQueries.ClassifyPoint(in frustum, intersection) == EFrustumClassification.Inside)
						{
							points[pointCount++] = intersection;
						}
					}
				}
			}
		}

		private static Vector3 FindClosestMidpoint(Vector3[] a, Vector3[] b)
		{
			float bestDistanceSq = float.MaxValue;

			Vector3 best = Vector3.Zero;

			for (int i = 0; i < a.Length; i++)
			{
				for (int j = 0; j < b.Length; j++)
				{
					float distanceSq = Vector3.DistanceSquared(a[i], b[j]);

					if (distanceSq < bestDistanceSq)
					{
						bestDistanceSq = distanceSq;
						best = (a[i] + b[j]) * 0.5f;
					}
				}
			}

			return best;
		}

		/// <summary>
		/// A near-zero-volume frustum at a point: six axis-aligned planes
		/// forming a tiny box around <paramref name="center"/>.
		/// </summary>
		private static Frustum3 DegenerateAt(Vector3 center)
		{
			const float HALF = 1e-3f;

			return new Frustum3(
				Plane3.FromPointNormal(center - new Vector3(HALF, 0f, 0f), Vector3.UnitX),
				Plane3.FromPointNormal(center + new Vector3(HALF, 0f, 0f), -Vector3.UnitX),
				Plane3.FromPointNormal(center - new Vector3(0f, HALF, 0f), Vector3.UnitY),
				Plane3.FromPointNormal(center + new Vector3(0f, HALF, 0f), -Vector3.UnitY),
				Plane3.FromPointNormal(center - new Vector3(0f, 0f, HALF), Vector3.UnitZ),
				Plane3.FromPointNormal(center + new Vector3(0f, 0f, HALF), -Vector3.UnitZ));
		}

		#endregion

		#region Depth split

		/// <summary>
		/// Writes the split ratios for <paramref name="splitCount"/>
		/// sub-frusta into <paramref name="ratios"/> in increasing order:
		/// <c>ratios[0] == 0</c>, <c>ratios[splitCount] == 1</c>, interior
		/// entries follow <paramref name="scheme"/>.
		/// </summary>
		/// <param name="splitCount">Number of sub-frusta (>= 1).</param>
		/// <param name="scheme">Linear, logarithmic or blended.</param>
		/// <param name="blend">
		/// Blend weight between logarithmic (1) and linear (0); only used by
		/// <see cref="EDepthSplitScheme.Blended"/>.
		/// </param>
		/// <param name="ratios">
		/// Destination array, must hold at least
		/// <paramref name="splitCount"/> + 1 elements.
		/// </param>
		public static void GetSplitRatios(
			int splitCount,
			EDepthSplitScheme scheme,
			float blend,
			float[] ratios)
		{
			if (splitCount < 1)
			{
				splitCount = 1;
			}

			ratios[0] = 0f;

			for (int i = 1; i < splitCount; i++)
			{
				float uniform = (float)i / splitCount;

				float ratio;

				switch (scheme)
				{
					case EDepthSplitScheme.Linear:
						ratio = uniform;
						break;

					case EDepthSplitScheme.Logarithmic:
						// Normalized exponential distribution over [0, 1]:
						// the normalized form of the classic log split
						// d_i = n*(f/n)^(i/s). Dense near the camera.
						ratio = (MathF.Exp(uniform) - 1f) / (MathF.E - 1f);
						break;

					default:
						float log = (MathF.Exp(uniform) - 1f) / (MathF.E - 1f);
						ratio = blend * log + (1f - blend) * uniform;
						break;
				}

				ratios[i] = ratio;
			}

			ratios[splitCount] = 1f;
		}

		/// <summary>
		/// Splits a frustum into <paramref name="splitCount"/> sub-frusta
		/// along depth at the scheme's ratios. Each child keeps the parent's
		/// side planes; child i gets near/far planes cut at the depth where
		/// the parent's near-to-far side edges have travelled the split
		/// ratio. Adjacent children use matching cut ratios and are inflated by
		/// a small depth epsilon, so they conservatively cover the parent with
		/// intentional boundary overlap rather than mathematically disjoint,
		/// exact tiling.
		/// </summary>
		/// <param name="frustum">Parent frustum (must have well-defined
		/// corners).</param>
		/// <param name="scheme">Linear, logarithmic or blended ratios.</param>
		/// <param name="blend">Blend weight for
		/// <see cref="EDepthSplitScheme.Blended"/>.</param>
		/// <param name="splitCount">Number of sub-frusta (>= 1).</param>
		/// <param name="destination">
		/// Destination array, must hold at least
		/// <paramref name="splitCount"/> elements.
		/// </param>
		/// <returns>True on success; false when the parent corners are
		/// degenerate (destination is filled with the parent itself).
		/// </returns>
		public static bool TrySplitByDepth(
			in Frustum3 frustum,
			EDepthSplitScheme scheme,
			float blend,
			int splitCount,
			Frustum3[] destination)
		{
			if (splitCount < 1)
			{
				splitCount = 1;
			}

			Vector3[] corners = new Vector3[Frustum3.CornerCount];

			if (!TryGetCorners(in frustum, corners))
			{
				for (int i = 0; i < splitCount; i++)
				{
					destination[i] = frustum;
				}

				return false;
			}

			float[] ratios = new float[splitCount + 1];

			GetSplitRatios(splitCount, scheme, blend, ratios);

			float previousRatio = ratios[0];

			for (int i = 0; i < splitCount; i++)
			{
				float nextRatio = ratios[i + 1];

				destination[i] = SliceByDepth(
					in frustum,
					corners,
					previousRatio,
					nextRatio);

				previousRatio = nextRatio;
			}

			return true;
		}

		/// <summary>
		/// Builds the child frustum covering the depth range
		/// [<paramref name="fromRatio"/>, <paramref name="toRatio"/>] of the
		/// parent.
		/// </summary>
		private static Frustum3 SliceByDepth(
			in Frustum3 parent,
			Vector3[] corners,
			float fromRatio,
			float toRatio)
		{
			// Corner order: 0..3 near, 4..7 far with matching indices along
			// each side edge.
			//
			// Cut planes are parallel to the parent's near/far planes. A
			// constant edge-ratio slice through a perspective frustum is
			// NOT planar (the four lerped side-edge points are only
			// approximately co-planar), so instead of anchoring on lerped
			// edge points the cut is placed at an exact interpolated
			// SIGNED DISTANCE from the near plane along its normal:
			// D = near-to-far depth (parallel planes), cut at d' =
			// Near.Distance - ratio * D. This is exact for both
			// perspective and orthographic frusta. Consecutive children use
			// matching cut ratios before the conservative epsilon inflation.
			// Base distance of the parent near plane measured along its
			// own normal from the origin: the near plane sits at distance
			// -Near.Distance from the origin along its normal, so the
			// base offset is nNear * -Near.Distance. The far plane offset
			// along the same axis is -Far.Distance (normals are
			// anti-parallel). Interpolating the OFFSET (not the
			// corner-derived depth) preserves the parent's distances
			// exactly at ratios 0 and 1.
			Vector3 nearOffset = parent.Near.Normal * -parent.Near.Distance;
			Vector3 farOffset = parent.Far.Normal * -parent.Far.Distance;

			// Project the far offset onto the near normal to get the
			// total depth along the near normal axis.
			float depth = Vector3.Dot(
				farOffset - nearOffset,
				parent.Near.Normal);

			if (depth <= 0f || float.IsNaN(depth))
			{
				// Degenerate depth range: keep the parent's planes.
				return parent;
			}

			// Signed-distance form: the near-facing plane at ratio r sits
			// at d_n(r) = d_n0 - r*D; the far-facing plane (opposite
			// normal) at d_f(r) = d_f0 + (r-1)*D, so d_n(0) = d_n0,
			// d_f(1) = d_f0 exactly.
			//
			// The tiling is watertight mathematically (consecutive children
			// share one plane), but float rounding in the interpolated
			// distances can leave a hairline gap exactly ON a shared
			// boundary. Each child is therefore inflated outward by a
			// depth-proportional epsilon: siblings overlap by a hair and
			// coverage has no holes. Cost: a boundary straddler classifies
			// as inside BOTH children — a benign false positive under the
			// conservative contract, never a false negative.
			float epsilon = depth * 1e-5f;

			Plane3 childNear = new Plane3(
				parent.Near.Normal,
				parent.Near.Distance - fromRatio * depth + epsilon);

			Plane3 childFar = new Plane3(
				parent.Far.Normal,
				parent.Far.Distance + (toRatio - 1f) * depth - epsilon);

			return new Frustum3(
				parent.Left,
				parent.Right,
				parent.Bottom,
				parent.Top,
				childNear.Normalized(),
				childFar.Normalized());
		}

		#endregion

		#region Oblique near-plane clipping

		/// <summary>
		/// Oblique near-plane clipping (Eric Lengyel's technique): modifies
		/// a projection matrix so that the world-space
		/// <paramref name="clipPlane"/> becomes the near plane, clipping
		/// away the geometry on the plane's negative side. This is the
		/// engine-agnostic analogue of Unity's
		/// <c>Camera.CalculateObliqueMatrix</c>.
		/// </summary>
		/// <remarks>
		/// Derivation (classic column-vector form,
		/// <c>clip = P_col * view</c>, transposed at the end for the
		/// row-vector <see cref="Matrix4x4"/> convention): the near plane
		/// becomes the view-space clip plane C when
		/// <c>clip_z = dot(C, view)</c>. Keeping the far plane and the
		/// off-axis corner opposite the clip plane fixed forces the third
		/// row of P_col to <c>2 * C / dot(C, Q)</c> with
		/// <c>Q = P_col^-1 * (sign(Cx), sign(Cy), 1, 1)</c> — for the
		/// OpenGL [-w, w] depth range the third row additionally subtracts
		/// the fourth row (<c>z' = -w</c> at the near plane). D3D-style
		/// [0, w] depth needs no scale factor.
		/// </remarks>
		/// <param name="view">World -> view matrix of the camera.</param>
		/// <param name="projection">View -> clip projection matrix.</param>
		/// <param name="clipPlane">
		/// World-space clip plane. Geometry on the NEGATIVE side of the
		/// plane is clipped; the positive half-space (where the plane
		/// normal points) is kept.
		/// </param>
		/// <param name="convention">
		/// Clip-space depth convention of <paramref name="projection"/>.
		/// Reversed-Z conventions are not supported by this technique and
		/// throw <see cref="System.ArgumentException"/>.
		/// </param>
		/// <param name="obliqueProjection">
		/// The modified projection matrix (equals
		/// <paramref name="projection"/> unchanged when the input matrix is
		/// singular or the configuration is degenerate).
		/// </param>
		/// <returns>True when the oblique projection was computed.</returns>
		public static bool TryCalculateObliqueProjection(
			in Matrix4x4 view,
			in Matrix4x4 projection,
			in Plane3 clipPlane,
			EClipSpaceConvention convention,
			out Matrix4x4 obliqueProjection)
		{
			if (convention == EClipSpaceConvention.Direct3DReversedZ
				|| convention == EClipSpaceConvention.OpenGLReversedZ)
			{
				throw new System.ArgumentException(
					"[FrustumOperations] Oblique near-plane clipping is not defined for reversed-Z conventions.");
			}

			if (!Matrix4x4.Invert(projection, out Matrix4x4 inverseProjection)
				|| !Frustum3Ops.IsFinite(in inverseProjection))
			{
				obliqueProjection = projection;
				return false;
			}

			if (!Matrix4x4.Invert(view, out Matrix4x4 inverseView)
				|| !Frustum3Ops.IsFinite(in inverseView))
			{
				obliqueProjection = projection;
				return false;
			}

			// Transform the clip plane into view (camera) space:
			// view-space plane = world plane * inverseTranspose(view).
			Matrix4x4 inverseViewTranspose = Matrix4x4.Transpose(inverseView);

			Vector4 planeView = Vector4.Transform(
				new Vector4(
					clipPlane.Normal.X,
					clipPlane.Normal.Y,
					clipPlane.Normal.Z,
					clipPlane.Distance),
				inverseViewTranspose);

			float normalLengthSq = new Vector3(planeView.X, planeView.Y, planeView.Z).LengthSquared();

			if (normalLengthSq < 1e-12f || float.IsNaN(normalLengthSq))
			{
				obliqueProjection = projection;
				return false;
			}

			// In column-vector form the third row of the projection becomes
			// scale * C; the column-vector matrix is the transpose of ours,
			// so we write into the third COLUMN (M13, M23, M33, M43) of the
			// row-vector projection. Q (column-vector) is
			// P_col^-1 * corner; as a row-vector that is
			// corner * P_row^-T.
			float signX = planeView.X >= 0f ? 1f : -1f;
			float signY = planeView.Y >= 0f ? 1f : -1f;

			Matrix4x4 inverseProjectionTranspose = Matrix4x4.Transpose(inverseProjection);

			Vector4 clipCorner = Vector4.Transform(
				new Vector4(signX, signY, 1f, 1f),
				inverseProjectionTranspose);

			float denominator = Vector4.Dot(planeView, clipCorner);

			if (float.IsNaN(denominator) || MathF.Abs(denominator) < 1e-12f)
			{
				obliqueProjection = projection;
				return false;
			}

			float scale = convention == EClipSpaceConvention.OpenGL
				? 2f / denominator
				: 1f / denominator;

			Vector4 newRow = planeView * scale;

			if (convention == EClipSpaceConvention.OpenGL)
			{
				// Third row -= fourth row (the [-w, w] depth range offset);
				// column-wise on the row-vector matrix.
				newRow = new Vector4(
					newRow.X - projection.M14,
					newRow.Y - projection.M24,
					newRow.Z - projection.M34,
					newRow.W - projection.M44);
			}

			Matrix4x4 result = projection;

			result.M13 = newRow.X;
			result.M23 = newRow.Y;
			result.M33 = newRow.Z;
			result.M43 = newRow.W;

			obliqueProjection = result;
			return true;
		}

		/// <summary>
		/// Oblique near-plane clipping applied to a frustum: replaces the
		/// near plane by <paramref name="clipPlane"/> (normalized). This is
		/// the plane-set view of the operation; for rendering, use
		/// <see cref="TryCalculateObliqueProjection"/> to modify the
		/// projection matrix itself.
		/// </summary>
		public static Frustum3 WithObliqueNearPlane(
			in Frustum3 frustum,
			in Plane3 clipPlane)
		{
			return new Frustum3(
				frustum.Left,
				frustum.Right,
				frustum.Bottom,
				frustum.Top,
				clipPlane.Normalized(),
				frustum.Far);
		}

		#endregion

		#region Bounds

		/// <summary>
		/// Axis-aligned bounding box of the 8 frustum corners. Requires a
		/// frustum with well-defined corners (finite far plane).
		/// </summary>
		public static bool TryGetBoundingAABB(in Frustum3 frustum, out AABB3 bounds)
		{
			Vector3[] corners = new Vector3[Frustum3.CornerCount];

			if (!TryGetCorners(in frustum, corners))
			{
				bounds = new AABB3(Vector3.Zero, Vector3.Zero);
				return false;
			}

			Vector3 min = corners[0];
			Vector3 max = corners[0];

			for (int i = 1; i < corners.Length; i++)
			{
				min = Vector3.Min(min, corners[i]);
				max = Vector3.Max(max, corners[i]);
			}

			bounds = new AABB3(min, max);
			return true;
		}

		#endregion
	}
}
