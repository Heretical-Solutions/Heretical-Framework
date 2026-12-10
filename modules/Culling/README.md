# Heretical Solutions Culling

Engine-independent culling for engine-free .NET: a per-pass view snapshot, a shared filter chain (mask, distance bands, frustum, inclusion volumes, extra visibility filters), linear/distance/frustum culler backends, spatial-index broadphase traversal, and the culling-group delta state machine. The implementation uses `System.Numerics`; no Unity, DI, logging, native, or third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Culling.Interfaces`: `CullingView`, `ECullClassification`, `ICullable`, `ICuller`, `ICullVisitor<TItem>`, `ICullingGroup`/`CullingGroupDelta`, and `IVisibilityFilter`. It depends on Frustum.Interfaces, SpacePartitioning.Interfaces, and Volumes.Interfaces at `0.1.0-alpha.1`.
- `HereticalSolutions.Culling`: `CullingOps` (shared filter chain/broadphase), `FrustumCuller`, `DistanceCuller`, `CompositeVisibilityFilter`, and `CullingGroup`. It depends on Culling.Interfaces, Frustum.Interfaces, Frustum, SpacePartitioning.Interfaces, SpacePartitioning, and Volumes.Interfaces at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. Source `SpacePartitioningV2` references are normalized to the accepted unversioned SpacePartitioning API. The source `Culling` asmdef also lists `Volumes`, but the implementation only consumes `IVolume`/`EVolumeClassification` from Volumes.Interfaces, so the Volumes implementation package is not a dependency of the core package. No DI package is provided because the source has no binder surface.

## Behavior contracts

- `CullingOps.Classify` applies filters cheapest-first with short-circuiting: mask, distance bands (item band AND view band), frustum, inclusion volumes (AND-composed), then extra filters in list order. The first `Culled` result stops the chain.
- `ICuller.Cull` visits each candidate exactly once. For the indexed overload only items whose bounds intersect the view's broadphase envelope are candidates; items outside the envelope are implicitly culled and never reported. When no finite envelope exists (no frustum and no view band, or a degenerate frustum) the indexed overload falls back to a full linear traversal.
- All query paths are allocation-free after warmup: visitors are structs passed by `ref`; the static-BVH fast path uses a culler-owned reusable traversal stack instead of the per-query `Stack<int>` of `StaticBVH.Query`. The four `NoAllocTests` gates exercise this on `net10.0`; no broader allocation guarantee is claimed.
- `ICullingGroup.Update` re-evaluates every member against a view and emits exactly one `ItemBecameVisible`/`ItemBecameHidden` delta per changed `(item, viewId)` pair — no missed or duplicate transitions. State is tracked per view id so one group serves several views. `Add` emits no events (a member added while matching emits on the next update); `Remove`/`Clear` emit hidden deltas for currently-visible members. Not thread-safe.
- Culler singletons (`FrustumCuller.Instance`, `DistanceCuller.Instance`) hold only per-query scratch used and released inside each call; a shared instance is safe for sequential culls, but concurrent culls on different threads (or re-entrant culls from a visitor) must use separate instances.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Culling
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/culling-verification.md` for actual results and `docs/migration/modules/culling.md` for the approved migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
