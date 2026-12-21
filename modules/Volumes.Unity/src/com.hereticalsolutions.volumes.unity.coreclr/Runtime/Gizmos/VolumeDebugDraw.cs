using UnityEngine;

namespace HereticalSolutions.Volumes.Unity
{
	/// <summary>
	/// Gizmo drawing for volumes (editor only). All methods draw with the current
	/// <see cref="Gizmos.color"/> unless an explicit color is passed, and restore any
	/// global gizmo state they touch.
	/// </summary>
	public static class VolumeDebugDraw
	{
		private const int CircleSegments = 32;

		/// <summary>
		/// Draws a shape placed by the given transform. The shape's geometry is in the
		/// transform's local space; rotation is applied via the gizmo matrix and the
		/// max scale component is folded into the drawn sizes (matching
		/// <see cref="VolumeInstanceBehaviour"/>'s near-uniform scale convention).
		/// </summary>
		public static void DrawShape(IVolume shape, Transform transform, Color color)
		{
			Color previousColor = Gizmos.color;
			Matrix4x4 previousMatrix = Gizmos.matrix;

			Gizmos.color = color;
			Gizmos.matrix = Matrix4x4.TRS(
				transform.position,
				transform.rotation,
				Vector3.one);

			try
			{
				DrawShapeLocal(shape, MaxScaleComponent(transform.lossyScale));
			}
			finally
			{
				Gizmos.matrix = previousMatrix;
				Gizmos.color = previousColor;
			}
		}

		/// <summary>
		/// Draws a shape in the CURRENT gizmo matrix's local space (no transform).
		/// </summary>
		public static void DrawShapeLocal(IVolume shape, float scale = 1f)
		{
			switch (shape)
			{
				case SphereVolume sphere:
					DrawSphere(sphere.Center.ToUnity(), sphere.Radius * scale);
					break;

				case BoxVolume box:
					Gizmos.DrawWireCube(
						box.Box.Center.ToUnity(),
						box.Box.Size.ToUnity() * scale);
					break;

				case ObbVolume obb:
				{
					Matrix4x4 previousMatrix = Gizmos.matrix;

					Gizmos.matrix = previousMatrix * Matrix4x4.TRS(
						obb.Center.ToUnity(),
						obb.Rotation.ToUnity(),
						Vector3.one);

					try
					{
						Gizmos.DrawWireCube(Vector3.zero, (obb.HalfExtents * 2f * scale).ToUnity());
					}
					finally
					{
						Gizmos.matrix = previousMatrix;
					}

					break;
				}

				case CapsuleVolume capsule:
					DrawCapsule(
						capsule.SegmentStart.ToUnity(),
						capsule.SegmentEnd.ToUnity(),
						capsule.Radius * scale);
					break;

				case CylinderVolume cylinder:
					DrawCylinder(
						cylinder.BaseCenter.ToUnity(),
						cylinder.TopCenter.ToUnity(),
						cylinder.Radius * scale);
					break;

				case PlaneVolume plane:
					DrawPlane(plane.PointOnPlane.ToUnity(), plane.Normal.ToUnity(), 1f * scale);
					break;

				default:
					// Composites, inversions, custom shapes: draw the conservative bounds.
					Gizmos.DrawWireCube(
						shape.Bounds.Center.ToUnity(),
						shape.Bounds.Size.ToUnity() * scale);
					break;
			}
		}

		/// <summary>Draws a world-space wire AABB.</summary>
		public static void DrawAABB(in SpacePartitioning.AABB3 bounds, Color color)
		{
			Color previousColor = Gizmos.color;

			Gizmos.color = color;

			Gizmos.DrawWireCube(bounds.Center.ToUnity(), bounds.Size.ToUnity());

			Gizmos.color = previousColor;
		}

		/// <summary>Draws a wire sphere approximation (3 axis circles).</summary>
		public static void DrawSphere(Vector3 center, float radius)
		{
			DrawCircle(center, Vector3.up, radius);
			DrawCircle(center, Vector3.right, radius);
			DrawCircle(center, Vector3.forward, radius);
		}

		/// <summary>Draws a capsule: two hemisphere hint circles + spine lines.</summary>
		public static void DrawCapsule(Vector3 a, Vector3 b, float radius)
		{
			Vector3 axis = b - a;
			float length = axis.magnitude;

			if (length < 1e-6f)
			{
				DrawSphere(a, radius);
				return;
			}

			Vector3 dir = axis / length;

			BuildOrthonormalBasis(dir, out Vector3 right, out Vector3 forward);

			// Side lines along the axis.
			Gizmos.DrawLine(a + right * radius, b + right * radius);
			Gizmos.DrawLine(a - right * radius, b - right * radius);
			Gizmos.DrawLine(a + forward * radius, b + forward * radius);
			Gizmos.DrawLine(a - forward * radius, b - forward * radius);

			// End rings (plane containing the axis) and cap hint rings (perpendicular).
			DrawCircle(a, right, radius);
			DrawCircle(a, forward, radius);
			DrawCircle(b, right, radius);
			DrawCircle(b, forward, radius);
			DrawCircle(a, dir, radius);
			DrawCircle(b, dir, radius);
		}

		/// <summary>Draws a capped cylinder: two cap circles + side lines.</summary>
		public static void DrawCylinder(Vector3 a, Vector3 b, float radius)
		{
			Vector3 axis = b - a;
			float length = axis.magnitude;

			if (length < 1e-6f)
			{
				DrawCircle(a, Vector3.up, radius);
				return;
			}

			Vector3 dir = axis / length;

			BuildOrthonormalBasis(dir, out Vector3 right, out Vector3 forward);

			DrawCircle(a, dir, radius);
			DrawCircle(b, dir, radius);

			Gizmos.DrawLine(a + right * radius, b + right * radius);
			Gizmos.DrawLine(a - right * radius, b - right * radius);
			Gizmos.DrawLine(a + forward * radius, b + forward * radius);
			Gizmos.DrawLine(a - forward * radius, b - forward * radius);
		}

		/// <summary>
		/// Draws a plane hint: a quad grid centered at the point, perpendicular to the
		/// normal, plus a normal arrow pointing OUT of the volume.
		/// </summary>
		public static void DrawPlane(Vector3 point, Vector3 normal, float halfSize)
		{
			if (normal.sqrMagnitude < 1e-8f)
				return;

			normal.Normalize();

			BuildOrthonormalBasis(normal, out Vector3 right, out Vector3 forward);

			const int gridLines = 2; // lines per side

			for (int i = -gridLines; i <= gridLines; i++)
			{
				float t = i * (halfSize / gridLines);

				Gizmos.DrawLine(
					point + right * t - forward * halfSize,
					point + right * t + forward * halfSize);

				Gizmos.DrawLine(
					point + forward * t - right * halfSize,
					point + forward * t + right * halfSize);
			}

			Gizmos.DrawLine(point, point + normal * halfSize * 0.5f);
		}

		/// <summary>Draws a wire circle around <paramref name="axis"/>.</summary>
		public static void DrawCircle(Vector3 center, Vector3 axis, float radius)
		{
			if (axis.sqrMagnitude < 1e-8f)
				return;

			axis.Normalize();

			BuildOrthonormalBasis(axis, out Vector3 u, out Vector3 v);

			Vector3 previous = center + u * radius;

			for (int i = 1; i <= CircleSegments; i++)
			{
				float angle = i * (Mathf.PI * 2f) / CircleSegments;

				Vector3 next = center + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;

				Gizmos.DrawLine(previous, next);

				previous = next;
			}
		}

		private static void BuildOrthonormalBasis(Vector3 axis, out Vector3 u, out Vector3 v)
		{
			Vector3 helper = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;

			u = Vector3.Cross(axis, helper).normalized;
			v = Vector3.Cross(axis, u).normalized;
		}

		private static float MaxScaleComponent(Vector3 scale)
		{
			return Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
		}
	}
}
