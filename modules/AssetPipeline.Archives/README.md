# HereticalSolutions.AssetPipeline.Archives

Engine-independent archive implementation for the Heretical Framework asset pipeline: the
deterministic bake-time archive writer (`ArchiveWriter`), the deterministic sequential-binary
archive directory/header serializer (`ArchiveDirectorySerializer`, `ArchiveHeader`), the
production file archive with eager verified directory and lazy ranged payload reads
(`FileArchive`, `FileArchiveSource`), the in-memory archive test double (`InMemoryArchive`),
the chunked block-framing codec surface (`IArchiveCodec`, `NoneCodec`, `ArchiveCodecRegistry`),
the block-level LZ4 codec (`Lz4Codec`, compiled unconditionally), the decompressing,
hash-verifying, and ranged read streams (`DecompressingReadStream`, `HashVerifyingReadStream`,
`RangedReadStream`), the bake-time manifest validator (`ArchiveManifestValidator`), the
streaming XXH64 (`XxHash64`), the archive-format constants (`ArchiveFormat`), and the typed
archive-format exceptions (`ArchiveFormatException` and its four sealed subclasses).

## Package

- Package ID: `HereticalSolutions.AssetPipeline.Archives`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- First-party dependencies: `HereticalSolutions.AssetPipeline.Interfaces` (the archive
  contracts this module implements: `IArchiveWriter`, `IAssetArchive`, `IAssetArchiveSource`,
  `IReadOnlyArchiveManifest`, `ArchiveCodecId`, `ArchiveEntry`, `ArchiveInfo`, `ArchiveLocator`,
  `ChainlinkRecord`, `ChainlinkVariant`, `DependencyEdge`)
- Third-party dependencies: `K4os.Compression.LZ4` `[1.3.8]` (exact pin; MIT) — used by the
  `Lz4Codec`, which compiles unconditionally (the former `LZ4_SUPPORT` gate was removed
  2026-12-17). The default registry exposes both `NoneCodec` and `Lz4Codec`; a consumer who wants
  LZ4 selects `Lz4Codec`, one who does not ignores it (see the module dossier).
- License: MIT (first-party code)

Contains the source `AssetPipelineV3.Archives` folder (15 `.cs` files at the pinned revision):
the bake-time writer, the directory/header serializer, the file and in-memory archives, the codec
surface, the read streams, the manifest validator, the hashing, the format constants, and the
typed exceptions. It does not contain the archive/runtime/tracking/processing/baking/remote
implementations (separate later candidates), the Unity-facing integration, the family's
EditMode/PlayMode test folders, `.meta` sidecars, `.asmdef`, or the source design documents.

The source namespace `HereticalSolutions.AssetPipeline.V3.Archives` carried a generation suffix;
per D-015 the landed namespace is `HereticalSolutions.AssetPipeline.Archives` (the contracts it
binds to landed in the D-015-stripped `HereticalSolutions.AssetPipeline`, the parent namespace, so
the contract types resolve through namespace nesting exactly as they did at the source), and the
source folder name is not carried into target paths. Shipped `///` documentation and two runtime
exception messages were normalized per D-049 (source design-spec citations, stage numbering,
predecessor-generation wording, source-folder identifiers, and a `TODO(PersistenceV3)` plan note
rewritten for API consumers); no public type, member, or signature changed. The former `LZ4_SUPPORT`
compile gate was removed (2026-12-17) so `Lz4Codec` compiles unconditionally alongside the
K4os.Compression.LZ4 package reference; LZ4 support is available by default, not dropped.

## Relationship to the landed AssetPipeline modules

The already-landed `HereticalSolutions.AssetPipeline.Persistence`,
`HereticalSolutions.AssetPipeline.ResourceHandling`, and `HereticalSolutions.AssetPipeline.VFS`
packages come from the earlier `Asset pipeline*` / `Asset pipelineV2.*` source generations. This
package is the archive implementation of the newer `AssetPipelineV3` generation and is additive:
it shares no package, namespace, or fully-qualified type name with them. It binds to the
`HereticalSolutions.AssetPipeline.Interfaces` contracts (the same generation's contract surface)
via a project reference.

## Provenance

Source: `Heretical-Solutions/Heretical-Unity-Projects` at
`e095e8099479b0028f83e968934f43380af4cd0d`, folder
`Assets/Scripts/Framework/AssetPipelineV3.Archives/`. Full file-by-file provenance, hashes,
migration changes, and the lineage audit are recorded in the module's `migration.json` and in
`docs/migration/modules/assetpipeline-v3-archives.md`.