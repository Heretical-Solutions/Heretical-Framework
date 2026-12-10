using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Default <see cref="IVolumeInstance"/>: a shape placed by position, rotation and
	/// near-uniform scale, with an arbitrary payload and a priority.
	/// Mutable; call <see cref="IVolumeRegistry.Update"/> after changing the transform
	/// of a registered instance.
	/// </summary>
	public sealed class VolumeInstance : IVolumeInstance
	{
		private const float MinScale = 1e-6f;

		private Vector3 position;
		private Quaternion rotation;
		private float scale;

		public VolumeInstance(
			IVolume shape,
			object payload = null,
			int priority = 0,
			Vector3 position = default,
			Quaternion rotation = default,
			float scale = 1f)
		{
			Shape = shape ?? throw new ArgumentNullException(nameof(shape));
			Payload = payload;
			Priority = priority;

			this.position = position;
			this.rotation = rotation == default ? Quaternion.Identity : Quaternion.Normalize(rotation);
			this.scale = global::System.Math.Max(scale, MinScale);
		}

		/// <inheritdoc/>
		public IVolume Shape { get; }

		/// <inheritdoc/>
		public object Payload { get; set; }

		/// <inheritdoc/>
		public int Priority { get; set; }

		/// <inheritdoc/>
		public Vector3 Position
		{
			get => position;
			set => position = value;
		}

		/// <inheritdoc/>
		public Quaternion Rotation
		{
			get => rotation;
			set => rotation = value == default ? Quaternion.Identity : Quaternion.Normalize(value);
		}

		/// <inheritdoc/>
		public float Scale
		{
			get => scale;
			set => scale = global::System.Math.Max(value, MinScale);
		}

		/// <inheritdoc/>
		public Vector3 WorldToLocal(Vector3 worldPoint)
		{
			return Vector3.Transform(
				worldPoint - position,
				Quaternion.Conjugate(rotation)) / scale;
		}

		/// <inheritdoc/>
		public Vector3 LocalToWorld(Vector3 localPoint)
		{
			return Vector3.Transform(localPoint * scale, rotation) + position;
		}

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 worldPoint)
		{
			return Shape.ContainsPoint(WorldToLocal(worldPoint));
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 worldPoint)
		{
			return Shape.SignedDistanceToPoint(WorldToLocal(worldPoint)) * scale;
		}

		/// <inheritdoc/>
		public AABB3 GetWorldBounds()
		{
			// World hull of the local bounds' 8 corners.
			AABB3 local = Shape.Bounds;

			Vector3 min = new Vector3(float.MaxValue);
			Vector3 max = new Vector3(float.MinValue);

			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(
					(i & 1) == 0 ? local.Min.X : local.Max.X,
					(i & 2) == 0 ? local.Min.Y : local.Max.Y,
					(i & 4) == 0 ? local.Min.Z : local.Max.Z);

				Vector3 world = LocalToWorld(corner);

				min = Vector3.Min(min, world);
				max = Vector3.Max(max, world);
			}

			return new AABB3(min, max);
		}

		/// <summary>
		/// Conservative local-space classification of a world-space query box:
		/// the box's corners are transformed to local space and the AABB they span is
		/// classified against the shape. Exact for unrotated instances; may
		/// conservatively report <see cref="EVolumeClassification.Intersecting"/> for
		/// rotated instances (the local AABB is an over-approximation of the rotated
		/// query region).
		/// </summary>
		public EVolumeClassification ClassifyWorldAABB(in AABB3 worldBounds)
		{
			Vector3 min = new Vector3(float.MaxValue);
			Vector3 max = new Vector3(float.MinValue);

			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(
					(i & 1) == 0 ? worldBounds.Min.X : worldBounds.Max.X,
					(i & 2) == 0 ? worldBounds.Min.Y : worldBounds.Max.Y,
					(i & 4) == 0 ? worldBounds.Min.Z : worldBounds.Max.Z);

				Vector3 local = WorldToLocal(corner);

				min = Vector3.Min(min, local);
				max = Vector3.Max(max, local);
			}

			var localBounds = new AABB3(min, max);

			return Shape.Classify(localBounds);
		}
	}
}
