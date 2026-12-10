# Heretical Solutions Grid

Engine-independent two-dimensional cell maps, chunked streaming, multi-grid topology, occupancy, raycasts, line of sight, and pathfinding helpers using `System.Numerics`. Source `GridV2` identifiers are normalized to `Grid`; no Unity, DI, SpacePartitioning, Persistence, native, or third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Grid.Interfaces`: coordinates, addresses, connections/permissions, cell payloads, placements, and map/topology/occupancy/streaming contracts. It has no package dependencies.
- `HereticalSolutions.Grid`: dense, sparse, and chunked maps; anchor-driven streaming; grid instances/topology; occupancy; raycast/line-of-sight queries; and neighborhood/heuristic helpers. It depends only on Grid.Interfaces.

Both packages target `net10.0`; tests target `net10.0`. No DI package is provided because callers directly construct maps, topology, occupancy, streamer policies, and optional serializers; the source has no binder or useful additional composition surface.

## Contracts and boundaries

- `GridAddress` preserves the full grid ID and signed coordinates. Occupancy uses the complete value as its key and supports distinct entities at addresses outside legacy 16-bit/24-bit truncation ranges. `GetEntities` returns a read-only span over a newly allocated snapshot; it is not an allocation-free live view.
- Required connection permissions are conjunctive: every requested flag must be present, and `None` imposes no requirement. Explicit connections survive placement-driven Neighbor rebuilds. Automatic adjacency is limited to coplanar identity-rotation grids with matching tile sizes, including non-square tiles.
- `TryResolve` handles every one-cell edge/corner candidate in a regular grid neighborhood, preserves explicit-portal behavior, and allows at most eight connection transitions before failing. Call `RebuildDirtyConnections` after placement updates; base-derived instances and registry placements are synchronized by `SetPlacement`.
- Chunk cell access and replacement require Loaded/Active residency. Streaming uses caller-selected load/unload budgets and an optional serializer; buffers, collections, and serialization can allocate.
- Raycast and line-of-sight operate in grid coordinate space and use `GridAddress` at every transition. LOS uses Bresenham steps with a finite topology-cell budget. It is not an arbitrary rotated world-space ray solver; callers must segment/remap such queries as appropriate for their placements. No A* or pathfinding engine is included.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Grid
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/grid-verification.md` for actual results and `docs/migration/modules/grid.md` for the exact migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
