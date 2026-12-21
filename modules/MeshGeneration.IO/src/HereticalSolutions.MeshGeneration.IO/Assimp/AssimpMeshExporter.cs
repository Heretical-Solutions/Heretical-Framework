using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Silk.NET.Assimp;

using AssimpScene = Silk.NET.Assimp.Scene;
using AssimpMesh = Silk.NET.Assimp.Mesh;
using AssimpNode = Silk.NET.Assimp.Node;
using AssimpFace = Silk.NET.Assimp.Face;
using AssimpMaterial = Silk.NET.Assimp.Material;

namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// Assimp-backed mesh exporter. The only unsafe code in the IO module.
	/// Converts MeshData → assimp Scene → aiExportScene.
	/// </summary>
	/// <remarks>
	/// The assimp scene and all referenced buffers are allocated with
	/// <see cref="Marshal.AllocHGlobal(int)"/> (unmanaged) so the native export
	/// call never dereferences GC-pinned managed memory.
	/// <para>
	/// <b>Root-node transform:</b> assimp transforms every vertex and normal
	/// by <c>rootNode->mTransformation</c> during export. A value-initialized
	/// <see cref="System.Numerics.Matrix4x4"/> is <i>all zero</i> (not
	/// identity), so the root node's transform must be set to
	/// <see cref="Matrix4x4.Identity"/> explicitly — otherwise all geometry
	/// collapses to the origin and normals are zeroed, producing an OBJ with a
	/// single vertex.
	/// </para>
	/// </remarks>
	public sealed class AssimpMeshExporter : IMeshExporter
	{
		public void Export(MeshData mesh, string path, EMeshFormat format)
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				throw new InvalidOperationException(
					"Assimp native binary is not available on this host. " +
					"Use the fallback exporter (OBJ/STL/PLY).");
			}

			unsafe
			{
				ExportUnsafe(mesh, path, format);
			}
		}

		private unsafe void ExportUnsafe(
			MeshData mesh,
			string path,
			EMeshFormat format)
		{
			var assimp = Assimp.GetApi();

			int vertCount = mesh.VertexCount;
			int faceCount = mesh.TriangleCount;

			// --- Unmanaged allocations ---
			IntPtr vertsPtr = AllocArray(vertCount * sizeof(Vector3));
			IntPtr normalsPtr = IntPtr.Zero;

			if (mesh.Normals != null)
			{
				normalsPtr = AllocArray(vertCount * sizeof(Vector3));
			}

			IntPtr facesPtr = AllocArray(faceCount * sizeof(AssimpFace));
			IntPtr faceIndicesPtr = AllocArray(faceCount * 3 * sizeof(uint));
			IntPtr meshesPtr = AllocArray(sizeof(IntPtr));
			IntPtr rootMeshIndicesPtr = AllocArray(sizeof(uint));
			IntPtr scenePtr = AllocArray(sizeof(AssimpScene));
			IntPtr rootNodePtr = AllocArray(sizeof(AssimpNode));
			IntPtr materialPtr = IntPtr.Zero;
			IntPtr materialsPtr = IntPtr.Zero;

			try
			{
				// --- Fill vertices ---
				Vector3* verts = (Vector3*)vertsPtr;
				for (int i = 0; i < vertCount; i++)
				{
					verts[i] = mesh.Vertices[i];
				}

				if (mesh.Normals != null)
				{
					Vector3* normals = (Vector3*)normalsPtr;
					for (int i = 0; i < vertCount; i++)
					{
						normals[i] = mesh.Normals[i];
					}
				}

				// --- Fill faces ---
				AssimpFace* faces = (AssimpFace*)facesPtr;
				uint* faceIndices = (uint*)faceIndicesPtr;

				for (int f = 0; f < faceCount; f++)
				{
					faceIndices[f * 3 + 0] = (uint)mesh.Indices[f * 3 + 0];
					faceIndices[f * 3 + 1] = (uint)mesh.Indices[f * 3 + 1];
					faceIndices[f * 3 + 2] = (uint)mesh.Indices[f * 3 + 2];

					faces[f] = new AssimpFace
					{
						MNumIndices = 3,
						MIndices = faceIndices + f * 3
					};
				}

				// --- Mesh ---
				AssimpMesh* meshPtr = (AssimpMesh*)AllocArray(sizeof(AssimpMesh));

				try
				{
					*meshPtr = new AssimpMesh
					{
						MNumVertices = (uint)vertCount,
						MPrimitiveTypes = (uint)PrimitiveType.Triangle,
						MVertices = (Vector3*)vertsPtr,
						MNormals = (Vector3*)normalsPtr,
						MNumFaces = (uint)faceCount,
						MFaces = (AssimpFace*)facesPtr
					};

					// --- Scene ---
					IntPtr* meshesArr = (IntPtr*)meshesPtr;
					meshesArr[0] = (IntPtr)meshPtr;

					uint* rootMeshIndices = (uint*)rootMeshIndicesPtr;
					rootMeshIndices[0] = 0;

					// The OBJ exporter segfaults when the scene has no
					// materials. Always include one default material.
					materialPtr = AllocArray(sizeof(AssimpMaterial));
					AssimpMaterial* material = (AssimpMaterial*)materialPtr;
					*material = new AssimpMaterial();

					materialsPtr = AllocArray(sizeof(IntPtr));
					IntPtr* materialsArr = (IntPtr*)materialsPtr;
					materialsArr[0] = (IntPtr)material;

					AssimpNode* rootNode = (AssimpNode*)rootNodePtr;
					*rootNode = new AssimpNode
					{
						// Assimp's exporters transform every vertex and normal by
						// rootNode->mTransformation. A value-initialized
						// System.Numerics.Matrix4x4 is ALL ZERO, which collapses
						// all geometry to the origin (and zeroes every normal).
						// The identity matrix must be set explicitly.
						MTransformation = Matrix4x4.Identity,
						MNumMeshes = 1,
						MMeshes = rootMeshIndices
					};

					AssimpScene* scene = (AssimpScene*)scenePtr;
					*scene = new AssimpScene
					{
						MNumMeshes = 1,
						MNumMaterials = 1,
						MMeshes = (AssimpMesh**)meshesPtr,
						MMaterials = (AssimpMaterial**)materialsPtr,
						MRootNode = rootNode
					};

					string formatId = AssimpBootstrap.GetFormatId(format);

					var result = assimp.ExportScene(scene, formatId, path, 0u);

					if (result != Return.Success)
					{
						string error = assimp.GetErrorStringS();

						throw new InvalidOperationException(
							$"Assimp export to '{path}' ({formatId}) failed: {error}");
					}
				}
				finally
				{
					Marshal.FreeHGlobal((IntPtr)meshPtr);
				}
			}
			finally
			{
				Marshal.FreeHGlobal(vertsPtr);

				if (normalsPtr != IntPtr.Zero)
				{
					Marshal.FreeHGlobal(normalsPtr);
				}

				Marshal.FreeHGlobal(facesPtr);
				Marshal.FreeHGlobal(faceIndicesPtr);
				Marshal.FreeHGlobal(meshesPtr);
				Marshal.FreeHGlobal(rootMeshIndicesPtr);
				Marshal.FreeHGlobal(scenePtr);
				Marshal.FreeHGlobal(rootNodePtr);

				if (materialPtr != IntPtr.Zero)
				{
					Marshal.FreeHGlobal(materialPtr);
				}

				if (materialsPtr != IntPtr.Zero)
				{
					Marshal.FreeHGlobal(materialsPtr);
				}
			}
		}

		/// <summary>
		/// Builds the assimp scene and exports it to an in-memory blob via
		/// <c>aiExportSceneToBlob</c>. Returns the blob's byte content.
		/// </summary>
		/// <remarks>
		/// Reuses the same scene assembly as the file export. Kept for hosts
		/// that need in-memory bytes (e.g. packaging) rather than a file.
		/// </remarks>
		public byte[] ExportToBlob(MeshData mesh, string formatId)
		{
			if (!AssimpBootstrap.IsNativeAvailable)
			{
				throw new InvalidOperationException(
					"Assimp native binary is not available on this host.");
			}

			unsafe
			{
				return ExportToBlobUnsafe(mesh, formatId);
			}
		}

		private unsafe byte[] ExportToBlobUnsafe(
			MeshData mesh,
			string formatId)
		{
			var assimp = Assimp.GetApi();

			int vertCount = mesh.VertexCount;
			int faceCount = mesh.TriangleCount;

			IntPtr vertsPtr = AllocArray(vertCount * sizeof(Vector3));
			IntPtr normalsPtr = IntPtr.Zero;

			if (mesh.Normals != null)
			{
				normalsPtr = AllocArray(vertCount * sizeof(Vector3));
			}

			IntPtr facesPtr = AllocArray(faceCount * sizeof(AssimpFace));
			IntPtr faceIndicesPtr = AllocArray(faceCount * 3 * sizeof(uint));
			IntPtr meshesPtr = AllocArray(sizeof(IntPtr));
			IntPtr rootMeshIndicesPtr = AllocArray(sizeof(uint));
			IntPtr scenePtr = AllocArray(sizeof(AssimpScene));
			IntPtr rootNodePtr = AllocArray(sizeof(AssimpNode));
			IntPtr meshPtrRaw = AllocArray(sizeof(AssimpMesh));

			// The OBJ exporter segfaults when the scene has no
			// materials. Always include one default material.
			IntPtr materialPtr = AllocArray(sizeof(AssimpMaterial));
			IntPtr materialsPtr = AllocArray(sizeof(IntPtr));

			try
			{
				Vector3* verts = (Vector3*)vertsPtr;
				for (int i = 0; i < vertCount; i++)
				{
					verts[i] = mesh.Vertices[i];
				}

				if (mesh.Normals != null)
				{
					Vector3* normals = (Vector3*)normalsPtr;
					for (int i = 0; i < vertCount; i++)
					{
						normals[i] = mesh.Normals[i];
					}
				}

				AssimpFace* faces = (AssimpFace*)facesPtr;
				uint* faceIndices = (uint*)faceIndicesPtr;

				for (int f = 0; f < faceCount; f++)
				{
					faceIndices[f * 3 + 0] = (uint)mesh.Indices[f * 3 + 0];
					faceIndices[f * 3 + 1] = (uint)mesh.Indices[f * 3 + 1];
					faceIndices[f * 3 + 2] = (uint)mesh.Indices[f * 3 + 2];

					faces[f] = new AssimpFace
					{
						MNumIndices = 3,
						MIndices = faceIndices + f * 3
					};
				}

				AssimpMesh* meshPtr = (AssimpMesh*)meshPtrRaw;

				*meshPtr = new AssimpMesh
				{
					MNumVertices = (uint)vertCount,
					MPrimitiveTypes = (uint)PrimitiveType.Triangle,
					MVertices = (Vector3*)vertsPtr,
					MNormals = (Vector3*)normalsPtr,
					MNumFaces = (uint)faceCount,
					MFaces = (AssimpFace*)facesPtr
				};

				IntPtr* meshesArr = (IntPtr*)meshesPtr;
				meshesArr[0] = (IntPtr)meshPtr;

				uint* rootMeshIndices = (uint*)rootMeshIndicesPtr;
				rootMeshIndices[0] = 0;

				AssimpNode* rootNode = (AssimpNode*)rootNodePtr;
				*rootNode = new AssimpNode
				{
					// See ExportUnsafe: a zero matrix collapses all geometry.
					MTransformation = Matrix4x4.Identity,
					MNumMeshes = 1,
					MMeshes = rootMeshIndices
				};

				AssimpMaterial* material = (AssimpMaterial*)materialPtr;
				*material = new AssimpMaterial();

				IntPtr* materialsArr = (IntPtr*)materialsPtr;
				materialsArr[0] = (IntPtr)material;

				AssimpScene* scene = (AssimpScene*)scenePtr;
				*scene = new AssimpScene
				{
					MNumMeshes = 1,
					MNumMaterials = 1,
					MMeshes = (AssimpMesh**)meshesPtr,
					MMaterials = (AssimpMaterial**)materialsPtr,
					MRootNode = rootNode
				};

				Silk.NET.Assimp.ExportDataBlob* blob =
					assimp.ExportSceneToBlob(scene, formatId, 0u);

				if (blob == null)
				{
					string error = assimp.GetErrorStringS();

					throw new InvalidOperationException(
						$"Assimp blob export ({formatId}) failed: {error}");
				}

				try
				{
					int size = (int)blob->Size;

					var result = new byte[size];

					Marshal.Copy((IntPtr)blob->Data, result, 0, size);

					return result;
				}
				finally
				{
					assimp.ReleaseExportBlob(blob);
				}
			}
			finally
			{
				Marshal.FreeHGlobal(vertsPtr);

				if (normalsPtr != IntPtr.Zero)
				{
					Marshal.FreeHGlobal(normalsPtr);
				}

				Marshal.FreeHGlobal(facesPtr);
				Marshal.FreeHGlobal(faceIndicesPtr);
				Marshal.FreeHGlobal(meshesPtr);
				Marshal.FreeHGlobal(rootMeshIndicesPtr);
				Marshal.FreeHGlobal(scenePtr);
				Marshal.FreeHGlobal(rootNodePtr);
				Marshal.FreeHGlobal(meshPtrRaw);
				Marshal.FreeHGlobal(materialPtr);
				Marshal.FreeHGlobal(materialsPtr);
			}
		}

		private static IntPtr AllocArray(int bytes)
		{
			var ptr = Marshal.AllocHGlobal(bytes);

			unsafe
			{
				// Zero the memory so unset assimp fields are null, not garbage.
				var p = (byte*)ptr;

				for (int i = 0; i < bytes; i++)
				{
					p[i] = 0;
				}
			}

			return ptr;
		}
	}
}
