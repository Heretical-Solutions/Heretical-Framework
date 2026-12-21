# PathfindingV2.Navmesh.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary pathfinding-over-navmesh adapter (`PathfindingV2.Navmesh.Unity`)
into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/PathfindingV2.Navmesh.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.pathfinding.navmesh.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 3 ported sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Navmesh` `0.1.0-alpha.1`
- `HereticalSolutions.Pathfinding.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). Two UPM co-install dependencies are declared:
`com.hereticalsolutions.navmesh.unity.coreclr` (the NavmeshSurface layer) and
`com.hereticalsolutions.logging.unity.coreclr` (the Unity debug logger factory). No
Silk.NET.Maths install is needed by this adapter (the numerics boundary adaptation removed the
last Silk usage — declare-what-you-use).

## Provenance

- Source: `Assets/Scripts/Framework/PathfindingV2.Navmesh.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 3 `.cs` files land; all carry the
  documented D-015 namespace strips, the core-boundary math constructions are adapted onto
  `System.Numerics.Vector3`, and the doc comments carry consumer-facing rewrites (recorded with
  per-file hashes in `migration.json`). Imported `.meta` files retain their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product and the source pin.
- Naming: the module directory keeps the source folder name (`PathfindingV2.Navmesh.Unity`) for
  provenance clarity; every product identifier (package id, assembly, namespace) removes the
  generation suffix per D-015 and the landed `FSM.Unity` precedent.
- The source folder carried no asmdef (its code compiled into the discarded `Core` umbrella);
  the CoreCLR runtime asmdef is authored fresh per D-095. See
  `docs/migration/modules/pathfindingv2-navmesh-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like the landed Math/Logging/FSM/WorldStreaming/Physics.Jolt
adapters). Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, agent path-follow run, consumer install) is a
pending owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR
profile — they would expose duplicate public types (none is authored in this phase).
