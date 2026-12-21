using System;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Free-form deformation lattice: an N×N×N grid of control-point offsets
	/// that bends/twists any mesh inside its bounds. Trilinear (8 handles) or
	/// cubic tensor Bézier (64 handles) interpolation.
	/// </summary>
	public class Lattice : ILattice
	{
		private readonly Vector3[,,] _offsets;

		private readonly (int x, int y, int z) _resolution;

		private Bounds3 _bounds;

		public Lattice(int resX, int resY, int resZ, Bounds3 bounds)
		{
			_resolution = (
				System.Math.Max(2, resX),
				System.Math.Max(2, resY),
				System.Math.Max(2, resZ));

			_offsets = new Vector3[
				_resolution.x, _resolution.y, _resolution.z];

			_bounds = bounds;
		}

		public (int x, int y, int z) Resolution => _resolution;

		public Bounds3 LocalBounds => _bounds;

		public Vector3 GetHandleOffset(int x, int y, int z)
		{
			return _offsets[x, y, z];
		}

		public void SetHandleOffset(int x, int y, int z, Vector3 offset)
		{
			_offsets[x, y, z] = offset;
		}

		public void Reset()
		{
			Array.Clear(_offsets, 0, _offsets.Length);
		}

		/// <summary>Rest-grid position of a handle (before offset).</summary>
		public Vector3 GetHandleRestPosition(int x, int y, int z)
		{
			Vector3 size = _bounds.Size;

			return new Vector3(
				_bounds.Min.X + (x / (float)(_resolution.x - 1)) * size.X,
				_bounds.Min.Y + (y / (float)(_resolution.y - 1)) * size.Y,
				_bounds.Min.Z + (z / (float)(_resolution.z - 1)) * size.Z);
		}

		public Vector3 GetHandlePosition(int x, int y, int z)
		{
			return GetHandleRestPosition(x, y, z) + _offsets[x, y, z];
		}
	}

	public static class LatticeDeformer
	{
		public static MeshData Apply(
			MeshData source,
			ILattice lattice,
			bool cubic = true,
			bool global_ = false)
		{
			if (source?.Vertices == null)
			{
				return source;
			}

			var result = new MeshData
			{
				Vertices = new Vector3[source.VertexCount],
				Indices = (int[])source.Indices.Clone(),
				Normals = source.Normals != null
					? (Vector3[])source.Normals.Clone()
					: null,
				UV = source.UV != null ? (Vector2[])source.UV.Clone() : null,
				Submeshes = source.Submeshes
			};

			Bounds3 bounds = lattice.LocalBounds;
			Vector3 size = bounds.Size;

			var (rx, ry, rz) = lattice.Resolution;

			for (int i = 0; i < source.VertexCount; i++)
			{
				Vector3 v = source.Vertices[i];

				// Normalized lattice-local coords [0,1] per axis.
				float fx = (v.X - bounds.Min.X) / size.X;
				float fy = (v.Y - bounds.Min.Y) / size.Y;
				float fz = (v.Z - bounds.Min.Z) / size.Z;

				// Global mode: clamp into the boundary cell (deformation
				// continues from the edge). Otherwise mask off outside.
				bool outside = fx < 0f || fx > 1f
					|| fy < 0f || fy > 1f
					|| fz < 0f || fz > 1f;

				if (outside && !global_)
				{
					result.Vertices[i] = v;
					continue;
				}

				fx = System.Math.Clamp(fx, 0f, 1f);
				fy = System.Math.Clamp(fy, 0f, 1f);
				fz = System.Math.Clamp(fz, 0f, 1f);

				Vector3 offset = cubic
					? EvaluateCubic(lattice, rx, ry, rz, fx, fy, fz)
					: EvaluateTrilinear(lattice, rx, ry, rz, fx, fy, fz);

				result.Vertices[i] = v + offset;
			}

			result.InvalidateBounds();

			MeshDataOps.RecalculateNormals(result);

			return result;
		}

		private static Vector3 EvaluateTrilinear(
			ILattice lattice,
			int rx, int ry, int rz,
			float fx, float fy, float fz)
		{
			int x0 = (int)(fx * (rx - 1));
			int y0 = (int)(fy * (ry - 1));
			int z0 = (int)(fz * (rz - 1));

			int x1 = System.Math.Min(x0 + 1, rx - 1);
			int y1 = System.Math.Min(y0 + 1, ry - 1);
			int z1 = System.Math.Min(z0 + 1, rz - 1);

			float tx = fx * (rx - 1) - x0;
			float ty = fy * (ry - 1) - y0;
			float tz = fz * (rz - 1) - z0;

			Vector3 c000 = lattice.GetHandleOffset(x0, y0, z0);
			Vector3 c100 = lattice.GetHandleOffset(x1, y0, z0);
			Vector3 c010 = lattice.GetHandleOffset(x0, y1, z0);
			Vector3 c110 = lattice.GetHandleOffset(x1, y1, z0);
			Vector3 c001 = lattice.GetHandleOffset(x0, y0, z1);
			Vector3 c101 = lattice.GetHandleOffset(x1, y0, z1);
			Vector3 c011 = lattice.GetHandleOffset(x0, y1, z1);
			Vector3 c111 = lattice.GetHandleOffset(x1, y1, z1);

			Vector3 c00 = Vector3.Lerp(c000, c100, tx);
			Vector3 c10 = Vector3.Lerp(c010, c110, tx);
			Vector3 c01 = Vector3.Lerp(c001, c101, tx);
			Vector3 c11 = Vector3.Lerp(c011, c111, tx);

			Vector3 c0 = Vector3.Lerp(c00, c10, ty);
			Vector3 c1 = Vector3.Lerp(c01, c11, ty);

			return Vector3.Lerp(c0, c1, tz);
		}

		private static Vector3 EvaluateCubic(
			ILattice lattice,
			int rx, int ry, int rz,
			float fx, float fy, float fz)
		{
			// Tensor cubic Bézier over the 4×4×4 handle neighborhood.
			// Falls back to trilinear when the resolution is too coarse.
			if (rx < 4 || ry < 4 || rz < 4)
			{
				return EvaluateTrilinear(lattice, rx, ry, rz, fx, fy, fz);
			}

			// Bernstein basis weights.
			float u = fx * (rx - 1);
			float v = fy * (ry - 1);
			float w = fz * (rz - 1);

			int i0 = System.Math.Clamp((int)u - 1, 0, System.Math.Max(0, rx - 4));
			int j0 = System.Math.Clamp((int)v - 1, 0, System.Math.Max(0, ry - 4));
			int k0 = System.Math.Clamp((int)w - 1, 0, System.Math.Max(0, rz - 4));

			float su = u - i0 - 1; // parameter within the 4-handle window
			float sv = v - j0 - 1;
			float sw = w - k0 - 1;

			Vector3 result = Vector3.Zero;

			for (int i = 0; i < 4; i++)
			{
				float bi = Bernstein(3, i, System.Math.Clamp(su, 0f, 1f));

				for (int j = 0; j < 4; j++)
				{
					float bj = Bernstein(3, j, System.Math.Clamp(sv, 0f, 1f));

					for (int k = 0; k < 4; k++)
					{
						float bk = Bernstein(3, k, System.Math.Clamp(sw, 0f, 1f));

						int xi = System.Math.Min(i0 + i, rx - 1);
						int yj = System.Math.Min(j0 + j, ry - 1);
						int zk = System.Math.Min(k0 + k, rz - 1);

						result += lattice.GetHandleOffset(xi, yj, zk)
							* (bi * bj * bk);
					}
				}
			}

			return result;
		}

		private static float Bernstein(int n, int i, float t)
		{
			// B(i, n, t) = C(n,i) · t^i · (1−t)^(n−i)
			float binomial = n == 3 && i == 0 ? 1f
				: n == 3 && i == 1 ? 3f
				: n == 3 && i == 2 ? 3f
				: 1f;

			float ti = MathF.Pow(t, i);
			float tni = MathF.Pow(1f - t, n - i);

			return binomial * ti * tni;
		}
	}
}
