# Heretical Solutions WorldStreaming

Engine-independent world streaming core: anchors and the desired-set pipeline, the baked in-memory manifest with its loose-octree/static-BVH region index and deterministic JSON persistence, the scheduler with memory governor, budgets, and eviction/scheduling policies, HLOD pyramids with distance-band and screen-space-error metrics, fake in-memory loaders and instance adapters, integrity/stats diagnostics, volume/frustum/grid streaming adapters, and the composition factory. `System.Numerics` and the accepted SpacePartitioning/Frustum/Volumes/Grid packages are the only runtime dependencies; no Unity, DI, logging, native, or third-party dependency is required.

## Packages

- `HereticalSolutions.WorldStreaming`: the complete engine-free core (42 implementation files over the parallel `HereticalSolutions.WorldStreaming.Interfaces` contracts). It depends on WorldStreaming.Interfaces, SpacePartitioning.Interfaces, SpacePartitioning, Frustum.Interfaces, Frustum, Volumes.Interfaces, Volumes, Grid.Interfaces, and Grid — all `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. Source SpacePartitioningV2/GridV2 identifiers are normalized to SpacePartitioning/Grid per D-015. No DI package is provided because the source family declares no binder; `WorldStreamingFactory.CreateDefault` is the shipped composition surface and the scheduler/loader/governor accept injected policies and budgets.

## Contracts and behavior

- `StreamingManifest` is the in-memory baked world description: descriptors keyed by `StreamingCellId`, duplicate ids rejected, `BuildRegionIndex()` returning a `LooseOctree3D` (default, incremental) or `StaticBVH` (baked) over cell bounds. `StreamingManifestSerializer` writes/reads a canonical, deterministic schema-1 JSON (sorted cells/assets, "R" float round-trip, invariant culture, non-finite floats rejected, unknown schema versions rejected); it intentionally does not ride the Persistence serialization pipeline until that pipeline is available to engine-independent assemblies.
- The scheduler processes anchor sets through a `DesiredSetComputer` broadphase over the region index, applies deterministic ordering and budget trips, gates loads through the `MemoryGovernor` reservation accounting with eviction grace passes, and tracks residency through `ResidentRegistry`. HLOD transitions coalesce into the scheduler queue and spread across passes.
- Streaming volumes classify anchor influence exactly for sphere/box shapes; `FrustumStreamingVolume.DistanceTo` is a documented conservative overestimate (sum of per-plane violations), never an underestimate. `GridStreamingBridge` refcounts chunk residency per covering cell over a `ChunkedGridMap`; chunks shared by two resident cells survive the unload of either. Grid dependency direction is WorldStreaming → Grid only; payload persistence stays with the map's `IChunkSerializer` hook.
- The fake loader/adapter pair is fully in-memory and deterministic (`CompleteAll`/`Complete`/`Cancel`/`Release`), suitable for tests and headless simulation; `StreamingIntegrityChecker.AssertBalanced` throws on held-handle/residency imbalance in dev builds.
- None of the core types is thread-safe; drive one scheduler per manifest from one thread.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/WorldStreaming
```

The verifier performs locked restore, the Release build, the NUnit suite, package/provenance inspection, and an isolated implementation consumer using only local packages. See `docs/migration/modules/worldstreaming.md` for the migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included; the `WorldStreaming.Unity`, `.Unity.Editor`, and PlayMode layers plus the three Unity.Editor-coupled test fixtures are separate candidates.