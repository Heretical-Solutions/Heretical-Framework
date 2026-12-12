using System.Numerics;

namespace HereticalSolutions.Math.Unity
{
	/// <summary>
	/// Conversions between System.Numerics types (framework math stack for
	/// engine-agnostic code) and UnityEngine types.
	/// </summary>
	public static class UnityConversions
	{
		#region UnityEngine → System.Numerics

		/// <summary>
		/// Copies the components of an engine <see cref="UnityEngine.Vector2"/> into a
		/// <see cref="System.Numerics.Vector2"/>.
		/// </summary>
		/// <param name="value">The engine vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector2 ToNumerics(this UnityEngine.Vector2 value)
		{
			return new Vector2(value.x, value.y);
		}

		/// <summary>
		/// Copies the components of an engine <see cref="UnityEngine.Vector3"/> into a
		/// <see cref="System.Numerics.Vector3"/>.
		/// </summary>
		/// <param name="value">The engine vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector3 ToNumerics(this UnityEngine.Vector3 value)
		{
			return new Vector3(value.x, value.y, value.z);
		}

		/// <summary>
		/// Copies the components of an engine <see cref="UnityEngine.Vector4"/> into a
		/// <see cref="System.Numerics.Vector4"/>.
		/// </summary>
		/// <param name="value">The engine vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector4 ToNumerics(this UnityEngine.Vector4 value)
		{
			return new Vector4(value.x, value.y, value.z, value.w);
		}

		/// <summary>
		/// Copies the components of an engine <see cref="UnityEngine.Quaternion"/> into a
		/// <see cref="System.Numerics.Quaternion"/>. The result is not normalized.
		/// </summary>
		/// <param name="value">The engine quaternion to convert.</param>
		/// <returns>A numerics quaternion with identical components.</returns>
		public static Quaternion ToNumerics(this UnityEngine.Quaternion value)
		{
			return new Quaternion(value.x, value.y, value.z, value.w);
		}

		/// <summary>
		/// Converts an engine <see cref="UnityEngine.Matrix4x4"/> into a
		/// <see cref="System.Numerics.Matrix4x4"/>, transposing between the two storage
		/// conventions.
		/// </summary>
		/// <param name="value">The engine matrix to convert.</param>
		/// <returns>A numerics matrix holding the same transform.</returns>
		/// <remarks>
		/// Unity: row-major, translation in m03/m13/m23.
		/// System.Numerics: transposed convention, translation in M41/M42/M43.
		/// </remarks>
		public static Matrix4x4 ToNumerics(this UnityEngine.Matrix4x4 value)
		{
			// Unity: row-major, translation in m03/m13/m23.
			// System.Numerics: transposed convention, translation in M41/M42/M43.
			return new Matrix4x4(
				value.m00, value.m10, value.m20, value.m30,
				value.m01, value.m11, value.m21, value.m31,
				value.m02, value.m12, value.m22, value.m32,
				value.m03, value.m13, value.m23, value.m33);
		}

		/// <summary>
		/// Converts an engine <see cref="UnityEngine.Bounds"/> into a <see cref="Bounds3"/>
		/// built from its center and extents: min = center - extents, max = center + extents.
		/// </summary>
		/// <param name="value">The engine bounds to convert.</param>
		/// <returns>An axis-aligned bounds with the same volume.</returns>
		/// <remarks>
		/// The min/max values involve float subtraction and addition, so a round trip through
		/// this method can differ from the source bounds by an ULP; compare with a tolerance
		/// when exactness matters.
		/// </remarks>
		public static Bounds3 ToNumerics(this UnityEngine.Bounds value)
		{
			Vector3 center = value.center.ToNumerics();
			Vector3 extents = value.extents.ToNumerics();

			return Bounds3.FromMinMax(center - extents, center + extents);
		}

		/// <summary>
		/// Copies the channels of an engine <see cref="UnityEngine.Color32"/> into a
		/// <see cref="Color32"/>.
		/// </summary>
		/// <param name="value">The engine color to convert.</param>
		/// <returns>A color with identical channel values.</returns>
		public static Color32 ToNumerics(this UnityEngine.Color32 value)
		{
			return new Color32(value.r, value.g, value.b, value.a);
		}

		#endregion

		#region System.Numerics → UnityEngine

		/// <summary>
		/// Copies the components of a <see cref="System.Numerics.Vector2"/> into an engine
		/// <see cref="UnityEngine.Vector2"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>An engine vector with identical components.</returns>
		public static UnityEngine.Vector2 ToUnity(this Vector2 value)
		{
			return new UnityEngine.Vector2(value.X, value.Y);
		}

		/// <summary>
		/// Copies the components of a <see cref="System.Numerics.Vector3"/> into an engine
		/// <see cref="UnityEngine.Vector3"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>An engine vector with identical components.</returns>
		public static UnityEngine.Vector3 ToUnity(this Vector3 value)
		{
			return new UnityEngine.Vector3(value.X, value.Y, value.Z);
		}

		/// <summary>
		/// Copies the components of a <see cref="System.Numerics.Vector4"/> into an engine
		/// <see cref="UnityEngine.Vector4"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>An engine vector with identical components.</returns>
		public static UnityEngine.Vector4 ToUnity(this Vector4 value)
		{
			return new UnityEngine.Vector4(value.X, value.Y, value.Z, value.W);
		}

		/// <summary>
		/// Copies the components of a <see cref="System.Numerics.Quaternion"/> into an engine
		/// <see cref="UnityEngine.Quaternion"/>. The result is not normalized.
		/// </summary>
		/// <param name="value">The numerics quaternion to convert.</param>
		/// <returns>An engine quaternion with identical components.</returns>
		public static UnityEngine.Quaternion ToUnity(this Quaternion value)
		{
			return new UnityEngine.Quaternion(value.X, value.Y, value.Z, value.W);
		}

		/// <summary>
		/// Converts a <see cref="System.Numerics.Matrix4x4"/> into an engine
		/// <see cref="UnityEngine.Matrix4x4"/>, transposing back between the two storage
		/// conventions.
		/// </summary>
		/// <param name="value">The numerics matrix to convert.</param>
		/// <returns>An engine matrix holding the same transform.</returns>
		/// <remarks>
		/// Inverse of the numerics direction: translation moves from M41/M42/M43 back to
		/// m03/m13/m23.
		/// </remarks>
		public static UnityEngine.Matrix4x4 ToUnity(this Matrix4x4 value)
		{
			// Inverse of ToNumerics (transpose back).
			var result = new UnityEngine.Matrix4x4();

			result.m00 = value.M11; result.m10 = value.M12; result.m20 = value.M13; result.m30 = value.M14;
			result.m01 = value.M21; result.m11 = value.M22; result.m21 = value.M23; result.m31 = value.M24;
			result.m02 = value.M31; result.m12 = value.M32; result.m22 = value.M33; result.m32 = value.M34;
			result.m03 = value.M41; result.m13 = value.M42; result.m23 = value.M43; result.m33 = value.M44;

			return result;
		}

		/// <summary>
		/// Converts a <see cref="Bounds3"/> into an engine <see cref="UnityEngine.Bounds"/>
		/// built from its center and full size (the engine constructor takes center and size,
		/// not center and extents).
		/// </summary>
		/// <param name="value">The numerics bounds to convert.</param>
		/// <returns>An engine bounds with the same volume.</returns>
		/// <remarks>
		/// The center and size involve float arithmetic, so a round trip through this method
		/// can differ from the source bounds by an ULP; compare with a tolerance when
		/// exactness matters.
		/// </remarks>
		public static UnityEngine.Bounds ToUnity(this Bounds3 value)
		{
			return new UnityEngine.Bounds(
				value.Center.ToUnity(),
				value.Size.ToUnity());
		}

		/// <summary>
		/// Copies the channels of a <see cref="Color32"/> into an engine
		/// <see cref="UnityEngine.Color32"/>.
		/// </summary>
		/// <param name="value">The color to convert.</param>
		/// <returns>An engine color with identical channel values.</returns>
		public static UnityEngine.Color32 ToUnity(this Color32 value)
		{
			return new UnityEngine.Color32(value.R, value.G, value.B, value.A);
		}

		#endregion
	}
}
