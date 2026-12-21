# WorldStreaming.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary world streaming adapter (`WorldStreaming.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/WorldStreaming.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.worldstreaming.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 18 ported adapter sources (retained GUIDs)
        ├── Samples~/Monorail/     # hidden-sample folder: sample asmdef + the 3 ported Monorail sources
        ├── Tests/EditMode/        # settings + loader-normalization tests + test asmdef
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.WorldStreaming.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.WorldStreaming` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1` (camera-anchor frustum-view seam)
- `HereticalSolutions.Volumes` `0.1.0-alpha.1` (composite interest-volume operation)

The camera-anchor seam additionally consumes the `com.hereticalsolutions.frustum.unity.coreclr`
UPM adapter: its runtime asmdef references the adapter assembly `Heretical.Frustum.Unity.CoreCLR`
by name (an asmdef reference, not a package dependency — UPM packages cannot resolve their own
dependencies), so the consuming project installs both adapters.

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/WorldStreaming.Unity/` (+ the sibling
  `WorldStreaming.Unity.Tests.EditMode/` fixtures) at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 24 `.cs` files land; 16 are
  byte-identical; the eight transformed files (`WorldStreamerBehaviour.cs`,
  `WorldStreamingUnityConversions.cs`, `AssetRuntimeCellLoader.cs`,
  `AssetRuntimeCellLoaderTests.cs`, `FakeAssetRuntime.cs`, `StreamingDebugDraw.cs`,
  `MonorailStreamingBootstrap.cs`, `MonorailSampleWorldGenerator.cs`) carry the documented
  D-015 namespace strips (`SpacePartitioningV2`/`AssetPipelineV3`) and consumer-facing doc
  rewrites (recorded with per-file hashes in `migration.json`). Imported `.meta` files retain
  their pinned Unity-generated GUIDs; authored files use deterministic path-based GUIDs from
  the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product.
- The camera-anchor cluster (`CameraStreamingAnchor`, `StreamingDebugDraw`, the Monorail
  sample rig as a true opt-in UPM sample — hidden `Samples~` folder + `package.json` `samples`
  entry) closed 2026-12-20 (owner-approved; the `Frustum.Unity`
  adapter landed #299). The `AssetRuntimeCellLoader` deferral closed 2026-12-20
  (owner-approved; the `HereticalSolutions.AssetPipeline.Interfaces` contracts landed).
  Still deferred: the `WorldStreamerBehaviour` automatic debug-gizmo seam (the driver stays
  seam-free; consumers call `StreamingDebugDraw.DrawStreamer` from their own `OnDrawGizmos`).
  See `docs/migration/modules/worldstreaming-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity). Its local validation is
packaging structure, GUID uniqueness, provenance hashes (`eng/import-module.py --verify`), and
the Option-C bridge consistency with the landed adapters. Unity-side verification (compile,
EditMode run, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none is
authored in this phase).
