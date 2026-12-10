using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Axis-aligned box volume: thin wrapper over <see cref="AABB3"/>.
	/// Exact containment, exact signed distance, exact classification.
	/// </summary>
	public sealed class BoxVolume : IVolume
	{
		private AABB3 box;

		public BoxVolume(in AABB3 box)
		{
			this.box = box;
		}

		public BoxVolume(Vector3 min, Vector3 max)
		{
			box = new AABB3(min, max);
		}

		/// <summary>The wrapped axis-aligned box.</summary>
		public AABB3 Box
		{
			get => box;
			set => box = value;
		}

		/// <inheritdoc/>
		public AABB3 Bounds => box;

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			return box.Contains(point);
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			// Standard AABB signed distance: length of the outside offset, minus the
			// smallest inside clearance when contained.
			Vector3 center = box.Center;
			Vector3 half = box.Size * 0.5f;

			Vector3 d = point - center;
			Vector3 q = Vector3.Abs(d) - half;

			float outside = Vector3.Max(q, Vector3.Zero).Length();
			float inside = global::System.Math.Min(global::System.MathF.Max(q.X, global::System.MathF.Max(q.Y, q.Z)), 0f);

			return outside + inside;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			if (!box.Intersects(bounds))
				return EVolumeClassification.Outside;

			if (box.Contains(bounds))
				return EVolumeClassification.Inside;

			return EVolumeClassification.Intersecting;
		}
	}
}
