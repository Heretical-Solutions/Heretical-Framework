using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Convex hull volume: the convex polytope defined by a set of outward-facing
	/// support planes. Containment is the plane test (point must be on the inside of
	/// every plane). Signed distance uses the maximum plane distance: exact inside
	/// and in exterior face regions, and a positive underestimate near exterior
	/// edges/vertices whose closest feature is not a face.
	///
	/// Construction from a raw point set (<see cref="FromPoints"/>) is a brute-force
	/// O(n^4) plane extraction intended for authoring-time / small hulls (tens of
	/// points), not per-frame use.
	/// </summary>
	public sealed class ConvexHullVolume : IVolume
	{
		private const float PlaneEpsilon = 1e-4f;

		private readonly List<Vector4> planes; // xyz = outward unit normal, w = plane offset d (Dot(n, x) <= d = inside)

		private AABB3 bounds;

		public ConvexHullVolume(IReadOnlyList<Vector4> outwardPlanes, in AABB3 bounds)
		{
			if (outwardPlanes == null || outwardPlanes.Count < 4)
				throw new ArgumentException(
					"[ConvexHullVolume] A closed 3D hull needs at least 4 planes",
					nameof(outwardPlanes));

			planes = new List<Vector4>(outwardPlanes.Count);

			for (int i = 0; i < outwardPlanes.Count; i++)
			{
				Vector4 p = outwardPlanes[i];
				Vector3 n = new Vector3(p.X, p.Y, p.Z);

				float length = n.Length();

				if (length < 1e-8f)
					throw new ArgumentException(
						"[ConvexHullVolume] Plane normal must be non-zero",
						nameof(outwardPlanes));

				planes.Add(new Vector4(n / length, p.W / length));
			}

			this.bounds = bounds;
		}

		/// <summary>
		/// Outward-facing planes: xyz = unit outward normal, w = offset
		/// (a point x is inside iff Dot(n, x) &lt;= w for every plane).
		/// </summary>
		public IReadOnlyList<Vector4> Planes => planes;

		/// <inheritdoc/>
		public AABB3 Bounds => bounds;

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			return SignedDistanceToPoint(point) <= 0f;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			// Max plane distance: exact inside the hull and outside near a face;
			// an underestimate (still positive) outside near edges/vertices, where the
			// true closest feature is not a face. Safe for blending weights (never
			// reports inside as outside or vice versa — the zero crossing is exact).
			float maxDistance = float.MinValue;

			for (int i = 0; i < planes.Count; i++)
			{
				Vector4 p = planes[i];

				float d = point.X * p.X + point.Y * p.Y + point.Z * p.Z - p.W;

				if (d > maxDistance)
					maxDistance = d;
			}

			return maxDistance;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 queryBounds)
		{
			// Convex hull: the query box is Outside iff some plane separates them
			// (the box's positive vertex is outside that plane). The box is Inside iff
			// every box corner passes every plane (corners of a convex region inside a
			// convex hull => whole box inside).
			for (int i = 0; i < planes.Count; i++)
			{
				Vector4 p = planes[i];

				// Negative vertex: the box corner LEAST along the normal. If even it is
				// outside the plane, the whole box is separated from the hull.
				Vector3 negativeVertex = new Vector3(
					p.X >= 0f ? queryBounds.Min.X : queryBounds.Max.X,
					p.Y >= 0f ? queryBounds.Min.Y : queryBounds.Max.Y,
					p.Z >= 0f ? queryBounds.Min.Z : queryBounds.Max.Z);

				if (negativeVertex.X * p.X + negativeVertex.Y * p.Y + negativeVertex.Z * p.Z
					> p.W + PlaneEpsilon)
					return EVolumeClassification.Outside;
			}

			Vector3 min = queryBounds.Min;
			Vector3 max = queryBounds.Max;

			for (int corner = 0; corner < 8; corner++)
			{
				Vector3 c = new Vector3(
					(corner & 1) == 0 ? min.X : max.X,
					(corner & 2) == 0 ? min.Y : max.Y,
					(corner & 4) == 0 ? min.Z : max.Z);

				if (!ContainsPoint(c))
					return EVolumeClassification.Intersecting;
			}

			return EVolumeClassification.Inside;
		}

		/// <summary>
		/// Builds a convex hull from a point set by brute-force plane extraction:
		/// every triple of points whose plane has all other points on one side
		/// contributes a face plane. O(n^4) — use at authoring time with tens of
		/// points, not per frame. Degenerate (collinear/coincident) triples are
		/// skipped; the point set must span a non-degenerate 3D hull.
		/// </summary>
		public static ConvexHullVolume FromPoints(IReadOnlyList<Vector3> points)
		{
			if (points == null || points.Count < 4)
				throw new ArgumentException(
					"[ConvexHullVolume] Need at least 4 points for a 3D hull",
					nameof(points));

			var planes = new List<Vector4>();

			Vector3 min = points[0];
			Vector3 max = points[0];

			for (int i = 1; i < points.Count; i++)
			{
				min = Vector3.Min(min, points[i]);
				max = Vector3.Max(max, points[i]);
			}

			float scale = global::System.Math.Max(1f, (max - min).Length());
			float epsilon = scale * 1e-4f;

			for (int a = 0; a < points.Count; a++)
			for (int b = a + 1; b < points.Count; b++)
			for (int c = b + 1; c < points.Count; c++)
			{
				Vector3 normal = Vector3.Cross(
					points[b] - points[a],
					points[c] - points[a]);

				float length = normal.Length();

				if (length < epsilon)
					continue; // collinear/coincident triple

				normal /= length;

				float d = Vector3.Dot(normal, points[a]);

				bool anyPositive = false;
				bool anyNegative = false;

				for (int i = 0; i < points.Count; i++)
				{
					float side = Vector3.Dot(normal, points[i]) - d;

					if (side > epsilon)
						anyPositive = true;
					else if (side < -epsilon)
						anyNegative = true;

					if (anyPositive && anyNegative)
						break;
				}

				if (anyPositive && anyNegative)
					continue; // interior plane, not a face

				// Orient the normal outward (away from all other points).
				if (anyPositive)
				{
					normal = -normal;
					d = -d;
				}

				var plane = new Vector4(normal, d);

				if (!ContainsPlane(planes, plane))
					planes.Add(plane);
			}

			if (planes.Count < 4)
				throw new ArgumentException(
					"[ConvexHullVolume] Point set does not span a non-degenerate 3D hull",
					nameof(points));

			return new ConvexHullVolume(planes, new AABB3(min, max));
		}

		private static bool ContainsPlane(List<Vector4> planes, Vector4 plane)
		{
			const float tolerance = 1e-3f;

			for (int i = 0; i < planes.Count; i++)
			{
				Vector4 p = planes[i];

				if (global::System.Math.Abs(p.X - plane.X) < tolerance
					&& global::System.Math.Abs(p.Y - plane.Y) < tolerance
					&& global::System.Math.Abs(p.Z - plane.Z) < tolerance
					&& global::System.Math.Abs(p.W - plane.W) < tolerance)
					return true;
			}

			return false;
		}
	}
}
