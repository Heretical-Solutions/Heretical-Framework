using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Finite cylinder volume (capped): axis segment
	/// [<see cref="BaseCenter"/>, <see cref="TopCenter"/>], radius <see cref="Radius"/>.
	/// Containment and signed distance are exact in cylinder-local space
	/// (standard capped-cylinder SDF).
	///
	/// APPROXIMATION (documented per spec): <see cref="Classify"/> mirrors
	/// <see cref="CapsuleVolume.Classify"/>: an exact conservative Outside test via
	/// the signed distance at the box center minus the box half diagonal (sound
	/// because the SDF is 1-Lipschitz), and an exact Inside test via the 8 corners
	/// (sound because a cylinder is convex). Uncertain boxes report
	/// <see cref="EVolumeClassification.Intersecting"/>.
	/// </summary>
	public sealed class CylinderVolume : IVolume
	{
		private Vector3 baseCenter;
		private Vector3 topCenter;
		private float radius;

		public CylinderVolume(Vector3 baseCenter, Vector3 topCenter, float radius)
		{
			if (radius < 0f)
				throw new ArgumentOutOfRangeException(nameof(radius));

			float length = (topCenter - baseCenter).Length();

			if (length < 1e-8f)
				throw new ArgumentException(
					"[CylinderVolume] Base and top centers must differ (degenerate axis)",
					nameof(topCenter));

			this.baseCenter = baseCenter;
			this.topCenter = topCenter;
			this.radius = radius;
		}

		/// <summary>Center of the bottom cap.</summary>
		public Vector3 BaseCenter
		{
			get => baseCenter;
			set
			{
				if ((topCenter - value).Length() < 1e-8f)
					throw new ArgumentException(
						"[CylinderVolume] Base and top centers must differ (degenerate axis)",
						nameof(value));

				baseCenter = value;
			}
		}

		/// <summary>Center of the top cap.</summary>
		public Vector3 TopCenter
		{
			get => topCenter;
			set
			{
				if ((value - baseCenter).Length() < 1e-8f)
					throw new ArgumentException(
						"[CylinderVolume] Base and top centers must differ (degenerate axis)",
						nameof(value));

				topCenter = value;
			}
		}

		/// <summary>Radius of the cylinder.</summary>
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

		/// <summary>Unit axis direction, base -> top.</summary>
		public Vector3 Axis => Vector3.Normalize(topCenter - baseCenter);

		/// <summary>Distance between the cap centers.</summary>
		public float Height => (topCenter - baseCenter).Length();

		/// <summary>
		/// Conservative hull: AABB of the axis segment expanded by the radius.
		/// (Exact only for axis-aligned cylinders; conservative otherwise.)
		/// </summary>
		public AABB3 Bounds
		{
			get
			{
				Vector3 min = Vector3.Min(baseCenter, topCenter);
				Vector3 max = Vector3.Max(baseCenter, topCenter);
				Vector3 r = new Vector3(radius);

				return new AABB3(min - r, max + r);
			}
		}

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			float radial = RadialDistance(point, out float axial);

			return radial <= radius && axial >= 0f && axial <= Height;
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			// Standard capped-cylinder SDF in (radial, axial) space.
			float radial = RadialDistance(point, out float axial);
			float halfHeight = Height * 0.5f;

			float dRadial = radial - radius;
			float dAxial = global::System.Math.Abs(axial - halfHeight) - halfHeight;

			float outside = new Vector2(
				global::System.Math.Max(dRadial, 0f),
				global::System.Math.Max(dAxial, 0f)).Length();

			float inside = global::System.Math.Min(global::System.Math.Max(dRadial, dAxial), 0f);

			return outside + inside;
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			Vector3 boxCenter = bounds.Center;
			Vector3 boxHalf = bounds.Size * 0.5f;

			// Outside: signed distance at the box center minus the box half diagonal is
			// still positive -> every box point is outside (the SDF is 1-Lipschitz, so
			// sd(q) >= sd(center) - |q - center| for any q in the box). Sound and tight
			// for boxes whose center is well clear of the surface.
			float centerSd = SignedDistanceToPoint(boxCenter);

			if (centerSd - boxHalf.Length() > 0f)
				return EVolumeClassification.Outside;

			// Inside: a cylinder is convex, so a box is inside iff all 8 corners are.
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(
					(i & 1) == 0 ? bounds.Min.X : bounds.Max.X,
					(i & 2) == 0 ? bounds.Min.Y : bounds.Max.Y,
					(i & 4) == 0 ? bounds.Min.Z : bounds.Max.Z);

				if (!ContainsPoint(corner))
					return EVolumeClassification.Intersecting;
			}

			return EVolumeClassification.Inside;
		}

		/// <summary>
		/// Distance from <paramref name="point"/> to the (infinite) cylinder axis line,
		/// plus the axial coordinate along [0, Height].
		/// </summary>
		private float RadialDistance(Vector3 point, out float axial)
		{
			Vector3 axis = Axis;

			Vector3 rel = point - baseCenter;

			axial = Vector3.Dot(rel, axis);

			Vector3 onAxis = baseCenter + axis * axial;

			return Vector3.Distance(point, onAxis);
		}

	}
}
