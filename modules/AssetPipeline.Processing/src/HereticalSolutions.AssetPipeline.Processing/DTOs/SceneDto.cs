using System.Numerics;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Root container for an imported 3D scene. Depends on the referenced mesh /
	/// material / animation / skeleton nodes by name.
	/// </summary>
	public interface ISceneDto : IDto
	{
		/// <summary>Scene graph nodes (roots reference children by name).</summary>
		SceneNodeDto[] Nodes { get; }

		/// <summary>Names of the mesh nodes this scene references.</summary>
		string[] MeshNames { get; }

		/// <summary>Names of the material nodes this scene references.</summary>
		string[] MaterialNames { get; }

		/// <summary>Names of the animation nodes this scene references.</summary>
		string[] AnimationNames { get; }

		/// <summary>Name of the skeleton node this scene references (null when none).</summary>
		string SkeletonName { get; }
	}

	/// <summary>
	/// A node in the scene hierarchy. Mesh references are indices into the
	/// owning scene's mesh name list.
	/// </summary>
	public readonly struct SceneNodeDto
	{
		/// <summary>Node name.</summary>
		public readonly string Name;

		/// <summary>Local transform.</summary>
		public readonly Matrix4x4 LocalTransform;

		/// <summary>Indices into the scene's <c>MeshNames</c> list.</summary>
		public readonly int[] MeshIndices;

		/// <summary>Names of the child nodes.</summary>
		public readonly string[] Children;

		/// <summary>Creates the record.</summary>
		public SceneNodeDto(
			string name,
			Matrix4x4 localTransform,
			int[] meshIndices,
			string[] children)
		{
			Name = name;
			LocalTransform = localTransform;
			MeshIndices = meshIndices;
			Children = children;
		}
	}

	/// <summary>
	/// Immutable scene DTO. Serialized schema v1.
	/// </summary>
	public sealed class SceneDto : ISceneDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Creates the DTO; arrays are cloned.</summary>
		public SceneDto(
			string name,
			SceneNodeDto[] nodes,
			string[] meshNames,
			string[] materialNames,
			string[] animationNames,
			string skeletonName)
			: this(
				CurrentSchemaVersion,
				name,
				nodes,
				meshNames,
				materialNames,
				animationNames,
				skeletonName)
		{
		}

		internal SceneDto(
			int schemaVersion,
			string name,
			SceneNodeDto[] nodes,
			string[] meshNames,
			string[] materialNames,
			string[] animationNames,
			string skeletonName)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			Nodes = nodes != null ? (SceneNodeDto[])nodes.Clone() : new SceneNodeDto[0];
			MeshNames = meshNames != null ? (string[])meshNames.Clone() : new string[0];
			MaterialNames = materialNames != null ? (string[])materialNames.Clone() : new string[0];
			AnimationNames = animationNames != null ? (string[])animationNames.Clone() : new string[0];
			SkeletonName = skeletonName;
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Scene; }
		}

		/// <inheritdoc/>
		public SceneNodeDto[] Nodes { get; }

		/// <inheritdoc/>
		public string[] MeshNames { get; }

		/// <inheritdoc/>
		public string[] MaterialNames { get; }

		/// <inheritdoc/>
		public string[] AnimationNames { get; }

		/// <inheritdoc/>
		public string SkeletonName { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get
			{
				int count = MeshNames.Length
					+ MaterialNames.Length
					+ AnimationNames.Length
					+ (string.IsNullOrEmpty(SkeletonName) ? 0 : 1);

				if (count == 0)
					return EmptyDependencies;

				string[] result = new string[count];

				int write = 0;

				for (int i = 0; i < MeshNames.Length; i++)
					result[write++] = MeshNames[i];

				for (int i = 0; i < MaterialNames.Length; i++)
					result[write++] = MaterialNames[i];

				for (int i = 0; i < AnimationNames.Length; i++)
					result[write++] = AnimationNames[i];

				if (!string.IsNullOrEmpty(SkeletonName))
					result[write++] = SkeletonName;

				return result;
			}
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
