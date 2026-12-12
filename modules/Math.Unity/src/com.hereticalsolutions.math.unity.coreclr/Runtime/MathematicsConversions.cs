using System.Numerics;

using Unity.Mathematics;

namespace HereticalSolutions.Math.Unity
{
	/// <summary>
	/// Conversions between System.Numerics (framework math stack for
	/// engine-agnostic code) and Unity.Mathematics types (Burst/Jobs-facing
	/// code).
	/// </summary>
	public static class MathematicsConversions
	{
		/// <summary>
		/// Copies the components of a <see cref="Vector2"/> into a <see cref="float2"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>A mathematics vector with identical components.</returns>
		public static float2 ToMathematics(this Vector2 value)
		{
			return new float2(value.X, value.Y);
		}

		/// <summary>
		/// Copies the components of a <see cref="Vector3"/> into a <see cref="float3"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>A mathematics vector with identical components.</returns>
		public static float3 ToMathematics(this Vector3 value)
		{
			return new float3(value.X, value.Y, value.Z);
		}

		/// <summary>
		/// Copies the components of a <see cref="Vector4"/> into a <see cref="float4"/>.
		/// </summary>
		/// <param name="value">The numerics vector to convert.</param>
		/// <returns>A mathematics vector with identical components.</returns>
		public static float4 ToMathematics(this Vector4 value)
		{
			return new float4(value.X, value.Y, value.Z, value.W);
		}

		/// <summary>
		/// Copies the components of a <see cref="Quaternion"/> into a
		/// <see cref="quaternion"/>. The result is not normalized.
		/// </summary>
		/// <param name="value">The numerics quaternion to convert.</param>
		/// <returns>A mathematics quaternion with identical components.</returns>
		public static quaternion ToMathematics(this Quaternion value)
		{
			return new quaternion(value.X, value.Y, value.Z, value.W);
		}

		/// <summary>
		/// Copies the components of a <see cref="float2"/> into a <see cref="Vector2"/>.
		/// </summary>
		/// <param name="value">The mathematics vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector2 ToNumerics(this float2 value)
		{
			return new Vector2(value.x, value.y);
		}

		/// <summary>
		/// Copies the components of a <see cref="float3"/> into a <see cref="Vector3"/>.
		/// </summary>
		/// <param name="value">The mathematics vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector3 ToNumerics(this float3 value)
		{
			return new Vector3(value.x, value.y, value.z);
		}

		/// <summary>
		/// Copies the components of a <see cref="float4"/> into a <see cref="Vector4"/>.
		/// </summary>
		/// <param name="value">The mathematics vector to convert.</param>
		/// <returns>A numerics vector with identical components.</returns>
		public static Vector4 ToNumerics(this float4 value)
		{
			return new Vector4(value.x, value.y, value.z, value.w);
		}

		/// <summary>
		/// Exposes the components of a <see cref="quaternion"/> as a <see cref="Vector4"/>
		/// (x, y, z, w). The result is not normalized.
		/// </summary>
		/// <param name="value">The mathematics quaternion to convert.</param>
		/// <returns>A numerics vector holding the quaternion components.</returns>
		public static Vector4 ToNumerics(this quaternion value)
		{
			return new Vector4(value.value.x, value.value.y, value.value.z, value.value.w);
		}

		/// <summary>
		/// Copies the components of a <see cref="quaternion"/> into a
		/// <see cref="Quaternion"/>. The result is not normalized.
		/// </summary>
		/// <param name="value">The mathematics quaternion to convert.</param>
		/// <returns>A numerics quaternion with identical components.</returns>
		public static Quaternion ToNumericsQuaternion(this quaternion value)
		{
			return new Quaternion(value.value.x, value.value.y, value.value.z, value.value.w);
		}
	}
}
