using System.Numerics;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Base streaming-volume adapter over an <see cref="IVolume"/> shape from
	/// the Volumes module. Containment/intersection classifications are exact
	/// per shape; <see cref="DistanceTo"/> is the exact unsigned distance for
	/// the exact shapes (sphere, box) and a documented overestimate for
	/// approximate ones — never an underestimate.
	/// </summary>
	public abstract class StreamingVolumeBase : IStreamingVolume
	{
		/// <summary>The wrapped shape.</summary>
		public abstract IVolume Shape { get; }

		/// <inheritdoc/>
		public virtual AABB3 Bounds => Shape.Bounds;

		/// <inheritdoc/>
		public virtual bool Intersects(in AABB3 bounds)
		{
			return Shape.Classify(in bounds) != EVolumeClassification.Outside;
		}

		/// <inheritdoc/>
		public virtual bool FullyContains(in AABB3 bounds)
		{
			return Shape.Classify(in bounds) == EVolumeClassification.Inside;
		}

		/// <inheritdoc/>
		public abstract float DistanceTo(in AABB3 bounds);

		/// <summary>
		/// Unsigned distance from a point to an AABB (0 when inside).
		/// </summary>
		protected static float DistancePointToAABB(Vector3 point, in AABB3 bounds)
		{
			Vector3 closest = Vector3.Clamp(point, bounds.Min, bounds.Max);

			return Vector3.Distance(point, closest);
		}

		/// <summary>
		/// True when the point lies inside the box.
		/// </summary>
		protected static bool PointInAABB(Vector3 point, in AABB3 bounds)
		{
			return bounds.Contains(point);
		}
	}
}
