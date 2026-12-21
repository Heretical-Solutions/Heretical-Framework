using UnityEngine;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Conversions between the ozz_c POD math types (in the <c>OzzC</c>
	/// assembly) and Unity math types.
	///
	/// Layout notes:
	/// - <c>ozzc_Float3</c> is <c>{x,y,z}</c> — value-equal to <c>Vector3</c>.
	/// - <c>ozzc_Quaternion</c> is <c>{x,y,z,w}</c> — same component order as
	///   <c>UnityEngine.Quaternion</c>.
	/// - <c>ozzc_Transform</c> is <c>{translation, rotation, scale}</c>.
	/// - <c>ozzc_Float4x4</c> is column-major: <c>cols[c*4 + r]</c> is the
	///   element at row <c>r</c>, column <c>c</c>. Unity's <c>Matrix4x4</c>
	///   accessor <c>m[r,c]</c> uses the same (row, col) indexing, so the
	///   conversion is a direct element copy, but the in-memory float order
	///   differs: Unity stores <c>m00,m10,m20,m30,m01,...</c> (column-major
	///   storage), ozz stores <c>cols[0][0..3], cols[1][0..3], ...</c> which
	///   is also column-major storage. They are byte-compatible.
	/// </summary>
	public static class OzzMathConvert
	{
		// ---- Float3 ----

		public static ozzc_Float3 ToOzz(this Vector3 v) => new ozzc_Float3
		{
			x = v.x,
			y = v.y,
			z = v.z
		};

		public static Vector3 ToUnity(this ozzc_Float3 f) => new Vector3(f.x, f.y, f.z);

		// ---- Quaternion ----

		public static ozzc_Quaternion ToOzz(this Quaternion q) => new ozzc_Quaternion
		{
			x = q.x,
			y = q.y,
			z = q.z,
			w = q.w
		};

		public static Quaternion ToUnity(this ozzc_Quaternion q) =>
			new Quaternion(q.x, q.y, q.z, q.w);

		// ---- Transform ----

		public static ozzc_Transform ToOzz(
			Vector3 translation,
			Quaternion rotation,
			Vector3 scale) => new ozzc_Transform
		{
			translation = translation.ToOzz(),
			rotation = rotation.ToOzz(),
			scale = scale.ToOzz()
		};

		public static ozzc_Transform ToOzzIdentity() => new ozzc_Transform
		{
			translation = new ozzc_Float3 { x = 0f, y = 0f, z = 0f },
			rotation = new ozzc_Quaternion { x = 0f, y = 0f, z = 0f, w = 1f },
			scale = new ozzc_Float3 { x = 1f, y = 1f, z = 1f }
		};

		/// <summary>Decompose an ozz transform into Unity TRS.</summary>
		public static void ToUnity(
			this ozzc_Transform t,
			out Vector3 translation,
			out Quaternion rotation,
			out Vector3 scale)
		{
			translation = t.translation.ToUnity();
			rotation = t.rotation.ToUnity();
			scale = t.scale.ToUnity();
		}

		// ---- Float4x4 ----
		//
		// ozzc_Float4x4.cols is a 16-element float[] laid out column-major:
		//   index = c * 4 + r   (column c, row r)
		// Unity Matrix4x4 is stored column-major too:
		//   m[r, c] accessor; underlying fields m00..m33 where mRC = row R col C,
		//   stored as columns (m00,m10,m20,m30, m01,...). So:
		//   m[r, c] == ozz.cols[c * 4 + r].

		public static ozzc_Float4x4 ToOzz(this Matrix4x4 m)
		{
			var f = new ozzc_Float4x4 { cols = new float[16] };
			for (int c = 0; c < 4; c++)
				for (int r = 0; r < 4; r++)
					f.cols[c * 4 + r] = m[r, c];
			return f;
		}

		/// <summary>
		/// Convert an ozz column-major matrix to Unity. Allocates a new
		/// <c>Matrix4x4</c>. Use the <c>ref</c> overload to fill an existing one.
		/// </summary>
		public static Matrix4x4 ToUnity(this ozzc_Float4x4 f)
		{
			var m = Matrix4x4.identity;
			FillUnity(f, ref m);
			return m;
		}

		public static void FillUnity(this ozzc_Float4x4 f, ref Matrix4x4 m)
		{
			for (int c = 0; c < 4; c++)
				for (int r = 0; r < 4; r++)
					m[r, c] = f.cols[c * 4 + r];
		}

		/// <summary>
		/// Convert an array of ozz matrices to an array of Unity matrices.
		/// </summary>
		public static Matrix4x4[] ToUnityArray(this ozzc_Float4x4[] src)
		{
			var dst = new Matrix4x4[src.Length];
			for (int i = 0; i < src.Length; i++)
				FillUnity(src[i], ref dst[i]);
			return dst;
		}
	}
}
