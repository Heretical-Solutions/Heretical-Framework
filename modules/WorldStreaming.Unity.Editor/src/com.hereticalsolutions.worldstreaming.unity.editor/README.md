# com.hereticalsolutions.worldstreaming.unity.editor

Editor-only Unity 7 CoreCLR adapter for the Heretical Framework world-streaming
stack: the bake/slice/debug tooling over the engine-free `WorldStreaming` core.

- Ported from `Assets/Scripts/Framework/WorldStreaming.Unity.Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. The 13 code files are logic-identical
  except the D-015 namespace strip (`HereticalSolutions.SpacePartitioningV2` →
  `HereticalSolutions.SpacePartitioning`); the generation suffix is removed per the
  migration rules and original identifiers are preserved only in source provenance.
- Editor assembly: `Heretical.WorldStreaming.Unity.Editor.CoreCLR`, Editor platform
  only (`includePlatforms: ["Editor"]`).
- Supported runtime: Unity 7000.0 CoreCLR editor. There is no legacy Mono profile.

## Scope

- `WorldSlicer` / `WorldSlicerWindow` — collect scene statics/renderers and assign
  slice cells (uniform grid, quadtree-on-density, or manual `StreamingCellAuthoring`
  overrides) with write-back; does not move objects.
- `HlodProxyBaker` / `HlodProxyBakerWindow` / `HlodProxyBakeCore` — merge child-cell
  geometry per pyramid node into proxy prefabs plus manifest entries; simplification
  via UnityMeshSimplifier when adopted (see the optional seam below), else
  merged-unsimplified proxies.
- `ManifestBaker` / `ManifestBakerWindow` / `ManifestBakeCore` — turn a slice result
  plus per-renderer mesh metrics into bake cells, run the engine-free bake core over
  the core `StreamingManifestBuilder`/`StreamingManifestValidator`, and emit the
  deterministic schema-1 JSON manifest through the core serializer.
- `MissingContentAuditor` — menu item scanning the open scene for renderers not
  covered by any slice cell or manual override.
- `StreamingDebuggerWindow` — live play-mode inspector over the runtime adapter's
  `WorldStreamerBehaviour` (residency, queue, budgets, governor, per-cell inspector).
- `StreamingCellAuthoring` — manual cell-membership and baked-cell-flag override
  component (`Pinned`/`Interior`/`NoEvict`).

## Dependencies and provenance (Option-C native-NuGet recipe + sibling UPM co-install)

This package vendors **no** DLLs. Engine-independent closure — the consuming project
installs these NuGet packages at the project level **before** this adapter (native
MSBuild NuGet; the UPM package does not resolve its own NuGet dependencies):

- `HereticalSolutions.WorldStreaming.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  supplies `StreamingAssetRole`, `StreamingCellFlags`, `StreamingCellDescriptor`,
  `IStreamingManifest`, and the value types the bake/slice code consumes.
- `HereticalSolutions.WorldStreaming` `0.1.0-alpha.1` (`net10.0`) — supplies
  `StreamingManifest`, `StreamingManifestBuilder`, `StreamingManifestValidator`, and
  `StreamingManifestSerializer`.
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  supplies `AABB3`.

Runtime adapter — **co-install required**:

- `com.hereticalsolutions.worldstreaming.unity` `0.1.0-alpha.1` is declared in this
  package's `dependencies`. The editor tooling calls
  `WorldStreamingUnityConversions.ToAABB3` (slicer bounds) and inspects
  `WorldStreamerBehaviour` (debugger window), so the runtime adapter assembly must be
  present. Unity resolves a `package.json` dependency only from a UPM registry or an
  embedded package: install the runtime adapter from its Git URL (or embed it under
  `Packages/`) alongside this package. The asmdef references its assembly
  `Heretical.WorldStreaming.Unity.CoreCLR` by name; the reference must match the
  runtime adapter's landed assembly name.

The asmdef `precompiledReferences` name the three project-provided DLLs
(`HereticalSolutions.SpacePartitioning.Interfaces.dll`,
`HereticalSolutions.WorldStreaming.Interfaces.dll`,
`HereticalSolutions.WorldStreaming.dll`). After the project-level restore, run the
consuming project's `eng/unity-nuget-reference-path.py` generator so the bridge emits
the matching `ReferencePath` entries; Unity's asmdef converter then resolves the bare
references. See `docs/migration/upm-distribution.md` §9 and decision D-105.

The source asmdef additionally listed `Frustum.Interfaces`, `Frustum`,
`Volumes.Interfaces`, `Volumes`, `Culling.Interfaces`, `Culling`, and the
`SpacePartitioningV2` implementation; zero bodies reference them, so they are excluded
from the package closure per declare-what-you-use (D-005 precedent).

## Optional third-party seam

When the consuming project has `com.whinarn.unitymeshsimplifier` installed, the asmdef
version define `UNITY_MESH_SIMPLIFIER` (expression `1.0.0`, carried from the source
asmdef) enables the merged-proxy simplification path in `HlodProxyBaker`; otherwise
proxies are merged unsimplified. No UnityMeshSimplifier code or DLL is distributed by
this package, and the package builds and installs without it.

## Tests

EditMode tests: `Tests/EditMode/` carries the three engine-free bake/slice-core fixtures —
`HlodProxyBakeTests` (11), `ManifestBakeTests` (5), `WorldSlicerTests` (14), 30 `[Test]`
methods — ported from the source `WorldStreaming.Tests` folder (owner-approved Option A,
2026-12-20; the `*Core` classes they verify — `HlodProxyBakeCore`, `ManifestBakeCore`,
`WorldSliceCore` — live in this package's Editor assembly). Test assembly:
`Heretical.WorldStreaming.Unity.Editor.CoreCLR.Tests` (Editor platform,
`UNITY_INCLUDE_TESTS`, nunit). A Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and apply only after an explicit `Client.Resolve()`
(`docs/migration/upm-distribution.md` §6). `WorldStreaming.Unity.Tests.EditMode` is a
separate candidate (landed with the runtime-adapter sibling).

## License

MIT. See `LICENSE.md`.