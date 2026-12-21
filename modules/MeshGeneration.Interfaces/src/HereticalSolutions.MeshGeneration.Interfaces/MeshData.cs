using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Engine-agnostic mesh interchange: positions, normals, tangents, UVs,
	/// colors, triangle indices, submeshes. The single currency of the Mesh
	/// generation module — all generators and deformers produce/consume it.
	/// </summary>
	public class MeshData
	{
		public Vector3[] Vertices;

		/// <summary>Null when not computed (call MeshDataOps.RecalculateNormals).</summary>
		public Vector3[] Normals;

		public Vector4[] Tangents;

		public Vector2[] UV;

		public Color32[] Colors;

		/// <summary>Triangle indices, 3 per face.</summary>
		public int[] Indices;

		/// <summary>(start, count) index ranges per submesh. Null/empty = single
		/// submesh spanning all indices.</summary>
		public (int start, int count)[] Submeshes;

		private Bounds3? _bounds;

		public Bounds3 Bounds
		{
			get
			{
				if (!_bounds.HasValue)
				{
					var b = Bounds3.Empty();

					if (Vertices != null)
					{
						foreach (var v in Vertices)
						{
							b.Encapsulate(v);
						}
					}

					_bounds = b;
				}

				return _bounds.Value;
			}
		}

		public int VertexCount => Vertices?.Length ?? 0;

		public int TriangleCount => (Indices?.Length ?? 0) / 3;

		public void InvalidateBounds()
		{
			_bounds = null;
		}
	}
}
