using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Capsule volume: the set of points within <see cref="Radius"/> of the segment
	/// [<see cref="SegmentStart"/>, <see cref="SegmentEnd"/>].
	/// Containment and signed distance are exact (closest point on segment).
	///
	/// APPROXIMATION (documented per spec): <see cref="Classify"/> uses the signed
	/// distance at the query box's center minus the box half-diagonal for the Outside
	/// test (sound because the SDF is 1-Lipschitz) and the maximum corner-to-surface
	/// distance for the Inside test (sound because a capsule is convex). Both are
	/// conservative in the safe direction: Outside and Inside answers are exact,
	/// uncertain boxes report <see cref="EVolumeClassification.Intersecting"/>.
	/// </summary>
	public sealed class CapsuleVolume : IVolume
	{
		private Vector3 segmentStart;
		private Vector3 segmentEnd;
		private float radius;

		public CapsuleVolume(Vector3 segmentStart, Vector3 segmentEnd, float radius)
		{
			if (radius < 0f)
				throw new ArgumentOutOfRangeException(nameof(radius));

			this.segmentStart = segmentStart;
			this.segmentEnd = segmentEnd;
			this.radius = radius;
		}

		/// <summary>First endpoint of the capsule's spine segment.</summary>
		public Vector3 SegmentStart
		{
			get => segmentStart;
			set => segmentStart = value;
		}

		/// <summary>Second endpoint of the capsule's spine segment.</summary>
		public Vector3 SegmentEnd
		{
			get => segmentEnd;
			set => segmentEnd = value;
		}

		/// <summary>Radius of the capsule around its spine.</summary>
		public float Radius
		{
			get => radius;
			set
			{
				if (value < 0f)
					throw new ArgumentOutOfRangeException(nameof(value));

				radius = value;
			}
		}

		/// <summary>
		/// The AABB of the spine segment expanded by the radius (exact hull of the capsule).
		/// </summary>
		public AABB3 Bounds
		{
			get
			{
				Vector3 min = Vector3.Min(segmentStart, segmentEnd);
				Vector3 max = Vector3.Max(segmentStart, segmentEnd);
				Vector3 r = new Vector3(radius);

				return new AABB3(min - r, max + r);
			}
		}

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			Vector3 closest = ClosestPointOnSegment(point);

			return Vector3.DistanceSquared(point, closest) <= radius * radius;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			Vector3 closest = ClosestPointOnSegment(point);

			return Vector3.Distance(point, closest) - radius;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			// Outside: signed distance at the box center minus the box half diagonal is
			// still positive -> every box point is outside (the SDF is 1-Lipschitz).
			Vector3 boxCenter = bounds.Center;
			Vector3 boxHalf = bounds.Size * 0.5f;

			float centerSd = SignedDistanceToPoint(boxCenter);

			if (centerSd - boxHalf.Length() > 0f)
				return EVolumeClassification.Outside;

			// Inside: the box corner farthest from the spine must be within the radius.
			float maxCornerDistanceSq = 0f;

			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(
					(i & 1) == 0 ? bounds.Min.X : bounds.Max.X,
					(i & 2) == 0 ? bounds.Min.Y : bounds.Max.Y,
					(i & 4) == 0 ? bounds.Min.Z : bounds.Max.Z);

				float dSq = Vector3.DistanceSquared(corner, ClosestPointOnSegment(corner));

				if (dSq > maxCornerDistanceSq)
					maxCornerDistanceSq = dSq;
			}

			if (maxCornerDistanceSq <= radius * radius)
				return EVolumeClassification.Inside;

			return EVolumeClassification.Intersecting;
		}

		/// <summary>
		/// Closest point on the spine segment to <paramref name="point"/> (exact).
		/// A degenerate segment (start == end) behaves as a sphere.
		/// </summary>
		public Vector3 ClosestPointOnSegment(Vector3 point)
		{
			Vector3 ab = segmentEnd - segmentStart;

			float lengthSq = ab.LengthSquared();

			if (lengthSq < 1e-12f)
				return segmentStart;

			float t = Vector3.Dot(point - segmentStart, ab) / lengthSq;

			t = global::System.Math.Max(0f, global::System.Math.Min(1f, t));

			return segmentStart + ab * t;
		}
	}
}
