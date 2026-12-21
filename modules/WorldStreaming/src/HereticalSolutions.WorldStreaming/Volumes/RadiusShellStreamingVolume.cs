using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Radius-shell streaming volume: everything within
	/// <see cref="Radius"/> of <see cref="Center"/>. Exact intersection,
	/// containment and distance. Wraps <see cref="SphereVolume"/>.
	/// </summary>
	public sealed class RadiusShellStreamingVolume : StreamingVolumeBase
	{
		private readonly SphereVolume sphere;

		public RadiusShellStreamingVolume(Vector3 center, float radius)
		{
			if (radius < 0f)
				throw new ArgumentOutOfRangeException(nameof(radius));

			sphere = new SphereVolume(center, radius);
		}

		/// <summary>World-space (streaming-space) center.</summary>
		public Vector3 Center
		{
			get => sphere.Center;
			set => sphere.Center = value;
		}

		/// <summary>Radius of the shell.</summary>
		public float Radius
		{
			get => sphere.Radius;
			set => sphere.Radius = value;
		}

		/// <inheritdoc/>
		public override IVolume Shape => sphere;

		/// <inheritdoc/>
		public override float DistanceTo(in AABB3 bounds)
		{
			// Exact: closest point of the box to the center, minus radius,
			// clamped at zero (intersecting boxes report 0).
			float centerToBox = DistancePointToAABB(sphere.Center, in bounds);

			float distance = centerToBox - sphere.Radius;

			return distance > 0f ? distance : 0f;
		}
	}
}
