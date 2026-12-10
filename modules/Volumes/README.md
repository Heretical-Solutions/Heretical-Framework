# Heretical Solutions Volumes

Engine-independent typed 3D volumes, shape math, composites, placed instances, spatial queries, and enter/exit tracking. The implementation uses `System.Numerics` and the accepted SpacePartitioning packages; no Unity, DI, logging, native, or additional third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Volumes.Interfaces`: volume/payload/instance/registry/visitor/tracking contracts, target samples, and shipped payload data. It depends on SpacePartitioning.Interfaces.
- `HereticalSolutions.Volumes`: sphere, box, OBB, capsule, capped cylinder, plane, and convex-hull shapes; Boolean/inverted/generic volumes; `VolumeInstance`; and the LooseOctree-backed `VolumeRegistry`. It depends on Volumes.Interfaces, SpacePartitioning.Interfaces, and SpacePartitioning.

Both packages target `net10.0`; tests target `net10.0`. Source SpacePartitioningV2 identifiers are normalized to SpacePartitioning. The stale source Math/Logging/Delegates documentation claims are not dependencies. No DI package is provided because directly constructed shapes and the caller-configured registry have no source binder or useful additional composition surface.

## Contracts

- `IVolume` exposes conservative bounds, point containment, signed distance, and conservative AABB classification. `Inside`/`Outside` classifications are sound; uncertain cases return `Intersecting`.
- Capsule and capped-cylinder distance/containment are exact. Convex-hull containment accepts exactly the points whose signed distance is non-positive, including boundary points; its distance is exact inside and in exterior face regions, but underestimates near exterior edges/vertices. Composite min/max formulas are standard CSG fields with correct zero-crossing signs, not exact Euclidean distances everywhere.
- Plane and inverted volumes are unbounded but expose finite bounds proxies for indexing. Registry broadphase therefore truncates their infinite extent. Non-uniform instance scale is not modeled exactly.
- Point queries return containing instances by stable descending priority. AABB queries are unordered and conservative: every `IVolumeInstance`, including custom implementations, has the world query box transformed through `WorldToLocal` before local-shape classification. Query/tracking buffers are pooled; first use and capacity/state growth can allocate, so no strict zero-allocation guarantee is made.
- Tracking emits per-target enter/exit deltas on `UpdateTracking`. Batched targets have independent membership gathers; removed instances produce a final exit, while `Clear` and `UntrackTarget` intentionally do not emit exits. The registry is not thread-safe and rejects registry mutation during active queries/tracking callbacks.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Volumes
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/volumes-verification.md` for actual results and `docs/migration/modules/volumes.md` for the migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
