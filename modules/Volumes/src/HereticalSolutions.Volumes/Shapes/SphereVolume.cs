using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Sphere volume. Exact containment, exact signed distance.
	/// </summary>
	public sealed class SphereVolume : IVolume
	{
		private Vector3 center;
		private float radius;

		public SphereVolume(Vector3 center, float radius)
		{
			if (radius < 0f)
				throw new ArgumentOutOfRangeException(nameof(radius));

			this.center = center;
			this.radius = radius;
		}

		/// <summary>World-space center of the sphere.</summary>
		public Vector3 Center
		{
			get => center;
			set => center = value;
		}

		/// <summary>Radius of the sphere.</summary>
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

		/// <inheritdoc/>
		public AABB3 Bounds => AABB3.FromCenterRadius(center, radius);

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			return Vector3.DistanceSquared(point, center) <= radius * radius;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			return Vector3.Distance(point, center) - radius;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			// Closest point of the box to the sphere center.
			Vector3 closest = Vector3.Clamp(center, bounds.Min, bounds.Max);

			if (Vector3.DistanceSquared(closest, center) > radius * radius)
				return EVolumeClassification.Outside;

			// Farthest point of the box from the sphere center (corner-wise max).
			Vector3 d = Vector3.Max(
				Vector3.Abs(bounds.Min - center),
				Vector3.Abs(bounds.Max - center));

			if (d.LengthSquared() <= radius * radius)
				return EVolumeClassification.Inside;

			return EVolumeClassification.Intersecting;
		}
	}
}
