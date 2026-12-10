using System;
using System.Numerics;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Frustum extraction from view-projection matrices (Gribb-Hartmann),
	/// normalization, and degenerate-input guards.
	/// </summary>
	/// <remarks>
	/// Matrices follow the <see cref="Matrix4x4"/> row-vector convention:
	/// a world-space point is mapped to clip space as
	/// <c>clip = point * viewProjection</c> (Vector3.Transform). Clip
	/// coordinate i is therefore the dot product of the homogeneous point
	/// with COLUMN i of the matrix, so the Gribb-Hartmann plane equations
	/// are built from matrix columns:
	///
	/// <c>left = col1 + col4</c>, <c>right = col4 - col1</c>,
	/// <c>bottom = col2 + col4</c>, <c>top = col4 - col2</c>
	/// (identical for every depth convention).
	///
	/// The near/far planes depend on <see cref="EClipSpaceConvention"/>:
	/// D3D maps near to <c>z = 0</c> (<c>near = col3</c>,
	/// <c>far = col4 - col3</c>), OpenGL maps near to <c>z = -w</c>
	/// (<c>near = col3 + col4</c>, <c>far = col4 - col3</c>); reversed-Z
	/// variants swap near/far. All normals point inward.
	/// </remarks>
	public static class Frustum3Ops
	{
		/// <summary>
		/// Epsilon (squared normal length) under which an extracted plane is
		/// considered degenerate.
		/// </summary>
		private const float DEGENERATE_EPSILON_SQ = 1e-12f;

		/// <summary>
		/// Extracts a frustum from a combined view-projection matrix using
		/// the Gribb-Hartmann method and normalizes every plane. Works for
		/// both perspective and orthographic projections.
		/// </summary>
		/// <param name="viewProjection">
		/// Combined view-projection matrix (world -> clip), row-vector
		/// convention (<c>clip = point * matrix</c>).
		/// </param>
		/// <param name="convention">
		/// Clip-space depth convention of the matrix.
		/// </param>
		/// <returns>
		/// The extracted frustum. When the matrix is degenerate (NaN,
		/// infinite, or producing zero-area planes), the offending plane is
		/// replaced by <see cref="Plane3.EverythingInside"/>, so the result
		/// classifies conservatively and never crashes.
		/// </returns>
		public static Frustum3 ExtractFromViewProjection(
			in Matrix4x4 viewProjection,
			EClipSpaceConvention convention)
		{
			if (!IsFinite(in viewProjection))
			{
				return Frustum3.EverythingInside;
			}

			// Column i of the matrix holds the coefficients producing clip
			// coordinate i: clip_i = dot((x, y, z, 1), col_i).
			Vector4 col1 = new Vector4(viewProjection.M11, viewProjection.M21, viewProjection.M31, viewProjection.M41);
			Vector4 col2 = new Vector4(viewProjection.M12, viewProjection.M22, viewProjection.M32, viewProjection.M42);
			Vector4 col3 = new Vector4(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
			Vector4 col4 = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);

			Vector4 left = col1 + col4;
			Vector4 right = col4 - col1;
			Vector4 bottom = col2 + col4;
			Vector4 top = col4 - col2;

			Vector4 near;
			Vector4 far;

			switch (convention)
			{
				case EClipSpaceConvention.OpenGL:
					// Clip z in [-w, w]: inside when z + w >= 0 and
					// w - z >= 0.
					near = col3 + col4;
					far = col4 - col3;
					break;

				case EClipSpaceConvention.Direct3DReversedZ:
					// Reversed-Z, D3D-style: near at z = w, far at z = 0.
					// Inside when w - z >= 0 (near side) and z >= 0 (far
					// side).
					near = col4 - col3;
					far = col3;
					break;

				case EClipSpaceConvention.OpenGLReversedZ:
					// Reversed-Z, OpenGL-style: near at z = w, far at
					// z = -w. Inside when w - z >= 0 and z + w >= 0.
					near = col4 - col3;
					far = col3 + col4;
					break;

				default:
					// Direct3D: clip z in [0, w]: inside when z >= 0 and
					// w - z >= 0.
					near = col3;
					far = col4 - col3;
					break;
			}

			return new Frustum3(
				SafeNormalize(left),
				SafeNormalize(right),
				SafeNormalize(bottom),
				SafeNormalize(top),
				SafeNormalize(near),
				SafeNormalize(far));
		}

		/// <summary>
		/// Extracts a frustum using the Direct3D depth convention
		/// (Unity's default on modern platforms).
		/// </summary>
		public static Frustum3 ExtractFromViewProjection(
			in Matrix4x4 viewProjection)
		{
			return ExtractFromViewProjection(
				in viewProjection,
				EClipSpaceConvention.Direct3D);
		}

		/// <summary>
		/// Extracts a frustum from a view-projection matrix and reports
		/// whether extraction was clean.
		/// </summary>
		/// <param name="viewProjection">Combined view-projection matrix.</param>
		/// <param name="convention">Clip-space depth convention.</param>
		/// <param name="frustum">The extracted frustum.</param>
		/// <returns>
		/// True when every plane was extracted cleanly; false when the
		/// matrix was degenerate and one or more planes were replaced by
		/// <see cref="Plane3.EverythingInside"/>.
		/// </returns>
		public static bool TryExtractFromViewProjection(
			in Matrix4x4 viewProjection,
			EClipSpaceConvention convention,
			out Frustum3 frustum)
		{
			if (!IsFinite(in viewProjection))
			{
				frustum = Frustum3.EverythingInside;
				return false;
			}

			frustum = ExtractFromViewProjection(in viewProjection, convention);

			return frustum.Left.IsValid
				&& frustum.Right.IsValid
				&& frustum.Bottom.IsValid
				&& frustum.Top.IsValid
				&& frustum.Near.IsValid
				&& frustum.Far.IsValid;
		}

		/// <summary>
		/// Normalizes a raw (a, b, c, d) plane equation. Degenerate or
		/// non-finite equations yield <see cref="Plane3.EverythingInside"/>.
		/// </summary>
		private static Plane3 SafeNormalize(Vector4 equation)
		{
			Vector3 normal = new Vector3(equation.X, equation.Y, equation.Z);

			float lengthSq = normal.LengthSquared();

			if (float.IsNaN(lengthSq)
				|| float.IsInfinity(lengthSq)
				|| lengthSq < DEGENERATE_EPSILON_SQ
				|| float.IsNaN(equation.W)
				|| float.IsInfinity(equation.W))
			{
				return Plane3.EverythingInside;
			}

			float invLength = 1f / MathF.Sqrt(lengthSq);

			return new Plane3(normal * invLength, equation.W * invLength);
		}

		/// <summary>
		/// True when every component of the matrix is finite (no NaN, no
		/// infinity).
		/// </summary>
		public static bool IsFinite(in Matrix4x4 matrix)
		{
			return IsFiniteComponent(matrix.M11) && IsFiniteComponent(matrix.M12)
				&& IsFiniteComponent(matrix.M13) && IsFiniteComponent(matrix.M14)
				&& IsFiniteComponent(matrix.M21) && IsFiniteComponent(matrix.M22)
				&& IsFiniteComponent(matrix.M23) && IsFiniteComponent(matrix.M24)
				&& IsFiniteComponent(matrix.M31) && IsFiniteComponent(matrix.M32)
				&& IsFiniteComponent(matrix.M33) && IsFiniteComponent(matrix.M34)
				&& IsFiniteComponent(matrix.M41) && IsFiniteComponent(matrix.M42)
				&& IsFiniteComponent(matrix.M43) && IsFiniteComponent(matrix.M44);
		}

		private static bool IsFiniteComponent(float value)
		{
			return !float.IsNaN(value) && !float.IsInfinity(value);
		}
	}
}
