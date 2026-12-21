using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Recomputes non-<see cref="ETangentMode.Free"/> key tangents for the
	/// Hermite curve types (Float/Vec2/Vec3/Vec4). Tangents are stored as
	/// slopes (value per second); the evaluator multiplies them by the
	/// segment duration (Particles precedent).
	/// </summary>
	/// <remarks>
	/// Mode rules:
	/// <list type="bullet">
	/// <item><see cref="ETangentMode.Flat"/>: both tangents 0.</item>
	/// <item><see cref="ETangentMode.Linear"/>: out-tangent = slope to the
	/// next key, in-tangent = slope from the previous key (one-sided at
	/// endpoints, the missing side is 0).</item>
	/// <item><see cref="ETangentMode.Auto"/>: Catmull-Rom-style tangent
	/// (v[i+1] − v[i−1]) / (t[i+1] − t[i−1]); one-sided linear at the open
	/// endpoints (out = forward slope, in = 0 at the start; in = backward
	/// slope, out = 0 at the end).</item>
	/// <item><see cref="ETangentMode.Free"/>: stored tangents untouched.</item>
	/// </list>
	/// </remarks>
	internal static class TangentSolver
	{
		#region Float

		/// <summary>Re-solves every key's tangents.</summary>
		public static void ResolveAll(List<FloatKey> keys)
		{
			ResolveRange(keys, 0, keys.Count - 1);
		}

		/// <summary>
		/// Re-solves the tangents of the key at <paramref name="index"/> and
		/// its immediate neighbours (a key's Auto/Linear tangents depend on
		/// adjacent keys).
		/// </summary>
		public static void ResolveAround(List<FloatKey> keys, int index)
		{
			ResolveRange(keys, index - 1, index + 1);
		}

		/// <summary>
		/// Re-solves the tangents of keys in [from, to] (inclusive, clamped
		/// to the valid range).
		/// </summary>
		public static void ResolveRange(List<FloatKey> keys, int from, int to)
		{
			int count = keys.Count;

			from = global::System.Math.Max(from, 0);
			to = global::System.Math.Min(to, count - 1);

			for (int i = from; i <= to; i++)
			{
				ResolveKey(keys, i);
			}
		}

		private static void ResolveKey(List<FloatKey> keys, int i)
		{
			FloatKey k = keys[i];

			switch (k.Mode)
			{
				case ETangentMode.Flat:

					k.InTangent = 0f;
					k.OutTangent = 0f;
					keys[i] = k;

					break;

				case ETangentMode.Linear:

					k.OutTangent = (i < keys.Count - 1)
						? Slope(keys[i].Time, keys[i].Value, keys[i + 1].Time, keys[i + 1].Value)
						: 0f;

					k.InTangent = (i > 0)
						? Slope(keys[i - 1].Time, keys[i - 1].Value, keys[i].Time, keys[i].Value)
						: 0f;

					keys[i] = k;

					break;

				case ETangentMode.Auto:

					ComputeAutoTangents(keys, i, out float inT, out float outT);

					k.InTangent = inT;
					k.OutTangent = outT;
					keys[i] = k;

					break;

				default: // Free — stored tangents untouched.

					break;
			}
		}

		private static void ComputeAutoTangents(
			List<FloatKey> keys,
			int i,
			out float inTangent,
			out float outTangent)
		{
			int count = keys.Count;

			if (count < 2)
			{
				inTangent = 0f;
				outTangent = 0f;

				return;
			}

			if (i == 0)
			{
				// Open start: one-sided linear out-tangent.
				inTangent = 0f;
				outTangent = Slope(
					keys[0].Time, keys[0].Value,
					keys[1].Time, keys[1].Value);

				return;
			}

			if (i >= count - 1)
			{
				// Open end: one-sided linear in-tangent.
				inTangent = Slope(
					keys[count - 2].Time, keys[count - 2].Value,
					keys[count - 1].Time, keys[count - 1].Value);
				outTangent = 0f;

				return;
			}

			// Catmull-Rom: (v[i+1] − v[i−1]) / (t[i+1] − t[i−1]).
			float tangent = Slope(
				keys[i - 1].Time, keys[i - 1].Value,
				keys[i + 1].Time, keys[i + 1].Value);

			inTangent = tangent;
			outTangent = tangent;
		}

		private static float Slope(float ta, float va, float tb, float vb)
		{
			float dt = tb - ta;

			return (dt > NumericsHelpers.EPSILON)
				? (vb - va) / dt
				: 0f;
		}

		#endregion

		#region Vec2

		/// <summary>Re-solves every key's tangents.</summary>
		public static void ResolveAll(List<Vec2Key> keys)
		{
			ResolveRange(keys, 0, keys.Count - 1);
		}

		/// <summary>
		/// Re-solves the tangents of the key at <paramref name="index"/> and
		/// its immediate neighbours.
		/// </summary>
		public static void ResolveAround(List<Vec2Key> keys, int index)
		{
			ResolveRange(keys, index - 1, index + 1);
		}

		/// <summary>
		/// Re-solves the tangents of keys in [from, to] (inclusive, clamped
		/// to the valid range).
		/// </summary>
		public static void ResolveRange(List<Vec2Key> keys, int from, int to)
		{
			int count = keys.Count;

			from = global::System.Math.Max(from, 0);
			to = global::System.Math.Min(to, count - 1);

			for (int i = from; i <= to; i++)
			{
				ResolveKey(keys, i);
			}
		}

		private static void ResolveKey(List<Vec2Key> keys, int i)
		{
			Vec2Key k = keys[i];

			switch (k.Mode)
			{
				case ETangentMode.Flat:

					k.InTangent = Vector2.Zero;
					k.OutTangent = Vector2.Zero;
					keys[i] = k;

					break;

				case ETangentMode.Linear:

					k.OutTangent = (i < keys.Count - 1)
						? Slope(keys[i].Time, keys[i].Value, keys[i + 1].Time, keys[i + 1].Value)
						: Vector2.Zero;

					k.InTangent = (i > 0)
						? Slope(keys[i - 1].Time, keys[i - 1].Value, keys[i].Time, keys[i].Value)
						: Vector2.Zero;

					keys[i] = k;

					break;

				case ETangentMode.Auto:

					ComputeAutoTangents(keys, i, out Vector2 inT, out Vector2 outT);

					k.InTangent = inT;
					k.OutTangent = outT;
					keys[i] = k;

					break;

				default: // Free — stored tangents untouched.

					break;
			}
		}

		private static void ComputeAutoTangents(
			List<Vec2Key> keys,
			int i,
			out Vector2 inTangent,
			out Vector2 outTangent)
		{
			int count = keys.Count;

			if (count < 2)
			{
				inTangent = Vector2.Zero;
				outTangent = Vector2.Zero;

				return;
			}

			if (i == 0)
			{
				inTangent = Vector2.Zero;
				outTangent = Slope(
					keys[0].Time, keys[0].Value,
					keys[1].Time, keys[1].Value);

				return;
			}

			if (i >= count - 1)
			{
				inTangent = Slope(
					keys[count - 2].Time, keys[count - 2].Value,
					keys[count - 1].Time, keys[count - 1].Value);
				outTangent = Vector2.Zero;

				return;
			}

			Vector2 tangent = Slope(
				keys[i - 1].Time, keys[i - 1].Value,
				keys[i + 1].Time, keys[i + 1].Value);

			inTangent = tangent;
			outTangent = tangent;
		}

		private static Vector2 Slope(float ta, Vector2 va, float tb, Vector2 vb)
		{
			float dt = tb - ta;

			return (dt > NumericsHelpers.EPSILON)
				? (vb - va) / dt
				: Vector2.Zero;
		}

		#endregion

		#region Vec3

		/// <summary>Re-solves every key's tangents.</summary>
		public static void ResolveAll(List<Vec3Key> keys)
		{
			ResolveRange(keys, 0, keys.Count - 1);
		}

		/// <summary>
		/// Re-solves the tangents of the key at <paramref name="index"/> and
		/// its immediate neighbours.
		/// </summary>
		public static void ResolveAround(List<Vec3Key> keys, int index)
		{
			ResolveRange(keys, index - 1, index + 1);
		}

		/// <summary>
		/// Re-solves the tangents of keys in [from, to] (inclusive, clamped
		/// to the valid range).
		/// </summary>
		public static void ResolveRange(List<Vec3Key> keys, int from, int to)
		{
			int count = keys.Count;

			from = global::System.Math.Max(from, 0);
			to = global::System.Math.Min(to, count - 1);

			for (int i = from; i <= to; i++)
			{
				ResolveKey(keys, i);
			}
		}

		private static void ResolveKey(List<Vec3Key> keys, int i)
		{
			Vec3Key k = keys[i];

			switch (k.Mode)
			{
				case ETangentMode.Flat:

					k.InTangent = Vector3.Zero;
					k.OutTangent = Vector3.Zero;
					keys[i] = k;

					break;

				case ETangentMode.Linear:

					k.OutTangent = (i < keys.Count - 1)
						? Slope(keys[i].Time, keys[i].Value, keys[i + 1].Time, keys[i + 1].Value)
						: Vector3.Zero;

					k.InTangent = (i > 0)
						? Slope(keys[i - 1].Time, keys[i - 1].Value, keys[i].Time, keys[i].Value)
						: Vector3.Zero;

					keys[i] = k;

					break;

				case ETangentMode.Auto:

					ComputeAutoTangents(keys, i, out Vector3 inT, out Vector3 outT);

					k.InTangent = inT;
					k.OutTangent = outT;
					keys[i] = k;

					break;

				default: // Free — stored tangents untouched.

					break;
			}
		}

		private static void ComputeAutoTangents(
			List<Vec3Key> keys,
			int i,
			out Vector3 inTangent,
			out Vector3 outTangent)
		{
			int count = keys.Count;

			if (count < 2)
			{
				inTangent = Vector3.Zero;
				outTangent = Vector3.Zero;

				return;
			}

			if (i == 0)
			{
				inTangent = Vector3.Zero;
				outTangent = Slope(
					keys[0].Time, keys[0].Value,
					keys[1].Time, keys[1].Value);

				return;
			}

			if (i >= count - 1)
			{
				inTangent = Slope(
					keys[count - 2].Time, keys[count - 2].Value,
					keys[count - 1].Time, keys[count - 1].Value);
				outTangent = Vector3.Zero;

				return;
			}

			Vector3 tangent = Slope(
				keys[i - 1].Time, keys[i - 1].Value,
				keys[i + 1].Time, keys[i + 1].Value);

			inTangent = tangent;
			outTangent = tangent;
		}

		private static Vector3 Slope(float ta, Vector3 va, float tb, Vector3 vb)
		{
			float dt = tb - ta;

			return (dt > NumericsHelpers.EPSILON)
				? (vb - va) / dt
				: Vector3.Zero;
		}

		#endregion

		#region Vec4

		/// <summary>Re-solves every key's tangents.</summary>
		public static void ResolveAll(List<Vec4Key> keys)
		{
			ResolveRange(keys, 0, keys.Count - 1);
		}

		/// <summary>
		/// Re-solves the tangents of the key at <paramref name="index"/> and
		/// its immediate neighbours.
		/// </summary>
		public static void ResolveAround(List<Vec4Key> keys, int index)
		{
			ResolveRange(keys, index - 1, index + 1);
		}

		/// <summary>
		/// Re-solves the tangents of keys in [from, to] (inclusive, clamped
		/// to the valid range).
		/// </summary>
		public static void ResolveRange(List<Vec4Key> keys, int from, int to)
		{
			int count = keys.Count;

			from = global::System.Math.Max(from, 0);
			to = global::System.Math.Min(to, count - 1);

			for (int i = from; i <= to; i++)
			{
				ResolveKey(keys, i);
			}
		}

		private static void ResolveKey(List<Vec4Key> keys, int i)
		{
			Vec4Key k = keys[i];

			switch (k.Mode)
			{
				case ETangentMode.Flat:

					k.InTangent = Vector4.Zero;
					k.OutTangent = Vector4.Zero;
					keys[i] = k;

					break;

				case ETangentMode.Linear:

					k.OutTangent = (i < keys.Count - 1)
						? Slope(keys[i].Time, keys[i].Value, keys[i + 1].Time, keys[i + 1].Value)
						: Vector4.Zero;

					k.InTangent = (i > 0)
						? Slope(keys[i - 1].Time, keys[i - 1].Value, keys[i].Time, keys[i].Value)
						: Vector4.Zero;

					keys[i] = k;

					break;

				case ETangentMode.Auto:

					ComputeAutoTangents(keys, i, out Vector4 inT, out Vector4 outT);

					k.InTangent = inT;
					k.OutTangent = outT;
					keys[i] = k;

					break;

				default: // Free — stored tangents untouched.

					break;
			}
		}

		private static void ComputeAutoTangents(
			List<Vec4Key> keys,
			int i,
			out Vector4 inTangent,
			out Vector4 outTangent)
		{
			int count = keys.Count;

			if (count < 2)
			{
				inTangent = Vector4.Zero;
				outTangent = Vector4.Zero;

				return;
			}

			if (i == 0)
			{
				inTangent = Vector4.Zero;
				outTangent = Slope(
					keys[0].Time, keys[0].Value,
					keys[1].Time, keys[1].Value);

				return;
			}

			if (i >= count - 1)
			{
				inTangent = Slope(
					keys[count - 2].Time, keys[count - 2].Value,
					keys[count - 1].Time, keys[count - 1].Value);
				outTangent = Vector4.Zero;

				return;
			}

			Vector4 tangent = Slope(
				keys[i - 1].Time, keys[i - 1].Value,
				keys[i + 1].Time, keys[i + 1].Value);

			inTangent = tangent;
			outTangent = tangent;
		}

		private static Vector4 Slope(float ta, Vector4 va, float tb, Vector4 vb)
		{
			float dt = tb - ta;

			return (dt > NumericsHelpers.EPSILON)
				? (vb - va) / dt
				: Vector4.Zero;
		}

		#endregion
	}
}
