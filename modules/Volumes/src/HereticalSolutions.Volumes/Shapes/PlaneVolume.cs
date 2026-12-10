using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Half-space volume: every point with <c>Dot(Normal, point - PointOnPlane) &lt;= 0</c>
	/// is inside (the region behind the plane, opposite the normal).
	/// Signed distance is exact. The volume is unbounded: <see cref="Bounds"/> returns a
	/// finite proxy box of side <c>2 * BoundsHalfExtent</c> centered at
	/// <see cref="PointOnPlane"/> so the shape can be spatially indexed; consumers of
	/// the registry should be aware the proxy truncates the (infinite) true extent.
	/// </summary>
	public sealed class PlaneVolume : IVolume
	{
		/// <summary>
		/// Half extent of the finite <see cref="Bounds"/> proxy for this unbounded shape.
		/// </summary>
		public const float BoundsHalfExtent = 1048576f; // 2^20

		private Vector3 normal;
		private Vector3 pointOnPlane;

		public PlaneVolume(Vector3 normal, Vector3 pointOnPlane)
		{
			float length = normal.Length();

			if (length < 1e-8f)
				throw new ArgumentException(
					"[PlaneVolume] Normal must be non-zero",
					nameof(normal));

			this.normal = normal / length;
			this.pointOnPlane = pointOnPlane;
		}

		/// <summary>Unit outward normal (points OUT of the volume).</summary>
		public Vector3 Normal
		{
			get => normal;
			set
			{
				float length = value.Length();

				if (length < 1e-8f)
					throw new ArgumentException(
						"[PlaneVolume] Normal must be non-zero",
						nameof(value));

				normal = value / length;
			}
		}

		/// <summary>Any world-space point lying on the plane.</summary>
		public Vector3 PointOnPlane
		{
			get => pointOnPlane;
			set => pointOnPlane = value;
		}

		/// <summary>Plane offset: Dot(Normal, PointOnPlane).</summary>
		public float Distance => Vector3.Dot(normal, pointOnPlane);

		/// <inheritdoc/>
		public AABB3 Bounds => AABB3.FromCenterRadius(pointOnPlane, BoundsHalfExtent);

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			return Vector3.Dot(normal, point) <= Distance;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			// Negative on the inside (behind the plane).
			return Vector3.Dot(normal, point) - Distance;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			// Evaluate the plane at the box's support corners: the corner most along
			// the normal (max signed distance) and the corner least along it (min).
			Vector3 min = bounds.Min;
			Vector3 max = bounds.Max;

			Vector3 positiveVertex = new Vector3(
				normal.X >= 0f ? max.X : min.X,
				normal.Y >= 0f ? max.Y : min.Y,
				normal.Z >= 0f ? max.Z : min.Z);

			Vector3 negativeVertex = new Vector3(
				normal.X >= 0f ? min.X : max.X,
				normal.Y >= 0f ? min.Y : max.Y,
				normal.Z >= 0f ? min.Z : max.Z);

			float d = Distance;

			if (Vector3.Dot(normal, positiveVertex) <= d)
				return EVolumeClassification.Inside;

			if (Vector3.Dot(normal, negativeVertex) > d)
				return EVolumeClassification.Outside;

			return EVolumeClassification.Intersecting;
		}
	}
}
