using System;
using System.Numerics;

namespace HereticalSolutions.Math
{
	/// <summary>
	/// Shared math helpers over <see cref="System.Numerics"/> types for
	/// engine-agnostic framework code. All angles in radians unless stated
	/// otherwise.
	/// </summary>
	public static class NumericsHelpers
	{
		public const float EPSILON = 1e-6f;

		public const float PI = MathF.PI;

		#region Scalars

		public static float Clamp01(float value)
		{
			return value < 0f ? 0f : (value > 1f ? 1f : value);
		}

		public static float Saturate(float value)
		{
			return Clamp01(value);
		}

		public static float Clamp(float value, float min, float max)
		{
			return value < min ? min : (value > max ? max : value);
		}

		/// <summary>
		/// Repeats <paramref name="value"/> over <paramref name="length"/>
		/// (result in [0, length)).
		/// </summary>
		public static float Repeat(float value, float length)
		{
			return Clamp(
				value - MathF.Floor(value / length) * length,
				0f,
				length);
		}

		/// <summary>
		/// Shortest signed difference between two angles in radians,
		/// result in (-π, π].
		/// </summary>
		public static float DeltaAngle(float current, float target)
		{
			float delta = Repeat(target - current, MathF.PI * 2f);

			if (delta > MathF.PI)
			{
				delta -= MathF.PI * 2f;
			}

			return delta;
		}

		public static float DegToRad(float degrees)
		{
			return degrees * (MathF.PI / 180f);
		}

		public static float RadToDeg(float radians)
		{
			return radians * (180f / MathF.PI);
		}

		public static float Rsqrt(float value)
		{
			return 1f / MathF.Sqrt(value);
		}

		public static float Lerp(float a, float b, float t)
		{
			return a + (b - a) * Clamp01(t);
		}

		public static float LerpUnclamped(float a, float b, float t)
		{
			return a + (b - a) * t;
		}

		#endregion

		#region Vectors

		/// <summary>
		/// Normalizes a vector, returning a fallback when the vector is
		/// near zero length (never produces NaN).
		/// </summary>
		public static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
		{
			float lengthSq = value.LengthSquared();

			if (lengthSq < EPSILON * EPSILON)
			{
				return fallback;
			}

			return value * Rsqrt(lengthSq);
		}

		public static Vector2 SafeNormalize(Vector2 value, Vector2 fallback)
		{
			float lengthSq = value.LengthSquared();

			if (lengthSq < EPSILON * EPSILON)
			{
				return fallback;
			}

			return value * Rsqrt(lengthSq);
		}

		/// <summary>
		/// Projects <paramref name="vector"/> onto the plane defined by
		/// <paramref name="planeNormal"/> (must be normalized).
		/// </summary>
		public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal)
		{
			return vector - planeNormal * Vector3.Dot(vector, planeNormal);
		}

		/// <summary>True when any component is NaN.</summary>
		public static bool AnyNaN(Vector3 value)
		{
			return float.IsNaN(value.X)
				|| float.IsNaN(value.Y)
				|| float.IsNaN(value.Z);
		}

		/// <summary>True when any component is NaN.</summary>
		public static bool AnyNaN(Quaternion value)
		{
			return float.IsNaN(value.X)
				|| float.IsNaN(value.Y)
				|| float.IsNaN(value.Z)
				|| float.IsNaN(value.W);
		}

		/// <summary>Exact component-wise equality (all four components).</summary>
		public static bool EqualsExact(Quaternion a, Quaternion b)
		{
			return a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.W == b.W;
		}

		/// <summary>Exact component-wise equality.</summary>
		public static bool EqualsExact(Vector3 a, Vector3 b)
		{
			return a.X == b.X && a.Y == b.Y && a.Z == b.Z;
		}

		#endregion

		#region Rotations

		public static Quaternion AxisAngle(Vector3 axis, float radians)
		{
			return Quaternion.CreateFromAxisAngle(axis, radians);
		}

		/// <summary>
		/// The shortest-arc rotation taking direction <paramref name="from"/>
		/// to direction <paramref name="to"/>. Both must be normalized.
		/// </summary>
		/// <remarks>
		/// The near-parallel and antiparallel cases are detected via the
		/// cross product magnitude (sin of the angle), NOT via the dot
		/// product: a dot-based early-out at 1-eps would skip tiny but
		/// representable corrections and create convergence fixed points.
		/// </remarks>
		public static Quaternion FromToRotation(Vector3 from, Vector3 to)
		{
			float dot = Vector3.Dot(from, to);

			Vector3 cross = Vector3.Cross(from, to);

			float crossLengthSq = cross.LengthSquared();

			if (crossLengthSq < 1e-12f)
			{
				if (dot > 0f)
				{
					// Parallel (or indistinguishable in float32).
					return Quaternion.Identity;
				}

				// Antiparallel: pick any axis perpendicular to 'from'.
				Vector3 axis = Vector3.Cross(from, Vector3.UnitX);

				if (axis.LengthSquared() < EPSILON)
				{
					axis = Vector3.Cross(from, Vector3.UnitY);
				}

				axis = Vector3.Normalize(axis);

				return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
			}

			// For normalized inputs: w = 1 + dot, xyz = cross. This is stable
			// everywhere except exactly at 180 degrees (handled above).
			var result = new Quaternion(cross.X, cross.Y, cross.Z, 1f + dot);

			return Quaternion.Normalize(result);
		}

		/// <summary>
		/// Decomposes a quaternion into axis and angle. The angle is
		/// normalized to [0, π] (shortest path).
		/// </summary>
		public static void ToAxisAngle(
			Quaternion value,
			out Vector3 axis,
			out float angle)
		{
			// Normalize to shortest path (w >= 0).
			if (value.W < 0f)
			{
				value = new Quaternion(-value.X, -value.Y, -value.Z, -value.W);
			}

			angle = 2f * MathF.Acos(Clamp(value.W, -1f, 1f));

			float sinHalf = MathF.Sqrt(1f - value.W * value.W);

			if (sinHalf < EPSILON)
			{
				axis = Vector3.UnitX;
			}
			else
			{
				axis = new Vector3(value.X, value.Y, value.Z) / sinHalf;
			}
		}

		/// <summary>
		/// Signed angle between two vectors around a reference axis
		/// (axis must be normalized), result in (-π, π].
		/// </summary>
		public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis)
		{
			float unsigned = Angle(from, to);

			float sign = MathF.Sign(Vector3.Dot(axis, Vector3.Cross(from, to)));

			return unsigned * sign;
		}

		/// <summary>
		/// Unsigned angle between two vectors in [0, π].
		/// </summary>
		public static float Angle(Vector3 from, Vector3 to)
		{
			float denominator = MathF.Sqrt(
				from.LengthSquared() * to.LengthSquared());

			if (denominator < EPSILON)
			{
				return 0f;
			}

			float dot = Clamp(Vector3.Dot(from, to) / denominator, -1f, 1f);

			return MathF.Acos(dot);
		}

		#endregion

		#region Matrix transforms

		public static Vector3 TransformPoint(Matrix4x4 matrix, Vector3 point)
		{
			return Vector3.Transform(point, matrix);
		}

		public static Vector3 TransformDirection(
			Matrix4x4 matrix,
			Vector3 direction)
		{
			return Vector3.TransformNormal(direction, matrix);
		}

		/// <summary>
		/// Builds a world matrix from position/rotation/scale
		/// (T·R·S order, matching Unity's TRS).
		/// </summary>
		public static Matrix4x4 TRS(
			Vector3 translation,
			Quaternion rotation,
			Vector3 scale)
		{
			return Matrix4x4.CreateScale(scale)
				* Matrix4x4.CreateFromQuaternion(rotation)
				* Matrix4x4.CreateTranslation(translation);
		}

		#endregion
	}
}
