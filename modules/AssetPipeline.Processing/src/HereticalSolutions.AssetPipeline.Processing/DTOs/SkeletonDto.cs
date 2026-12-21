using System.Numerics;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Skeleton bone hierarchy with inverse bind poses.
	/// </summary>
	public interface ISkeletonDto : IDto
	{
		/// <summary>Bones in hierarchy order (parents before children).</summary>
		BoneDto[] Bones { get; }
	}

	/// <summary>
	/// One skeleton bone.
	/// </summary>
	public readonly struct BoneDto
	{
		/// <summary>Bone name.</summary>
		public readonly string Name;

		/// <summary>Index of the parent bone, or -1 for roots.</summary>
		public readonly int ParentIndex;

		/// <summary>Inverse bind pose matrix.</summary>
		public readonly Matrix4x4 InverseBindPose;

		/// <summary>Creates the record.</summary>
		public BoneDto(string name, int parentIndex, Matrix4x4 inverseBindPose)
		{
			Name = name;
			ParentIndex = parentIndex;
			InverseBindPose = inverseBindPose;
		}
	}

	/// <summary>
	/// Immutable skeleton DTO. Serialized schema v1.
	/// </summary>
	public sealed class SkeletonDto : ISkeletonDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Creates the DTO; the bone array is cloned.</summary>
		public SkeletonDto(string name, BoneDto[] bones)
			: this(CurrentSchemaVersion, name, bones)
		{
		}

		internal SkeletonDto(int schemaVersion, string name, BoneDto[] bones)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			Bones = bones != null ? (BoneDto[])bones.Clone() : new BoneDto[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Skeleton; }
		}

		/// <inheritdoc/>
		public BoneDto[] Bones { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get { return EmptyDependencies; }
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
