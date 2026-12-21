using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// A mesh with vertices, normals, UVs, indices, and optional bone weights.
	/// Depends on a material by name.
	/// </summary>
	public interface IMeshDto : IDto
	{
		/// <summary>Name of the material node this mesh binds (null when unbound).</summary>
		string MaterialName { get; }

		/// <summary>Vertex positions.</summary>
		Vector3[] Vertices { get; }

		/// <summary>Vertex normals (may be empty when the source has none).</summary>
		Vector3[] Normals { get; }

		/// <summary>Vertex UVs (may be empty when the source has none).</summary>
		Vector2[] UVs { get; }

		/// <summary>
		/// Per-vertex colors as linear RGBA (may be empty — meshes without a
		/// vertex-color layer). Added in schema version 2; v1 payloads migrate
		/// forward with an empty array.
		/// </summary>
		Vector4[] Colors { get; }

		/// <summary>Triangle indices.</summary>
		int[] Indices { get; }

		/// <summary>Per-vertex skinning weights (empty for unskinned meshes).</summary>
		BoneWeightDto[] BoneWeights { get; }
	}

	/// <summary>
	/// Per-vertex bone indices + weights.
	/// </summary>
	public readonly struct BoneWeightDto
	{
		/// <summary>Bone indices into the skeleton.</summary>
		public readonly int[] BoneIndices;

		/// <summary>Blend weights parallel to <see cref="BoneIndices"/>.</summary>
		public readonly float[] Weights;

		/// <summary>Creates the record.</summary>
		public BoneWeightDto(int[] boneIndices, float[] weights)
		{
			BoneIndices = boneIndices;
			Weights = weights;
		}
	}

	/// <summary>
	/// Immutable mesh DTO. Serialized schema v1; the arrays are cloned on
	/// construction so instances never alias caller buffers.
	/// </summary>
	public sealed class MeshDto : IMeshDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 2;

		/// <summary>Creates the DTO without a vertex-color layer; arrays are cloned.</summary>
		public MeshDto(
			string name,
			string materialName,
			Vector3[] vertices,
			Vector3[] normals,
			Vector2[] uvs,
			int[] indices,
			BoneWeightDto[] boneWeights)
			: this(
				name,
				materialName,
				vertices,
				normals,
				uvs,
				null,
				indices,
				boneWeights)
		{
		}

		/// <summary>Creates the DTO with a vertex-color layer; arrays are cloned.</summary>
		public MeshDto(
			string name,
			string materialName,
			Vector3[] vertices,
			Vector3[] normals,
			Vector2[] uvs,
			Vector4[] colors,
			int[] indices,
			BoneWeightDto[] boneWeights)
			: this(
				CurrentSchemaVersion,
				name,
				materialName,
				vertices,
				normals,
				uvs,
				colors,
				indices,
				boneWeights)
		{
		}

		internal MeshDto(
			int schemaVersion,
			string name,
			string materialName,
			Vector3[] vertices,
			Vector3[] normals,
			Vector2[] uvs,
			int[] indices,
			BoneWeightDto[] boneWeights)
			: this(
				schemaVersion,
				name,
				materialName,
				vertices,
				normals,
				uvs,
				null,
				indices,
				boneWeights)
		{
		}

		internal MeshDto(
			int schemaVersion,
			string name,
			string materialName,
			Vector3[] vertices,
			Vector3[] normals,
			Vector2[] uvs,
			Vector4[] colors,
			int[] indices,
			BoneWeightDto[] boneWeights)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			MaterialName = materialName;
			Vertices = vertices != null ? (Vector3[])vertices.Clone() : new Vector3[0];
			Normals = normals != null ? (Vector3[])normals.Clone() : new Vector3[0];
			UVs = uvs != null ? (Vector2[])uvs.Clone() : new Vector2[0];
			Colors = colors != null ? (Vector4[])colors.Clone() : new Vector4[0];
			Indices = indices != null ? (int[])indices.Clone() : new int[0];
			BoneWeights = boneWeights != null
				? (BoneWeightDto[])boneWeights.Clone()
				: new BoneWeightDto[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Mesh; }
		}

		/// <inheritdoc/>
		public string MaterialName { get; }

		/// <inheritdoc/>
		public Vector3[] Vertices { get; }

		/// <inheritdoc/>
		public Vector3[] Normals { get; }

		/// <inheritdoc/>
		public Vector2[] UVs { get; }

		/// <inheritdoc/>
		public Vector4[] Colors { get; }

		/// <inheritdoc/>
		public int[] Indices { get; }

		/// <inheritdoc/>
		public BoneWeightDto[] BoneWeights { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get
			{
				if (string.IsNullOrEmpty(MaterialName))
					return EmptyDependencies;

				return new[] { MaterialName };
			}
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
