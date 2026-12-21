using UnityEngine;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

using UnityVector2 = UnityEngine.Vector2;
using UnityVector3 = UnityEngine.Vector3;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// Materializes <see cref="MeshDto"/> payloads into <see cref="Mesh"/>
	/// instances (spec §4.4): vertex positions/normals/UVs, the triangle index
	/// buffer as one submesh, and bone weights when the mesh is skinned.
	///
	/// <para>Conversion: System.Numerics is right-handed, Unity is left-handed —
	/// the Z component of every position/normal is negated and every triangle's
	/// winding is reversed to preserve front faces.</para>
	/// </summary>
	public sealed class MeshMaterializer : IAssetMaterializer<IMeshDto, Mesh>
	{
		/// <inheritdoc/>
		public string TypeTag
		{
			get { return DtoBinarySerializer.TypeTagFor(EDtoKind.Mesh); }
		}

		/// <inheritdoc/>
		public Mesh Materialize(IMeshDto dto, IMaterializeContext context)
		{
			if (dto == null)
				throw new System.ArgumentNullException(nameof(dto));

			Mesh mesh = new Mesh();

			mesh.name = string.IsNullOrEmpty(dto.Name) ? "Mesh" : dto.Name;

			if (dto.Vertices.Length > 65535)
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

			// ---- vertex buffer (RH → LH: negate Z) ----

			System.Numerics.Vector3[] sourceVertices = dto.Vertices;

			UnityVector3[] vertices = new UnityVector3[sourceVertices.Length];

			for (int i = 0; i < sourceVertices.Length; i++)
			{
				vertices[i] = new UnityVector3(
					sourceVertices[i].X,
					sourceVertices[i].Y,
					-sourceVertices[i].Z);
			}

			mesh.vertices = vertices;

			// ---- normals ----

			System.Numerics.Vector3[] sourceNormals = dto.Normals;

			if (sourceNormals.Length == sourceVertices.Length && sourceNormals.Length > 0)
			{
				UnityVector3[] normals = new UnityVector3[sourceNormals.Length];

				for (int i = 0; i < sourceNormals.Length; i++)
				{
					normals[i] = new UnityVector3(
						sourceNormals[i].X,
						sourceNormals[i].Y,
						-sourceNormals[i].Z);
				}

				mesh.normals = normals;
			}

			// ---- UVs ----

			System.Numerics.Vector2[] sourceUVs = dto.UVs;

			if (sourceUVs.Length == sourceVertices.Length && sourceUVs.Length > 0)
			{
				UnityVector2[] uvs = new UnityVector2[sourceUVs.Length];

				for (int i = 0; i < sourceUVs.Length; i++)
					uvs[i] = new UnityVector2(sourceUVs[i].X, sourceUVs[i].Y);

			mesh.uv = uvs;
		}

		// ---- vertex colors ----
		// The DTO's vertex-color layer (schema v2) maps 1:1 onto Unity's
		// COLOR channel — RGBA passes through unchanged (it is not affected
		// by the RH → LH handedness conversion).

		System.Numerics.Vector4[] sourceColors = dto.Colors;

		if (sourceColors.Length == sourceVertices.Length && sourceColors.Length > 0)
		{
			Color[] colors = new Color[sourceColors.Length];

			for (int i = 0; i < sourceColors.Length; i++)
			{
				colors[i] = new Color(
					sourceColors[i].X,
					sourceColors[i].Y,
					sourceColors[i].Z,
					sourceColors[i].W);
			}

			mesh.colors = colors;
		}

		// ---- bone weights ----

			BoneWeightDto[] sourceBoneWeights = dto.BoneWeights;

			if (sourceBoneWeights.Length == sourceVertices.Length && sourceBoneWeights.Length > 0)
			{
				BoneWeight[] boneWeights = new BoneWeight[sourceBoneWeights.Length];

				for (int i = 0; i < sourceBoneWeights.Length; i++)
				{
					BoneWeightDto source = sourceBoneWeights[i];

					BoneWeight boneWeight = new BoneWeight();

					int[] boneIndices = source.BoneIndices;
					float[] sourceWeights = source.Weights;

					int boneCount = boneIndices != null ? boneIndices.Length : 0;

					if (boneCount > 0) boneWeight.boneIndex0 = boneIndices[0];
					if (boneCount > 1) boneWeight.boneIndex1 = boneIndices[1];
					if (boneCount > 2) boneWeight.boneIndex2 = boneIndices[2];
					if (boneCount > 3) boneWeight.boneIndex3 = boneIndices[3];

					float[] safeWeights = sourceWeights != null ? sourceWeights : new float[0];

					if (safeWeights.Length > 0) boneWeight.weight0 = safeWeights[0];
					if (safeWeights.Length > 1) boneWeight.weight1 = safeWeights[1];
					if (safeWeights.Length > 2) boneWeight.weight2 = safeWeights[2];
					if (safeWeights.Length > 3) boneWeight.weight3 = safeWeights[3];

					boneWeights[i] = boneWeight;
				}

				mesh.boneWeights = boneWeights;
			}

			// ---- index buffer: one submesh, winding reversed (RH → LH) ----

			int[] sourceIndices = dto.Indices;

			int[] indices = new int[sourceIndices.Length];

			for (int i = 0; i + 2 < sourceIndices.Length; i += 3)
			{
				indices[i] = sourceIndices[i + 2];
				indices[i + 1] = sourceIndices[i + 1];
				indices[i + 2] = sourceIndices[i];
			}

			mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);

			mesh.RecalculateBounds();

			return mesh;
		}
	}
}
