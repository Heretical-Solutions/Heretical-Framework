using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Conversions between the WorldStreaming core's System.Numerics /
	/// SpacePartitioning value types and UnityEngine types.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Vectors and quaternions are component-preserving (no handedness
	/// flip — both stacks are left-handed for these value types).
	/// </para>
	/// <para>
	/// Matrices are converted with the component-preserving TRANSPOSE
	/// convention of the frustum stack's Unity matrix conversions
	/// (m(row, column) ↔ M(row+1)(column+1)): the core's frustum math uses
	/// the row-vector convention (<c>clip = point * matrix</c>), and a
	/// component-wise conversion of a Unity <c>projection * worldToCamera</c>
	/// product maps world points to exactly the same clip coordinates under
	/// it. This intentionally differs from the math stack's Unity
	/// conversions, whose transpose-TWICE convention matches Unity's
	/// column-vector storage layout — pick the conversion matching the
	/// convention of the consumer.
	/// </para>
	/// </remarks>
	public static class WorldStreamingUnityConversions
	{
		#region Vectors

		/// <summary>Converts a Unity vector to System.Numerics.</summary>
		public static Vector3 ToNumericsVector(UnityEngine.Vector3 value)
		{
			return new Vector3(value.x, value.y, value.z);
		}

		/// <summary>Converts a System.Numerics vector to Unity.</summary>
		public static UnityEngine.Vector3 ToUnityVector(Vector3 value)
		{
			return new UnityEngine.Vector3(value.X, value.Y, value.Z);
		}

		#endregion

		#region Quaternions

		/// <summary>Converts a Unity quaternion to System.Numerics.</summary>
		public static Quaternion ToNumericsQuaternion(UnityEngine.Quaternion value)
		{
			return new Quaternion(value.x, value.y, value.z, value.w);
		}

		/// <summary>Converts a System.Numerics quaternion to Unity.</summary>
		public static UnityEngine.Quaternion ToUnityQuaternion(Quaternion value)
		{
			return new UnityEngine.Quaternion(value.X, value.Y, value.Z, value.W);
		}

		#endregion

		#region Matrices

		/// <summary>
		/// Converts a Unity matrix to System.Numerics, component by
		/// component (m(row, column) → M(row+1)(column+1)) — the same
		/// convention as the frustum stack's Unity matrix conversions.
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
		/// component (M(row+1)(column+1) → m(row, column)).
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

		#region Bounds

		/// <summary>
		/// Converts Unity bounds to an <see cref="AABB3"/>.
		/// </summary>
		public static AABB3 ToAABB3(UnityEngine.Bounds bounds)
		{
			return new AABB3(
				ToNumericsVector(bounds.min),
				ToNumericsVector(bounds.max));
		}

		/// <summary>
		/// Converts an <see cref="AABB3"/> to Unity bounds.
		/// </summary>
		public static UnityEngine.Bounds ToUnityBounds(in AABB3 bounds)
		{
			return new UnityEngine.Bounds(
				ToUnityVector(bounds.Center),
				ToUnityVector(bounds.Size));
		}

		#endregion
	}
}
