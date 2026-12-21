# HereticalSolutions.AssetPipeline.Interfaces

Engine-independent contracts for the Heretical Framework asset-pipeline runtime: the archive
manifest records (`ArchiveInfo`, `ArchiveEntry`, `ArchiveCodecId`, `DependencyEdge`,
`IReadOnlyArchiveManifest`, `IAssetArchive`, `IArchiveWriter`, `ArchiveLocator`), the immutable
asset-link records (`AssetLink` and its six sealed kinds, `AssetLinkKind`, `AssetLinkTags`,
`ChainlinkVariant`, `ChainlinkRecord`), the runtime asset manager and its refcounted acquire
leases (`IAssetRuntime`, `IReadOnlyAssetRuntime`, `IAssetRecord`, `IAssetRef<T>`,
`IAsyncAssetRef<T>`, `IAssetArchiveSource`, `UnmountResult`, `OffendingAsset`), the payload
deserialization and materialization seams (`IPayloadDeserializer`, `IAssetMaterializer<TPayload,
TProduct>`, `IMaterializeContext`, `IAssetMaterializerRegistry`), the runtime integrity checker
(`IRuntimeIntegrityChecker`), the worker-thread scheduler (`IWorkScheduler`), and the typed
runtime exceptions (`AssetRuntimeException` and its three sealed subclasses).

## Package

- Package ID: `HereticalSolutions.AssetPipeline.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only (`System`, `System.IO`, `System.Collections.Generic`)
- License: MIT (first-party code)

Contains the source `AssetPipelineV3.Interfaces` folder (27 `.cs` files at the pinned revision):
the archive directory and bake-time writer contracts, the asset-link record family, the runtime
asset manager and lease contracts, the deserialization/materialization seams, the work scheduler,
and the typed exceptions. It does not contain the archive/runtime/tracking/processing/baking/
remote implementations (separate later candidates), the Unity-facing integration, the family's
EditMode/PlayMode test folders, `.meta` sidecars, `.asmdef`, or the source design documents.

The source namespace `HereticalSolutions.AssetPipeline.V3` carried a generation suffix; per D-015
the landed namespace is `HereticalSolutions.AssetPipeline`, and the source folder name is not
carried into target paths. Shipped `///` documentation was normalized per D-049 (source design-spec
citations, stage numbering, and predecessor-generation wording rewritten for API consumers); no
public type, member, or signature changed.

## Relationship to the landed AssetPipeline modules

The already-landed `HereticalSolutions.AssetPipeline.Persistence`,
`HereticalSolutions.AssetPipeline.ResourceHandling`, and `HereticalSolutions.AssetPipeline.VFS`
packages come from the earlier `Asset pipeline*` / `Asset pipelineV2.*` source generations. This
package is the contract surface of the newer `AssetPipelineV3` generation and is additive: it
shares no package, namespace, or fully-qualified type name with them. Note that the six link
record type names (`VFSLink`, `OSLink`, `RTLink`, `Symlink`, `Hardlink`, `Chainlink`) coincide with
concrete type names in `HereticalSolutions.AssetPipeline.Persistence` (the earlier generation's
link model); code importing both namespaces must fully qualify those six names.

## Provenance

Source: `Heretical-Solutions/Heretical-Unity-Projects` at
`e095e8099479b0028f83e968934f43380af4cd0d`, folder
`Assets/Scripts/Framework/AssetPipelineV3.Interfaces/`. Full file-by-file provenance, hashes,
migration changes, and the lineage audit are recorded in the module's `migration.json` and in
`docs/migration/modules/assetpipeline-v3-interfaces.md`.