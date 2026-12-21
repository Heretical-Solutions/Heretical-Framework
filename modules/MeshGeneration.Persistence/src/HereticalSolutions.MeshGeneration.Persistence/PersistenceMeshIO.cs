using System;
using System.IO;

using HereticalSolutions.MeshGeneration.IO;
using HereticalSolutions.Persistence;

namespace HereticalSolutions.MeshGeneration.Persistence
{
	/// <summary>
	/// MeshData ↔ byte[] persistence over the Persistence package's
	/// MemoryStreamMedium, with assimp in-memory import/export on the byte
	/// array: the byte[] medium owns the buffer, and assimp's in-memory API
	/// (ImportFileFromMemory / ExportSceneToBlob) reads/writes that buffer
	/// instead of touching the filesystem.
	/// </summary>
	public static class PersistenceMeshIO
	{
		#region Memory-medium byte[] round-trip (no assimp)

		/// <summary>
		/// Serialize MeshData's raw vertex/index/attribute arrays into a
		/// MemoryStreamMedium, returned as an exact-length byte[].
		/// </summary>
		public static byte[] SerializeToBytes(MeshData mesh)
		{
			var medium = new MemoryStreamMedium();

			medium.InitializeWrite();

			// Simple binary layout: counts + raw arrays.
			var stream = medium.Stream;

			using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
			{
				int vertCount = mesh.VertexCount;
				int triCount = mesh.TriangleCount;

				writer.Write(vertCount);
				writer.Write(triCount);

				bool hasNormals = mesh.Normals != null;
				bool hasUV = mesh.UV != null;

				writer.Write(hasNormals);
				writer.Write(hasUV);

				// Vertices.
				for (int i = 0; i < vertCount; i++)
				{
					writer.Write(mesh.Vertices[i].X);
					writer.Write(mesh.Vertices[i].Y);
					writer.Write(mesh.Vertices[i].Z);
				}

				// Normals.
				if (hasNormals)
				{
					for (int i = 0; i < vertCount; i++)
					{
						writer.Write(mesh.Normals[i].X);
						writer.Write(mesh.Normals[i].Y);
						writer.Write(mesh.Normals[i].Z);
					}
				}

				// UV.
				if (hasUV)
				{
					for (int i = 0; i < vertCount; i++)
					{
						writer.Write(mesh.UV[i].X);
						writer.Write(mesh.UV[i].Y);
					}
				}

				// Indices.
				for (int i = 0; i < mesh.Indices.Length; i++)
				{
					writer.Write(mesh.Indices[i]);
				}
			}

			medium.FinalizeWrite();

			return medium.Buffer;
		}

		public static MeshData DeserializeFromBytes(byte[] bytes)
		{
			var medium = new MemoryStreamMedium();

			medium.Write(bytes); // load the medium

			medium.InitializeRead();

			var stream = medium.Stream;

			using (var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true))
			{
				int vertCount = reader.ReadInt32();
				int triCount = reader.ReadInt32();

				bool hasNormals = reader.ReadBoolean();
				bool hasUV = reader.ReadBoolean();

				var mesh = new MeshData
				{
					Vertices = new System.Numerics.Vector3[vertCount],
					Normals = hasNormals ? new System.Numerics.Vector3[vertCount] : null,
					UV = hasUV ? new System.Numerics.Vector2[vertCount] : null,
					Indices = new int[triCount * 3]
				};

				for (int i = 0; i < vertCount; i++)
				{
					mesh.Vertices[i] = new System.Numerics.Vector3(
						reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
				}

				if (hasNormals)
				{
					for (int i = 0; i < vertCount; i++)
					{
						mesh.Normals[i] = new System.Numerics.Vector3(
							reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					}
				}

				if (hasUV)
				{
					for (int i = 0; i < vertCount; i++)
					{
						mesh.UV[i] = new System.Numerics.Vector2(
							reader.ReadSingle(), reader.ReadSingle());
					}
				}

				for (int i = 0; i < mesh.Indices.Length; i++)
				{
					mesh.Indices[i] = reader.ReadInt32();
				}

				medium.FinalizeRead();

				return mesh;
			}
		}

		#endregion

		#region Assimp in-memory import (from byte[])

		/// <summary>
		/// Import a mesh from a byte array (e.g. produced by writing an OBJ/FBX
		/// into a memory medium) via assimp's in-memory API.
		/// </summary>
		/// <param name="bytes">The mesh file content as a byte array.</param>
		/// <param name="formatHint">e.g. "obj", "fbx", "glb" — assimp uses this
		/// to pick the importer when the format isn't sniffable.</param>
		public static MeshData[] ImportFromBytes(byte[] bytes, string formatHint)
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				throw new InvalidOperationException(
					"Assimp native binary is not available on this host.");
			}

			unsafe
			{
				return ImportFromBytesUnsafe(bytes, formatHint);
			}
		}

		private static unsafe MeshData[] ImportFromBytesUnsafe(
			byte[] bytes,
			string formatHint)
		{
			var assimp = Silk.NET.Assimp.Assimp.GetApi();

			uint flags =
				(uint)Silk.NET.Assimp.PostProcessSteps.Triangulate
				| (uint)Silk.NET.Assimp.PostProcessSteps.JoinIdenticalVertices
				| (uint)Silk.NET.Assimp.PostProcessSteps.GenerateSmoothNormals;

			Silk.NET.Assimp.Scene* scene;

			fixed (byte* bytesPtr = bytes)
			{
				scene = assimp.ImportFileFromMemory(
					bytesPtr,
					(uint)bytes.Length,
					flags,
					formatHint);
			}

			if (scene == null
				|| (scene->MFlags & Silk.NET.Assimp.Assimp.SceneFlagsIncomplete) != 0
				|| scene->MRootNode == null)
			{
				string error = assimp.GetErrorStringS();

				throw new InvalidOperationException(
					$"Assimp in-memory import failed: {error}");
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

		private static unsafe MeshData ConvertMesh(Silk.NET.Assimp.Mesh* mesh)
		{
			int vertCount = (int)mesh->MNumVertices;

			var data = new MeshData
			{
				Vertices = new System.Numerics.Vector3[vertCount]
			};

			for (int i = 0; i < vertCount; i++)
			{
				var v = mesh->MVertices[i];
				data.Vertices[i] = new System.Numerics.Vector3(v.X, v.Y, v.Z);
			}

			if (mesh->MNormals != null)
			{
				data.Normals = new System.Numerics.Vector3[vertCount];

				for (int i = 0; i < vertCount; i++)
				{
					var n = mesh->MNormals[i];
					data.Normals[i] = new System.Numerics.Vector3(n.X, n.Y, n.Z);
				}
			}

			if (mesh->MTextureCoords[0] != null)
			{
				data.UV = new System.Numerics.Vector2[vertCount];

				for (int i = 0; i < vertCount; i++)
				{
					var uv = mesh->MTextureCoords[0][i];
					data.UV[i] = new System.Numerics.Vector2(uv.X, uv.Y);
				}
			}

			int faceCount = (int)mesh->MNumFaces;

			var indices = new System.Collections.Generic.List<int>();

			for (int f = 0; f < faceCount; f++)
			{
				var face = mesh->MFaces[f];

				if (face.MNumIndices != 3)
				{
					continue;
				}

				indices.Add((int)face.MIndices[0]);
				indices.Add((int)face.MIndices[1]);
				indices.Add((int)face.MIndices[2]);
			}

			data.Indices = indices.ToArray();

			return data;
		}

		#endregion

		#region Assimp in-memory export (to byte[])

		/// <summary>
		/// Export MeshData to a byte array via assimp's in-memory export
		/// (ExportSceneToBlob), then write the blob into a memory medium.
		/// </summary>
		/// <remarks>
		/// Routes through the same assimp scene assembly as AssimpMeshExporter
		/// but to the in-memory blob API instead of the file writer.
		/// </remarks>
		public static byte[] ExportToBytes(MeshData mesh, EMeshFormat format)
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				throw new InvalidOperationException(
					"Assimp native binary is not available on this host.");
			}

			// Reuse the AssimpMeshExporter scene assembly, routed to the
			// blob API instead of the file writer.
			byte[] blobBytes = ExportToBlobBytes(mesh, format);

			// Write the blob into a memory medium (the byte[] round-trips
			// through the medium).
			var medium = new MemoryStreamMedium();

			medium.Write(blobBytes);

			return medium.Buffer;
		}

		private static byte[] ExportToBlobBytes(MeshData mesh, EMeshFormat format)
		{
			var exporter = new AssimpMeshExporter();

			// AssimpMeshExporter doesn't expose the scene; build it here via
			// the same unmanaged assembly, then call ExportSceneToBlob.
			return exporter.ExportToBlob(mesh, AssimpBootstrap.GetFormatId(format));
		}

		#endregion
	}
}
