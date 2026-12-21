namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Kind tag of a typed DTO node: an imported document carries typed DTO
	/// nodes — mesh/material/texture/animation/skeleton/scene.
	/// Raw marks an opaque pass-through payload (the Raw fallback importer).
	/// There is no particle kind: particle-effect files fall to the Raw fallback
	/// importer.
	/// </summary>
	public enum EDtoKind
	{
		/// <summary>Opaque pass-through payload (Raw capability).</summary>
		Raw = 0,

		/// <summary>Mesh geometry (<see cref="IMeshDto"/>).</summary>
		Mesh = 1,

		/// <summary>Material (<see cref="IMaterialDto"/>).</summary>
		Material = 2,

		/// <summary>Texture (<see cref="ITextureDto"/>).</summary>
		Texture = 3,

		/// <summary>Skeletal animation clip (<see cref="IAnimationDto"/>).</summary>
		Animation = 4,

		/// <summary>Skeleton bone hierarchy (<see cref="ISkeletonDto"/>).</summary>
		Skeleton = 5,

		/// <summary>Scene hierarchy root (<see cref="ISceneDto"/>).</summary>
		Scene = 6,

		/// <summary>
		/// Typed manifest-fragment product (<see cref="IManifestFragmentDto"/>) —
		/// emitted by <c>descriptor.emit</c> / <c>variant.emit</c>, merged into the
		/// archive manifest by the archive builder.
		/// </summary>
		ManifestFragment = 7,
	}

	/// <summary>
	/// Base of the versioned DTO node contracts. Every DTO carries a
	/// <see cref="SchemaVersion"/> (the schema versioning convention) and
	/// exposes its name-based intra-document dependencies
	/// (<see cref="DependencyNames"/>).
	/// </summary>
	public interface IDto
	{
		/// <summary>Schema version of the payload (current version for new instances).</summary>
		int SchemaVersion { get; }

		/// <summary>Node name; unique inside the owning document / product set.</summary>
		string Name { get; }

		/// <summary>Kind tag of this DTO.</summary>
		EDtoKind Kind { get; }

		/// <summary>
		/// Names of other DTO nodes (in the same document / product set) this node
		/// depends on. Name-based intra-document references.
		/// </summary>
		string[] DependencyNames { get; }
	}
}
