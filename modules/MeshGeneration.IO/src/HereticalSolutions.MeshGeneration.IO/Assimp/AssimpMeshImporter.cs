using System;
using System.Numerics;

using Silk.NET.Assimp;

using AssimpScene = Silk.NET.Assimp.Scene;

namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// Assimp-backed mesh importer. Converts assimp Scene → MeshData[].
	/// </summary>
	public sealed class AssimpMeshImporter : IMeshImporter
	{
		public MeshData[] Import(string path)
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				throw new InvalidOperationException(
					"Assimp native binary is not available on this host.");
			}

			unsafe
			{
				return ImportUnsafe(path);
			}
		}

		private unsafe MeshData[] ImportUnsafe(string path)
		{
			var assimp = Assimp.GetApi();

			uint flags =
				(uint)PostProcessSteps.Triangulate
				| (uint)PostProcessSteps.GenerateSmoothNormals;

			AssimpScene* scene = assimp.ImportFile(path, flags);

			if (scene == null
				|| (scene->MFlags & Assimp.SceneFlagsIncomplete) != 0
				|| scene->MRootNode == null)
			{
				string error = assimp.GetErrorStringS();

				throw new InvalidOperationException(
					$"Assimp import of '{path}' failed: {error}");
			}

			try
			{
				int meshCount = (int)scene->MNumMeshes;

				var result = new MeshData[meshCount];

				for (int m = 0; m < meshCount; m++)
				{
					result[m] = ConvertMesh(scene->MMeshes[m]);
				}

				return result;
			}
			finally
			{
				assimp.ReleaseImport(scene);
			}
		}

		private unsafe MeshData ConvertMesh(Silk.NET.Assimp.Mesh* mesh)
		{
			int vertCount = (int)mesh->MNumVertices;

			var data = new MeshData
			{
				Vertices = new Vector3[vertCount]
			};

			// Vertices.
			for (int i = 0; i < vertCount; i++)
			{
				var v = mesh->MVertices[i];

				data.Vertices[i] = new Vector3(v.X, v.Y, v.Z);
			}

			// Normals.
			if (mesh->MNormals != null)
			{
				data.Normals = new Vector3[vertCount];

				for (int i = 0; i < vertCount; i++)
				{
					var n = mesh->MNormals[i];

					data.Normals[i] = new Vector3(n.X, n.Y, n.Z);
				}
			}

			// UV (channel 0).
			if (mesh->MTextureCoords[0] != null)
			{
				data.UV = new Vector2[vertCount];

				for (int i = 0; i < vertCount; i++)
				{
					var uv = mesh->MTextureCoords[0][i];

					data.UV[i] = new Vector2(uv.X, uv.Y);
				}
			}

			// Faces → triangle indices.
			int faceCount = (int)mesh->MNumFaces;

			var indices = new System.Collections.Generic.List<int>();

			for (int f = 0; f < faceCount; f++)
			{
				var face = mesh->MFaces[f];

				if (face.MNumIndices != 3)
				{
					continue; // Should not happen with Triangulate flag.
				}

				indices.Add((int)face.MIndices[0]);
				indices.Add((int)face.MIndices[1]);
				indices.Add((int)face.MIndices[2]);
			}

			data.Indices = indices.ToArray();

			return data;
		}
	}
}
