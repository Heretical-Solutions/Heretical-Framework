# HereticalSolutions.WorldStreaming.Interfaces

Engine-independent world streaming contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.WorldStreaming.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1` (migrated
  contracts module; supplies `AABB3` and `ISpatialIndex<TValue, TBounds, TVector>`)
- License: MIT

Contains the world-streaming contract surface: streaming anchors and the world-offset provider seam
(`IStreamingAnchor`, `IWorldOffsetProvider`, and the shipped identity `ZeroWorldOffsetProvider`),
the cell state machine and its identity/descriptor/flag/role value types (`CellState`,
`IStreamingCell`, `StreamingCellId`, `StreamingCellDescriptor`, `StreamingAssetEntry`,
`StreamingAssetRole`, `StreamingCellFlags`), the read-only baked-manifest facade over its spatial
region index (`IStreamingManifest`), the load-handle and pluggable content-loader contracts
(`IStreamingHandle`, `LoadState`, `LoadPriority`, `ICellContentLoader`, `ILoadedContent`,
`IAssetInstanceAdapter`), HLOD control and interchangeable LOD metrics (`IHlodController`,
`ILodMetric`), memory governance (`IMemoryBudget`, `IMemoryEstimator`), replaceable eviction and
scheduling policies with their candidate/scoring value types (`IEvictionPolicy`, `EvictionCandidate`,
`ISchedulingPolicy`, `StreamingOpInfo`, `StreamingOpKind`), diagnostics (`IStreamingIntegrityChecker`,
`IntegrityReport`, `IStreamingStats`, `StreamingCounters`, `StreamingGauges`), and the delegate-based
pipeline events (`IStreamingEvents`). It does not contain the streaming orchestrator/core
implementation, the Unity editor/runtime layers, the test suites, `.meta` files, or asmdefs.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.WorldStreaming;

// `manifest` comes from the world streaming core implementation package.
IStreamingManifest manifest = BuildManifest();
IWorldOffsetProvider offsets = new ZeroWorldOffsetProvider();

ISpatialIndex<StreamingCellId, AABB3, Vector3> regionIndex = manifest.BuildRegionIndex();
foreach (StreamingCellDescriptor cell in manifest.All)
{
    Vector3 streamingCenter = cell.Bounds.Center - offsets.CurrentOffset;
    regionIndex.Insert(cell.Id, cell.Bounds);
}
```

## Scope

This package is the contracts boundary of the WorldStreaming family (D-026/D-027): the source
contracts folder is imported as its own top-level module per the D-101 module-boundary convention.
The source folder and its namespace were already generation-suffix-free; the only normalized
identifier is the consumed spatial-contracts dependency namespace, per the product
generation-suffix policy (the exact normalization map lives in `migration.json` and the dossier;
original identifiers remain only in `sourcePath`/provenance). The `WorldStreaming` core
implementation, its test suites, and the Unity editor/runtime layers are separate migration
candidates. There is no DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/WorldStreaming.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects
package/provenance, and compiles an interface-only consumer with the exact declared closure (this
package plus `HereticalSolutions.SpacePartitioning.Interfaces`).

See the [module dossier](../../docs/migration/modules/worldstreaming-interfaces.md).