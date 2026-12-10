# Heretical Solutions SpacePartitioning

Engine-independent 2D and 3D spatial indexing using `System.Numerics` and value-AABB bounds. No Unity, DI, logging, native, or physics-engine runtime dependency is required.

## Packages

- `HereticalSolutions.SpacePartitioning.Interfaces`: `AABB2`, `AABB3`, `IBoundsOps`, spatial index/query/raycast/k-nearest contracts, and explicit `SpatialSort` helpers. It has no package dependencies.
- `HereticalSolutions.SpacePartitioning`: bounds operations, the structures below, and `SpacePartitioningFactory`. Its only dependency is the interfaces package.

Both packages target `net10.0`. They are independent of the Unity source repository and contain no `.meta` or asmdef files.

## Structures and workloads

| Workload | Structure |
|---|---|
| Mixed sizes, moderate churn, known extent, 2D | `LooseQuadtree2D<T>` |
| Mixed sizes, moderate churn, known extent, 3D | `LooseOctree3D<T>` |
| Highly dynamic objects, unknown extent, raycasts | `DynamicBVH2D<T>` / `DynamicBVH3D<T>` |
| Open or streaming world | `SpatialHashGrid2D<T>` / `SpatialHashGrid3D<T>` |
| Bounded arena, high insert/remove churn | `UniformGrid2D<T>` / `UniformGrid3D<T>` |
| Static geometry built once | `StaticBVH<TValue,TBounds,TVector,TOps>` or the factory's 2D/3D builders |
| Point k-nearest-neighbor | `KDTree2D<T>` / `KDTree3D<T>` |

Optional source P2 structures and Unity visualization adapters are not part of this migration.

## Query and mutation contract

```csharp
ISpatialIndex<TValue,TBounds,TVector>
    Insert / TryInsert / Remove / Update / TryGetBounds / Contains / Clear
    Query(area, ref visitor)
    Query(area, TValue[] results)

ISpatialRaycaster<TValue,TBounds,TVector>
    Raycast(origin, direction, maxLength, ref visitor)

ISpatialKNearest<TValue,TBounds,TVector>
    KNearest(point, k, results)
```

- Inserting a duplicate throws through `Insert` or returns `false` through `TryInsert`.
- Visitor bounds are the tight registered bounds, not internal fattened/loose bounds.
- Returning `false` from an AABB or raycast visitor stops the entire traversal.
- Mutating an index from its active query visitor is rejected. The static BVH also rejects `Clear` until its query/raycast has left the visitor and released its guard.
- Query and raycast results use implementation-defined order. Raycast hits are **not** guaranteed to arrive by increasing hit distance. Use `SpatialSort.ByDistanceSquared` when sorting by bounds-center distance is required.
- Queries do not promise strict zero-allocation behavior. Allocation is implementation-specific; BVH query/raycast paths use traversal stacks, and k-nearest queries allocate working arrays. Callers remain responsible for visitor and result-buffer allocations.
- Buffer convenience queries stop at the supplied result capacity. Optional raycast and k-nearest working allocations are not a replacement for benchmark evidence.

## Factory example

```csharp
using System.Numerics;
using HereticalSolutions.SpacePartitioning;

var extent = new AABB2(new Vector2(-100f, -100f), new Vector2(100f, 100f));
var index = SpacePartitioningFactory.CreateLooseQuadtree<int>(extent);
index.Insert(42, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));

var results = new int[8];
int count = index.Query(extent, results);
```

The static factory directly constructs ready-to-use structures. A DI binder is intentionally absent because there is no service-composition surface.

## Third-party attribution

`DynamicBVH.cs` contains managed first-party C# adaptations of algorithms from **BepuPhysics v2** (Apache-2.0) and **Box2D v3** (MIT, Erin Catto). Neither project is included as a NuGet package, DLL, native library, or C/C++ source payload.

The implementation package includes `THIRD_PARTY_NOTICES.md` and the exact upstream license texts under `licenses/`. `modules/SpacePartitioning/migration.json` records retrospective upstream revisions, reviewed file hashes, and the modification-notice limitation. First-party Framework code remains MIT; upstream attribution is not a relicensing claim.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/SpacePartitioning
```

Current fresh result: **64 tests passing** (44 migrated source tests and 20 migration contract tests), plus both-TFM builds, package inspection, exact provenance, and isolated interfaces/implementation consumers. See `docs/migration/modules/space-partitioning-verification.md` for command-level evidence.

Migration dossier: `docs/migration/modules/space-partitioning.md`.
