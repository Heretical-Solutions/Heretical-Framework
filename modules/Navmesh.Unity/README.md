# Navmesh.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary navmesh adapter (`NavmeshV2.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Navmesh.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.navmesh.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 10 ported runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 2 ported editor tools (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Navmesh` `0.1.0-alpha.1`
- `HereticalSolutions.Pathfinding.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). One UPM co-install dependency is declared:
`com.hereticalsolutions.logging.unity.coreclr` (the Unity debug logger factory).

## Provenance

- Source: `Assets/Scripts/Framework/NavmeshV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 12 `.cs` files land; all carry the
  documented D-015 namespace strips, the core-boundary math constructions are adapted onto
  `System.Numerics.Vector3` (the landed core standardized its boundary math; recorded as
  `numericsBoundaryAdaptation`), `AssemblyInfo.cs` is rewritten for the UPM internals seam,
  and the editor tools carry consumer-facing doc rewrites (recorded with per-file hashes in
  `migration.json`). Imported `.meta` files retain their pinned Unity-generated GUIDs; authored
  files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product and the
  source pin.
- Silk-free remediation (2026-12-20, owner-approved "Remove it."): the source's 13th `.cs` —
  the vestigial `SilkConversions.cs` Unity <-> Silk.NET.Maths converter, dead with zero callers
  (the landed core is System.Numerics/RcVec3f-based) — was removed with its `.cs.meta`, and the
  runtime asmdef's `Silk.NET.Maths.dll` precompiled reference dropped with it; the adapter needs
  no Silk.NET.Maths install (recorded as `deadCodeRemoval` in `migration.json`).
- Naming: the module folder merged unrenamed as `NavmeshV2.Unity` (the batch-10 rename commit
  was lost in branch rebuild — the D-110 known gap) and is renamed `Navmesh.Unity` per the
  D-015 folder-rename convention (owner directive 2026-12-20; sibling precedent
  `Pathfinding.Navmesh.Unity` #230); every product identifier (package id, assembly, namespace)
  removes the generation suffix per D-015 and the landed `FSM.Unity` precedent.
- The source runtime folder carried no asmdef (its code compiled into the discarded `Core`
  umbrella); the CoreCLR runtime asmdef is authored fresh per D-095. The source editor asmdef
  is excluded for the same convention. See `docs/migration/modules/navmeshv2-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like the landed Math/Logging/FSM/WorldStreaming/Physics.Jolt
adapters). Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, bake/path-test run, consumer install) is a pending
owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile —
they would expose duplicate public types (none is authored in this phase).
