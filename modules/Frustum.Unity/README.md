# Frustum.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary frustum adapter (`Frustum.Unity`) into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/Frustum.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.frustum.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 3 ported adapter sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-free cores are NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Frustum.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The pin's `Frustum.Unity` family
  is exactly three `.cs` files (`CameraFrustumView.cs`, `Conversions.cs`, `FrustumGizmos.cs`)
  plus the asmdef; there is no `FrustumV2.Unity` variant under `Assets/Scripts/Framework/`.
  `Conversions.cs` and `FrustumGizmos.cs` carry the documented D-015
  `SpacePartitioningV2.AABB3` → `SpacePartitioning.AABB3` strip (six qualified-name
  occurrences: four code sites and two doc crefs), and `CameraFrustumView.cs` carries the
  D-049 constructor-doc completion with no D-015 change — it has no `SpacePartitioning`
  reference at all (all recorded with per-file hashes in `migration.json`); no ported body
  is byte-identical to the pin, each differing only by these documented changes, while the
  three retained `.cs.meta` files are byte-identical. Imported `.meta` files retain their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product.
- Gate unblocked: this adapter lands the `CameraFrustumView` type that WorldStreaming's
  deferred `CameraStreamingAnchor.cs` consumes, along with the `StreamingDebugDraw`
  debug-gizmo seam and the Monorail sample rig that restore with it (see
  `docs/migration/modules/worldstreaming-unity.md`).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/WorldStreaming.Unity/Logging.Unity). Its local
validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (editor compile, EditMode/PlayMode camera-frustum smoke
tests, Git-URL consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none
is authored in this phase).