using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Oriented box volume: center, half-extents, rotation (unit quaternion).
	/// Containment and signed distance are exact in box-local space.
	/// </summary>
	public sealed class ObbVolume : IVolume
	{
		private Vector3 center;
		private Vector3 halfExtents;
		private Quaternion rotation;

		public ObbVolume(Vector3 center, Vector3 halfExtents, Quaternion rotation)
		{
			if (halfExtents.X < 0f || halfExtents.Y < 0f || halfExtents.Z < 0f)
				throw new ArgumentOutOfRangeException(nameof(halfExtents));

			this.center = center;
			this.halfExtents = halfExtents;
			this.rotation = Quaternion.Normalize(rotation);
		}

		/// <summary>World-space center of the box.</summary>
		public Vector3 Center
		{
			get => center;
			set => center = value;
		}

		/// <summary>Half extents along the box's local axes.</summary>
		public Vector3 HalfExtents
		{
			get => halfExtents;
			set
			{
				if (value.X < 0f || value.Y < 0f || value.Z < 0f)
					throw new ArgumentOutOfRangeException(nameof(value));

				halfExtents = value;
			}
		}

		/// <summary>Orientation of the box (normalized on assignment).</summary>
		public Quaternion Rotation
		{
			get => rotation;
			set => rotation = Quaternion.Normalize(value);
		}

		/// <summary>
		/// Conservative world AABB: the axis-aligned hull of the 8 oriented corners.
		/// </summary>
		public AABB3 Bounds
		{
			get
			{
				// World-space extent of a rotated AABB: |R| * halfExtents (absolute rotation).
				Quaternion q = rotation;

				Vector3 axisX = Vector3.Transform(Vector3.UnitX, q);
				Vector3 axisY = Vector3.Transform(Vector3.UnitY, q);
				Vector3 axisZ = Vector3.Transform(Vector3.UnitZ, q);

				Vector3 worldHalf =
					Vector3.Abs(axisX) * halfExtents.X
					+ Vector3.Abs(axisY) * halfExtents.Y
					+ Vector3.Abs(axisZ) * halfExtents.Z;

				return new AABB3(center - worldHalf, center + worldHalf);
			}
		}

		/// <summary>Transforms a world point into box-local space.</summary>
		public Vector3 WorldToLocal(Vector3 worldPoint)
		{
			return Vector3.Transform(
				worldPoint - center,
				Quaternion.Conjugate(rotation));
		}

		/// <summary>Transforms a box-local point into world space.</summary>
		public Vector3 LocalToWorld(Vector3 localPoint)
		{
			return Vector3.Transform(localPoint, rotation) + center;
		}

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			Vector3 local = WorldToLocal(point);

			Vector3 a = Vector3.Abs(local);

			return a.X <= halfExtents.X
				&& a.Y <= halfExtents.Y
				&& a.Z <= halfExtents.Z;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			Vector3 local = WorldToLocal(point);

			Vector3 q = Vector3.Abs(local) - halfExtents;

			float outside = Vector3.Max(q, Vector3.Zero).Length();
			float inside = global::System.Math.Min(global::System.MathF.Max(q.X, global::System.MathF.Max(q.Y, q.Z)), 0f);

			return outside + inside;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			// Transform the query box's 8 corners into box-local space and classify the
			// local AABB they span against the local box. Conservative: local-space
			// containment implies world-space containment (rotation preserves the set),
			// but a rotated query box may span a larger local AABB than the original
			// region, so Inside/Outside answers stay exact while grazing rotated boxes
			// may report Intersecting.
			Vector3 min = bounds.Min;
			Vector3 max = bounds.Max;

			Vector3 localMin = new Vector3(float.MaxValue);
			Vector3 localMax = new Vector3(float.MinValue);

			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(
					(i & 1) == 0 ? min.X : max.X,
					(i & 2) == 0 ? min.Y : max.Y,
					(i & 4) == 0 ? min.Z : max.Z);

				Vector3 local = WorldToLocal(corner);

				localMin = Vector3.Min(localMin, local);
				localMax = Vector3.Max(localMax, local);
			}

			Vector3 he = halfExtents;
			Vector3 negHe = -he;

			// Local query AABB fully outside on any axis -> Outside.
			if (localMin.X > he.X || localMax.X < negHe.X
				|| localMin.Y > he.Y || localMax.Y < negHe.Y
				|| localMin.Z > he.Z || localMax.Z < negHe.Z)
				return EVolumeClassification.Outside;

			// Local query AABB fully inside the local box -> the (smaller) world box
			// is inside the world OBB.
			if (localMin.X >= negHe.X && localMax.X <= he.X
				&& localMin.Y >= negHe.Y && localMax.Y <= he.Y
				&& localMin.Z >= negHe.Z && localMax.Z <= he.Z)
				return EVolumeClassification.Inside;

			return EVolumeClassification.Intersecting;
		}
	}
}
