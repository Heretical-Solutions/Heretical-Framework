# Culling.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary culling adapter (`Culling.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Culling.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.culling.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 4 ported adapter sources (retained GUIDs)
        ├── Tests/EditMode/        # authored EditMode proofs
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the
module folder — so module documentation and provenance never mix into the
published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-free cores are NOT vendored and NOT a UPM dependency. The consuming
project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Culling.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Culling` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum` `0.1.0-alpha.1`
- `HereticalSolutions.Volumes.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`

plus the sibling UPM adapter `com.hereticalsolutions.frustum.unity.coreclr`
(Git URL; consumed through an asmdef reference — `CameraFrustumView`).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner
rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Culling.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The pin's
  `Culling.Unity` family is exactly four `.cs` files (`CameraCullingView.cs`,
  `CullableProxy.cs`, `CullingGizmos.cs`, `CullingGroupBehaviour.cs`) plus the
  asmdef; there is no `CullingV2.Unity` variant under `Assets/Scripts/Framework/`.
  `CullableProxy.cs` carries the documented D-015
  `SpacePartitioningV2` → `SpacePartitioning` namespace strip (one using
  directive); the other three bodies are byte-identical to the pin, while the
  four retained `.cs.meta` files are byte-identical (all recorded with
  per-file hashes in `migration.json`). Imported `.meta` files retain their
  pinned Unity-generated GUIDs; authored files use deterministic path-based
  GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`);
  all GUIDs were verified unique across the product.
- The engine-free `Culling`/`Culling.Interfaces`/`Culling.Tests` families are
  landed separately (`modules/Culling`, `modules/Culling.Interfaces`); the
  source `Culling.Tests` fixtures are engine-independent and already landed
  with the core module, so this adapter's EditMode tests are authored fresh
  for the Unity-facing surface (no source Unity tests exist at the pin).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step
in this landing (it is a UPM source package, like Math.Unity/Logging.Unity/
Frustum.Unity/WorldStreaming.Unity). Its local validation is packaging
structure, GUID uniqueness, provenance hashes (`eng/import-module.py
--verify`), external MSBuild compile-level evidence against the Unity 7000.0
reference assemblies (with D-111 control compiles), and the Option-C bridge
consistency with the landed adapters. Unity-side verification (editor compile,
EditMode test run, Git-URL consumer install) is a pending owner action. Do not
install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
expose duplicate public types (none is authored in this phase).