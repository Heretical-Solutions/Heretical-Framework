# Heretical Solutions Frustum

Engine-independent frustum contracts, matrix extraction, classification and distance queries, transforms, corners, approximate intersection/union, conservative depth splits, oblique clipping, bounds, and version-stamped view caching. The implementation uses `System.Numerics`; no Unity, DI, logging, native, or third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Frustum.Interfaces`: `Plane3`, `Frustum3`, clip-space/classification/plane enums, and `IFrustumView`. It has no package dependencies.
- `HereticalSolutions.Frustum`: extraction (`Frustum3Ops`), queries (`FrustumQueries`), operations (`FrustumOperations`), and `CachedFrustumView`. It depends on Frustum.Interfaces and SpacePartitioning.Interfaces at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. Source `SpacePartitioningV2` references are normalized to the accepted unversioned SpacePartitioning API. The stale source Math reference is unused and omitted. No DI package is provided because the static operations and caller-composed cache have no binder surface.

## Query and operation contracts

- Plane normals point inward. A point is inside when its signed distance to every plane is non-negative. Extraction and operations preserve normalized planes; invalid extracted planes use the conservative `EverythingInside` fallback.
- `FrustumQueries.ClosestPoint` returns an inside point unchanged. For valid normalized finite frusta, bounded enumeration of six face projections, 15 edge-line projections, and 20 three-plane vertex candidates returns the exact Euclidean closest point without managed allocations. Only finite candidates inside the conservative plane set are considered. Degenerate or empty plane sets retain the conservative two-pass projection fallback.
- Point and sphere classification are exact under the documented plane conventions. AABB classification uses per-plane p/n-vertex tests and OBB classification uses projected radii. Both are **conservative**: a fully outside box can be reported as `Intersecting`; neither test is an exact frustum/box intersection proof, and visible boxes are not reported as `Outside`.
- `ClosestPoint` and classification queries do not allocate. Other operations use caller buffers and/or documented fixed working arrays; no module-wide zero-allocation claim is made.
- Intersection and union are six-plane bounding approximations, not exact convex-polytope Boolean operations. Union fits both corner sets and inflates slightly for floating-point coverage.
- Depth splits preserve the selected linear/logarithmic/blended ratios. Adjacent children are inflated by a small depth-relative epsilon and intentionally overlap near shared boundaries. They provide conservative parent coverage, **not mathematically disjoint exact tiling**.
- Oblique projection supports the documented non-reversed Direct3D/OpenGL conventions. Reversed-Z oblique projection is rejected. Unity camera conversion, platform depth handling, and visual validation are outside this module.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Frustum
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/frustum-verification.md` for actual results and `docs/migration/modules/frustum.md` for the approved migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
