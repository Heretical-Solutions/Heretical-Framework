using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Frustum.Tests
{
	/// <summary>
	/// Shared matrix/frustum builders for the frustum tests. View matrices
	/// follow the System.Numerics convention: camera at the translation,
	/// looking down local -Z.
	/// </summary>
	internal static class FrustumTestHelpers
	{
		/// <summary>Comparison tolerance for plane components.</summary>
		public const float TOLERANCE = 1e-3f;

		/// <summary>
		/// Perspective D3D-style view-projection matrix: identity view,
		/// System.Numerics projection (camera at origin looking down -Z).
		/// </summary>
		public static Matrix4x4 PerspectiveVP(
			float fovYDegrees,
			float aspect,
			float near,
			float far)
		{
			return Matrix4x4.CreatePerspectiveFieldOfView(
				fovYDegrees * MathF.PI / 180f,
				aspect,
				near,
				far);
		}

		/// <summary>
		/// Orthographic D3D-style view-projection matrix (identity view).
		/// </summary>
		public static Matrix4x4 OrthographicVP(
			float width,
			float height,
			float near,
			float far)
		{
			return Matrix4x4.CreateOrthographic(width, height, near, far);
		}

		/// <summary>
		/// Hand-built OpenGL-style perspective projection
		/// (z in [-w, w], camera looking down -Z).
		/// </summary>
		public static Matrix4x4 PerspectiveGL(
			float fovYDegrees,
			float aspect,
			float near,
			float far)
		{
			float tanY = MathF.Tan(fovYDegrees * MathF.PI / 360f);
			float tanX = tanY * aspect;

			float c = (far + near) / (near - far);
			float d = 2f * far * near / (near - far);

			return new Matrix4x4(
				1f / tanX, 0f, 0f, 0f,
				0f, 1f / tanY, 0f, 0f,
				0f, 0f, c, -1f,
				0f, 0f, d, 0f);
		}

		/// <summary>
		/// Hand-built reversed-Z D3D-style perspective projection
		/// (near at z = w, far at z = 0, camera looking down -Z).
		/// </summary>
		public static Matrix4x4 PerspectiveReversedZ(
			float fovYDegrees,
			float aspect,
			float near,
			float far)
		{
			float tanY = MathF.Tan(fovYDegrees * MathF.PI / 360f);
			float tanX = tanY * aspect;

			// z' = A*z + B, w' = -z; near (z=-n) -> z'=w, far (z=-f) -> 0:
			// (B - A*n)/n = 1 and B - A*f = 0 => A = n/(f-n), B = fn/(f-n).
			float a = near / (far - near);
			float b = far * near / (far - near);

			return new Matrix4x4(
				1f / tanX, 0f, 0f, 0f,
				0f, 1f / tanY, 0f, 0f,
				0f, 0f, a, -1f,
				0f, 0f, b, 0f);
		}

		/// <summary>
		/// World -> view matrix for a camera at
		/// <paramref name="position"/> with the given orientation
		/// (System.Numerics row-vector TRS convention).
		/// </summary>
		public static Matrix4x4 View(Vector3 position, Quaternion rotation)
		{
			Matrix4x4 world = Matrix4x4.CreateFromQuaternion(rotation)
				* Matrix4x4.CreateTranslation(position);

			Matrix4x4.Invert(world, out Matrix4x4 view);

			return view;
		}

		/// <summary>
		/// Random unit quaternion.
		/// </summary>
		public static Quaternion RandomRotation(Random rng)
		{
			return Quaternion.CreateFromYawPitchRoll(
				NextFloat(rng, -MathF.PI, MathF.PI),
				NextFloat(rng, -MathF.PI, MathF.PI),
				NextFloat(rng, -MathF.PI, MathF.PI));
		}

		/// <summary>
		/// Random perspective frustum: camera at a random position with a
		/// random rotation, fov in [30, 120] degrees, aspect in
		/// [0.5, 2.5], near in [0.1, 2], far in [10, 400].
		/// </summary>
		public static Frustum3 RandomFrustum(Random rng)
		{
			Vector3 position = RandomVector(rng, 20f);

			Quaternion rotation = RandomRotation(rng);

			Matrix4x4 view = View(position, rotation);

			Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
				NextFloat(rng, 30f, 120f) * MathF.PI / 180f,
				NextFloat(rng, 0.5f, 2.5f),
				NextFloat(rng, 0.1f, 2f),
				NextFloat(rng, 10f, 400f));

			Matrix4x4 vp = view * projection;

			return Frustum3Ops.ExtractFromViewProjection(
				in vp,
				EClipSpaceConvention.Direct3D);
		}

		/// <summary>
		/// Random AABB with center within <paramref name="centerRange"/> of
		/// the origin and half extents in (0.05, <paramref name="maxHalfExtent"/>).
		/// </summary>
		public static SpacePartitioning.AABB3 RandomAABB(
			Random rng,
			float centerRange,
			float maxHalfExtent)
		{
			Vector3 center = RandomVector(rng, centerRange);

			Vector3 half = new Vector3(
				NextFloat(rng, 0.05f, maxHalfExtent),
				NextFloat(rng, 0.05f, maxHalfExtent),
				NextFloat(rng, 0.05f, maxHalfExtent));

			return new SpacePartitioning.AABB3(center - half, center + half);
		}

		/// <summary>
		/// Uniformly random vector with components in
		/// [-range, range].
		/// </summary>
		public static Vector3 RandomVector(Random rng, float range)
		{
			return new Vector3(
				NextFloat(rng, -range, range),
				NextFloat(rng, -range, range),
				NextFloat(rng, -range, range));
		}

		public static float NextFloat(Random rng, float min, float max)
		{
			return min + (float)rng.NextDouble() * (max - min);
		}

		/// <summary>
		/// Asserts two planes coincide (same normal, same distance) within
		/// tolerance.
		/// </summary>
		public static void AssertPlaneEquals(
			Plane3 expected,
			Plane3 actual,
			float tolerance,
			string message)
		{
			Assert.Less(
				Vector3.Distance(expected.Normal, actual.Normal),
				tolerance,
				$"{message}: normal {actual.Normal} != {expected.Normal}");

			Assert.Less(
				MathF.Abs(expected.Distance - actual.Distance),
				tolerance,
				$"{message}: distance {actual.Distance} != {expected.Distance}");
		}
	}
}
