using System;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Typed manifest-fragment product DTO emitted by <c>descriptor.emit</c>.
	/// One fragment describes archive-manifest contributions of a recipe run:
	/// entry assignments (guid, name, type tag, archive path), measured sizes,
	/// dependency edges and authored chainlink variants (<c>variant.emit</c>).
	/// The archive builder merges fragments deterministically into the manifest.
	/// </summary>
	public interface IManifestFragmentDto : IDto
	{
		/// <summary>Name of the fragment (conventionally the source base name).</summary>
		new string Name { get; }

		/// <summary>Entry assignments, ordinal-ordered by path.</summary>
		ManifestFragmentEntryDto[] Entries { get; }

		/// <summary>Dependency edges declared by this fragment.</summary>
		ManifestFragmentDependencyDto[] Dependencies { get; }

		/// <summary>Chainlink variant contributions, ordinal-ordered by name then priority.</summary>
		ManifestFragmentChainlinkDto[] Chainlinks { get; }
	}

	/// <summary>
	/// One archive-entry assignment inside a manifest fragment.
	/// </summary>
	public readonly struct ManifestFragmentEntryDto
	{
		/// <summary>Stable asset guid (derived deterministically by the emitting recipe).</summary>
		public readonly Guid Guid;

		/// <summary>Asset name (used by chainlink / name resolution).</summary>
		public readonly string Name;

		/// <summary>Type tag (the DTO serializer's format tag, e.g. "Mesh").</summary>
		public readonly string TypeTag;

		/// <summary>VFS path of the payload inside the archive.</summary>
		public readonly string Path;

		/// <summary>
		/// Serialized payload size in bytes, measured at bake — estimated-bytes
		/// metadata comes from actual serialized product sizes.
		/// </summary>
		public readonly int EstimatedBytes;

		/// <summary>Creates the record.</summary>
		public ManifestFragmentEntryDto(
			Guid guid,
			string name,
			string typeTag,
			string path,
			int estimatedBytes)
		{
			Guid = guid;
			Name = name;
			TypeTag = typeTag;
			Path = path;
			EstimatedBytes = estimatedBytes;
		}
	}

	/// <summary>
	/// One dependency edge contribution: <see cref="From"/> depends on
	/// <see cref="To"/>.
	/// </summary>
	public readonly struct ManifestFragmentDependencyDto
	{
		/// <summary>Guid of the dependent asset.</summary>
		public readonly Guid From;

		/// <summary>Guid of the dependency.</summary>
		public readonly Guid To;

		/// <summary>Creates the record.</summary>
		public ManifestFragmentDependencyDto(Guid from, Guid to)
		{
			From = from;
			To = to;
		}
	}

	/// <summary>
	/// One chainlink variant contribution: a name maps a variant guid at an
	/// explicit priority. The archive builder merges contributions with equal
	/// names into a single chainlink record.
	/// </summary>
	public readonly struct ManifestFragmentChainlinkDto
	{
		/// <summary>Logical chainlink name.</summary>
		public readonly string Name;

		/// <summary>Resolution priority; lower values win.</summary>
		public readonly int Priority;

		/// <summary>Guid of the variant asset.</summary>
		public readonly Guid Guid;

		/// <summary>Creates the record.</summary>
		public ManifestFragmentChainlinkDto(string name, int priority, Guid guid)
		{
			Name = name;
			Priority = priority;
			Guid = guid;
		}
	}

	/// <summary>
	/// Immutable manifest-fragment DTO. Serialized schema v1.
	/// </summary>
	public sealed class ManifestFragmentDto : IManifestFragmentDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Creates the DTO; arrays are cloned.</summary>
		public ManifestFragmentDto(
			string name,
			ManifestFragmentEntryDto[] entries,
			ManifestFragmentDependencyDto[] dependencies,
			ManifestFragmentChainlinkDto[] chainlinks)
			: this(CurrentSchemaVersion, name, entries, dependencies, chainlinks)
		{
		}

		internal ManifestFragmentDto(
			int schemaVersion,
			string name,
			ManifestFragmentEntryDto[] entries,
			ManifestFragmentDependencyDto[] dependencies,
			ManifestFragmentChainlinkDto[] chainlinks)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			Entries = entries != null
				? (ManifestFragmentEntryDto[])entries.Clone()
				: new ManifestFragmentEntryDto[0];
			Dependencies = dependencies != null
				? (ManifestFragmentDependencyDto[])dependencies.Clone()
				: new ManifestFragmentDependencyDto[0];
			Chainlinks = chainlinks != null
				? (ManifestFragmentChainlinkDto[])chainlinks.Clone()
				: new ManifestFragmentChainlinkDto[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.ManifestFragment; }
		}

		/// <summary>
		/// Fragments carry guid references, not name references — the dependency
		/// surface is the <see cref="Dependencies"/> record set.
		/// </summary>
		public string[] DependencyNames
		{
			get { return EmptyDependencies; }
		}

		/// <inheritdoc/>
		public ManifestFragmentEntryDto[] Entries { get; }

		/// <inheritdoc/>
		public ManifestFragmentDependencyDto[] Dependencies { get; }

		/// <inheritdoc/>
		public ManifestFragmentChainlinkDto[] Chainlinks { get; }

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
