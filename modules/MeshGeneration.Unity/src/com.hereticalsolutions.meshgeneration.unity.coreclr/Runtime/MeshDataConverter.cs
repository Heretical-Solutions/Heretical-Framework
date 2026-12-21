using HereticalSolutions.MeshGeneration;
using HereticalSolutions.Math.Unity;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// Converts between engine-agnostic <see cref="MeshData"/> and
	/// UnityEngine.Mesh.
	/// </summary>
	public static class MeshDataConverter
	{
		public static Mesh ToUnityMesh(MeshData data, string name = "Procedural")
		{
			var mesh = new Mesh { name = name };

			// Use UInt32 index format when needed.
			if (data.VertexCount > 65535)
			{
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			}

			var vertices = new Vector3[data.VertexCount];

			for (int i = 0; i < data.VertexCount; i++)
			{
				vertices[i] = data.Vertices[i].ToUnity();
			}

			mesh.vertices = vertices;

			if (data.Submeshes != null && data.Submeshes.Length > 0)
			{
				mesh.subMeshCount = data.Submeshes.Length;

				for (int i = 0; i < data.Submeshes.Length; i++)
				{
					var (start, count) = data.Submeshes[i];

					var indices = new int[count];

					System.Array.Copy(data.Indices, start, indices, 0, count);

					mesh.SetTriangles(indices, i, false);
				}
			}
			else
			{
				mesh.triangles = data.Indices;
			}

			if (data.Normals != null)
			{
				var normals = new Vector3[data.VertexCount];

				for (int i = 0; i < data.VertexCount; i++)
				{
					normals[i] = data.Normals[i].ToUnity();
				}

				mesh.normals = normals;
			}

			if (data.UV != null)
			{
				var uv = new Vector2[data.VertexCount];

				for (int i = 0; i < data.VertexCount; i++)
				{
					uv[i] = data.UV[i].ToUnity();
				}

				mesh.uv = uv;
			}

			if (data.Tangents != null)
			{
				var tangents = new Vector4[data.VertexCount];

				for (int i = 0; i < data.VertexCount; i++)
				{
					tangents[i] = data.Tangents[i].ToUnity();
				}

				mesh.tangents = tangents;
			}

			if (data.Colors != null)
			{
				var colors = new Color32[data.VertexCount];

				for (int i = 0; i < data.VertexCount; i++)
				{
					colors[i] = data.Colors[i].ToUnity();
				}

				mesh.colors32 = colors;
			}

			mesh.RecalculateBounds();

			return mesh;
		}

		public static MeshData FromUnityMesh(Mesh mesh)
		{
			var vertices = mesh.vertices;
			var normals = mesh.normals;
			var uv = mesh.uv;
			var tangents = mesh.tangents;
			var colors = mesh.colors32;

			var data = new MeshData
			{
				Vertices = new System.Numerics.Vector3[vertices.Length],
				Indices = mesh.triangles
			};

			for (int i = 0; i < vertices.Length; i++)
			{
				data.Vertices[i] = vertices[i].ToNumerics();
			}

			if (normals != null && normals.Length == vertices.Length)
			{
				data.Normals = new System.Numerics.Vector3[vertices.Length];

				for (int i = 0; i < vertices.Length; i++)
				{
					data.Normals[i] = normals[i].ToNumerics();
				}
			}

			if (uv != null && uv.Length == vertices.Length)
			{
				data.UV = new System.Numerics.Vector2[vertices.Length];

				for (int i = 0; i < vertices.Length; i++)
				{
					data.UV[i] = uv[i].ToNumerics();
				}
			}

			if (tangents != null && tangents.Length == vertices.Length)
			{
				data.Tangents = new System.Numerics.Vector4[vertices.Length];

				for (int i = 0; i < vertices.Length; i++)
				{
					data.Tangents[i] = tangents[i].ToNumerics();
				}
			}

			if (colors != null && colors.Length == vertices.Length)
			{
				data.Colors = new Math.Color32[vertices.Length];

				for (int i = 0; i < vertices.Length; i++)
				{
					data.Colors[i] = colors[i].ToNumerics();
				}
			}

			return data;
		}
	}
}
