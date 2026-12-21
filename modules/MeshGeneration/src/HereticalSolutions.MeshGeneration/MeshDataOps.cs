using System;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Normal/tangent recalculation, welding, winding — the mesh post-processing
	/// operations.
	/// </summary>
	public static class MeshDataOps
	{
		/// <summary>
		/// Recomputes smooth vertex normals from face geometry.
		/// </summary>
		public static void RecalculateNormals(MeshData mesh)
		{
			var normals = new Vector3[mesh.VertexCount];

			var indices = mesh.Indices;
			var verts = mesh.Vertices;

			for (int i = 0; i < indices.Length; i += 3)
			{
				int ia = indices[i];
				int ib = indices[i + 1];
				int ic = indices[i + 2];

				Vector3 ab = verts[ib] - verts[ia];
				Vector3 ac = verts[ic] - verts[ia];

				Vector3 faceNormal = Vector3.Cross(ab, ac);

				normals[ia] += faceNormal;
				normals[ib] += faceNormal;
				normals[ic] += faceNormal;
			}

			for (int i = 0; i < normals.Length; i++)
			{
				float len = normals[i].Length();

				normals[i] = len > 1e-8f
					? normals[i] / len
					: Vector3.UnitY;
			}

			mesh.Normals = normals;
		}

		/// <summary>
		/// Recomputes tangents from UVs (requires Normals + UV).
		/// </summary>
		public static void RecalculateTangents(MeshData mesh)
		{
			if (mesh.Normals == null || mesh.UV == null)
			{
				return;
			}

			var tangents = new Vector4[mesh.VertexCount];
			var tanAccum = new Vector3[mesh.VertexCount];

			var verts = mesh.Vertices;
			var uvs = mesh.UV;
			var indices = mesh.Indices;

			for (int i = 0; i < indices.Length; i += 3)
			{
				int ia = indices[i];
				int ib = indices[i + 1];
				int ic = indices[i + 2];

				Vector3 e1 = verts[ib] - verts[ia];
				Vector3 e2 = verts[ic] - verts[ia];

				Vector2 duv1 = uvs[ib] - uvs[ia];
				Vector2 duv2 = uvs[ic] - uvs[ia];

				float denom = duv1.X * duv2.Y - duv2.X * duv1.Y;

				if (System.Math.Abs(denom) < 1e-10f)
				{
					continue;
				}

				float r = 1f / denom;

				Vector3 tangent = (e1 * duv2.Y - e2 * duv1.Y) * r;

				tanAccum[ia] += tangent;
				tanAccum[ib] += tangent;
				tanAccum[ic] += tangent;
			}

			for (int i = 0; i < tangents.Length; i++)
			{
				Vector3 n = mesh.Normals[i];
				Vector3 t = tanAccum[i];

				// Gram-Schmidt orthogonalization.
				Vector3 ortho = t - n * Vector3.Dot(n, t);

				float len = ortho.Length();

				tangents[i] = len > 1e-8f
					? new Vector4(ortho / len, 1f)
					: new Vector4(Vector3.UnitX, 1f);
			}

			mesh.Tangents = tangents;
		}

		/// <summary>
		/// Welds vertices within <paramref name="epsilon"/> distance.
		/// </summary>
		public static void WeldVertices(MeshData mesh, float epsilon = 1e-5f)
		{
			float epsSq = epsilon * epsilon;

			var remap = new int[mesh.VertexCount];
			var newVerts = new System.Collections.Generic.List<Vector3>();

			for (int i = 0; i < mesh.VertexCount; i++)
			{
				int found = -1;

				for (int j = 0; j < newVerts.Count; j++)
				{
					if (Vector3.DistanceSquared(mesh.Vertices[i], newVerts[j]) < epsSq)
					{
						found = j;
						break;
					}
				}

				if (found < 0)
				{
					found = newVerts.Count;
					newVerts.Add(mesh.Vertices[i]);
				}

				remap[i] = found;
			}

			var newIndices = new int[mesh.Indices.Length];

			for (int i = 0; i < mesh.Indices.Length; i++)
			{
				newIndices[i] = remap[mesh.Indices[i]];
			}

			mesh.Vertices = newVerts.ToArray();
			mesh.Indices = newIndices;

			// Invalidate derived attributes.
			mesh.Normals = null;
			mesh.Tangents = null;
			mesh.InvalidateBounds();
		}

		/// <summary>Reverses triangle winding (flips the mesh inside-out).</summary>
		public static void FlipWinding(MeshData mesh)
		{
			var indices = mesh.Indices;

			for (int i = 0; i < indices.Length; i += 3)
			{
				(indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
			}

			if (mesh.Normals != null)
			{
				for (int i = 0; i < mesh.Normals.Length; i++)
				{
					mesh.Normals[i] = -mesh.Normals[i];
				}
			}
		}

		/// <summary>
		/// Signed volume of a closed mesh (positive = outward normals, CCW
		/// winding). Used by tests to verify winding correctness.
		/// </summary>
		public static float SignedVolume(MeshData mesh)
		{
			float volume = 0f;

			var verts = mesh.Vertices;
			var indices = mesh.Indices;

			for (int i = 0; i < indices.Length; i += 3)
			{
				Vector3 a = verts[indices[i]];
				Vector3 b = verts[indices[i + 1]];
				Vector3 c = verts[indices[i + 2]];

				volume += Vector3.Dot(a, Vector3.Cross(b, c));
			}

			return volume / 6f;
		}
	}
}
