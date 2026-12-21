# Entities.Universe.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Authored Unity-host integration for the entity universe stack, in the standard
module layout:

```text
modules/Entities.Universe.Unity/
├── migration.json                 # provenance: authored files + target hashes
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.entities.universe.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + UniverseHost + UniverseTickBehaviour
        ├── Tests/EditMode/        # host/driver/projection EditMode tests + test asmdef
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the
module folder — so module documentation and provenance never mix into the
published package payload.

## Provenance

This module is **authored**, not an import: no source snapshot is imported and
no `sourceSha256` is manufactured (per the D-081/D-083/D-088 authored-provenance
precedent). `migration.json` carries `authoredAgainstContracts: true`, zero
imported files, and `authoredFiles` target hashes for every landed file. The
adapter is authored against the landed engine-independent universe contracts
(`HereticalSolutions.Entities.Interfaces`, `HereticalSolutions.Entities.Universe.Interfaces`,
`HereticalSolutions.Entities.Multiworld`, `HereticalSolutions.Entities.ArchECS`)
and the repo's Unity adapter conventions (Option-C distribution, D-095 asmdef
shape, deterministic authored GUIDs).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent universe stack is NOT vendored and NOT a UPM dependency.
The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter. The direct set:

- `HereticalSolutions.Entities.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.Universe.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.Multiworld` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.ArchECS` `0.1.0-alpha.1`

plus the first-party transitive closure (`HereticalSolutions.Entities`,
`HereticalSolutions.Entities.Snapshots`, `HereticalSolutions.ObjectPools.Interfaces`,
`HereticalSolutions.ObjectPools`, `HereticalSolutions.Allocations` — all
`0.1.0-alpha.1`) and `Arch` `2.1.0` (existing reviewed third-party dependency of
`HereticalSolutions.Entities.ArchECS`; no new election).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py` in the consuming project;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no
runtime downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

The projected-package provenance record (exact package set + versions) is in
`migration.json`; nupkg hash pins are deferred — at recording time the
universe-stack packages were not yet published to the feed (publication is
owner-executed) and `dotnet pack` output is non-deterministic, so the base git
revision is the reproducibility pin until publication (see `migration.json`
notes).

## Scope

The Unity HOST integration for the universe: the `UniverseHost` bootstrap/
composition root (universe creation, host-owned Arch domain managers, disposal
coherence), the `UniverseTickBehaviour` fixed-rate tick driver (bounded catch-up;
composes the universe's declared sequential tick lifecycle — never parallelizes
or reorders it), and the projection/host binding surface composed through the
universe. Explicitly out (recorded in the package README): Unity ECS rewrite,
LiteEntitySystem-in-Unity (separate work — the LES package's Unity extensions
and transport story differ), a concrete Unity view binder (the engine-independent
`ViewBindingRequest`/`IViewBinder` seam is composed by consumers; a prefab/pool
binder is a follow-on host-binding surface), and a disk-persistence seam
(consumers compose the universe's snapshot surface directly).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in
this landing (it is a UPM source package, like Math.Unity/WorldStreaming.Unity/
Frustum.Unity — the Entities family carries no workflow verifier steps). Its
local validation is packaging structure, GUID uniqueness, authored provenance
hashes (`eng/import-module.py --verify`), and reference-assembly compile checks
against the Unity 7000.0.0a23 reference assemblies + the packaged framework
artifacts. Unity-side verification (editor compile, EditMode run, Git-URL
consumer install, ReferencePath bridge resolve) is a pending owner action; no
Unity editor instance was available to this session. Do not install a legacy
Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate
public types (none is authored in this phase).