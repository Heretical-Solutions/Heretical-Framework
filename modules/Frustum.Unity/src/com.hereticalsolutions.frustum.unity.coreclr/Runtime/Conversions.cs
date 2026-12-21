using System.Numerics;

namespace HereticalSolutions.Frustum.Unity
{
	/// <summary>
	/// Conversions between the engine-agnostic frustum types
	/// (System.Numerics based) and UnityEngine types.
	/// </summary>
	/// <remarks>
	/// Matrix conversion is component-by-component (M11 -> m00, etc.). The
	/// engine-agnostic frustum math uses the row-vector convention
	/// (<c>clip = point * matrix</c>), matching
	/// <see cref="Vector3.Transform(UnityEngine.Vector3, Matrix4x4)"/>;
	/// Unity's own shader path uses column vectors with transposed
	/// matrices, but <c>Camera.worldToCameraMatrix</c> /
	/// <c>Camera.projectionMatrix</c> composed as
	/// <c>projection * worldToCamera</c> and converted component-wise give
	/// exactly the matrix that maps a world point to the same clip
	/// coordinates under the row-vector convention.
	/// </remarks>
	public static class FrustumUnityConversions
	{
		#region Vectors

		/// <summary>Converts a Unity vector to System.Numerics.</summary>
		public static Vector3 ToNumericsVector(UnityEngine.Vector3 v)
		{
			return new Vector3(v.x, v.y, v.z);
		}

		/// <summary>Converts a System.Numerics vector to Unity.</summary>
		public static UnityEngine.Vector3 ToUnityVector(Vector3 v)
		{
			return new UnityEngine.Vector3(v.X, v.Y, v.Z);
		}

		/// <summary>Converts a Unity quaternion to System.Numerics.</summary>
		public static Quaternion ToNumericsQuaternion(UnityEngine.Quaternion q)
		{
			return new Quaternion(q.x, q.y, q.z, q.w);
		}

		/// <summary>Converts a System.Numerics quaternion to Unity.</summary>
		public static UnityEngine.Quaternion ToUnityQuaternion(Quaternion q)
		{
			return new UnityEngine.Quaternion(q.X, q.Y, q.Z, q.W);
		}

		#endregion

		#region Matrices

		/// <summary>
		/// Converts a Unity matrix to System.Numerics, component by
		/// component (m(row, column) -> M(row+1)(column+1)).
		/// </summary>
		public static Matrix4x4 ToNumericsMatrix(UnityEngine.Matrix4x4 m)
		{
			return new Matrix4x4(
				m.m00, m.m01, m.m02, m.m03,
				m.m10, m.m11, m.m12, m.m13,
				m.m20, m.m21, m.m22, m.m23,
				m.m30, m.m31, m.m32, m.m33);
		}

		/// <summary>
		/// Converts a System.Numerics matrix to Unity, component by
		/// component (M(row+1)(column+1) -> m(row, column)).
		/// </summary>
		public static UnityEngine.Matrix4x4 ToUnityMatrix(in Matrix4x4 m)
		{
			UnityEngine.Matrix4x4 result;

			result.m00 = m.M11; result.m01 = m.M12; result.m02 = m.M13; result.m03 = m.M14;
			result.m10 = m.M21; result.m11 = m.M22; result.m12 = m.M23; result.m13 = m.M24;
			result.m20 = m.M31; result.m21 = m.M32; result.m22 = m.M33; result.m23 = m.M34;
			result.m30 = m.M41; result.m31 = m.M42; result.m32 = m.M43; result.m33 = m.M44;

			return result;
		}

		#endregion

		#region Planes

		/// <summary>
		/// Converts a Unity plane to <see cref="Plane3"/> (normalized).
		/// Unity planes store <c>distance</c> as the NEGATIVE of the
		/// <c>d</c> coefficient in <c>dot(normal, p) + d = 0</c>.
		/// </summary>
		public static Plane3 ToPlane3(UnityEngine.Plane plane)
		{
			return new Plane3(
				ToNumericsVector(plane.normal),
				-plane.distance).Normalized();
		}

		/// <summary>
		/// Converts a <see cref="Plane3"/> to a Unity plane.
		/// </summary>
		public static UnityEngine.Plane ToUnityPlane(in Plane3 plane)
		{
			return new UnityEngine.Plane(
				ToUnityVector(plane.Normal),
				-plane.Distance);
		}

		/// <summary>
		/// Writes the six frustum planes as Unity planes into
		/// <paramref name="destination"/> in <see cref="EFrustumPlane"/>
		/// order (left, right, bottom, top, near, far). Allocation-free.
		/// </summary>
		public static void GetUnityPlanes(in Frustum3 frustum, UnityEngine.Plane[] destination)
		{
			destination[0] = ToUnityPlane(in frustum.Left);
			destination[1] = ToUnityPlane(in frustum.Right);
			destination[2] = ToUnityPlane(in frustum.Bottom);
			destination[3] = ToUnityPlane(in frustum.Top);
			destination[4] = ToUnityPlane(in frustum.Near);
			destination[5] = ToUnityPlane(in frustum.Far);
		}

		/// <summary>
		/// Builds a frustum from six Unity planes in
		/// <see cref="EFrustumPlane"/> order (left, right, bottom, top,
		/// near, far) — the same order
		/// <c>UnityEngine.GeometryUtility.CalculateFrustumPlanes</c> uses.
		/// </summary>
		public static Frustum3 FromUnityPlanes(UnityEngine.Plane[] planes)
		{
			return new Frustum3(
				ToPlane3(planes[0]),
				ToPlane3(planes[1]),
				ToPlane3(planes[2]),
				ToPlane3(planes[3]),
				ToPlane3(planes[4]),
				ToPlane3(planes[5]));
		}

		#endregion

		#region Bounds

		/// <summary>
		/// Converts Unity bounds to an <see cref="SpacePartitioning.AABB3"/>.
		/// </summary>
		public static SpacePartitioning.AABB3 ToAABB3(UnityEngine.Bounds bounds)
		{
			Vector3 min = ToNumericsVector(bounds.min);
			Vector3 max = ToNumericsVector(bounds.max);

			return new SpacePartitioning.AABB3(min, max);
		}

		/// <summary>
		/// Converts an <see cref="SpacePartitioning.AABB3"/> to Unity
		/// bounds.
		/// </summary>
		public static UnityEngine.Bounds ToUnityBounds(in SpacePartitioning.AABB3 bounds)
		{
			return new UnityEngine.Bounds(
				ToUnityVector(bounds.Center),
				ToUnityVector(bounds.Size));
		}

		#endregion
	}
}
