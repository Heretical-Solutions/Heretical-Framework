# Profiling.Backends.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity Profiler backend (`ProfilingV2.Backends.Unity`, one source file) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Profiling.Backends.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.profiling.backends.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 1 ported backend source (retained GUID)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic contracts are NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet package at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). Consuming code additionally installs
`HereticalSolutions.Profiling` (core) at the project level to create sessions; the backend
registers through `IProfilerSession.AddBackend` — the composition seam the batch-6 factory
rework left for adapters (see `docs/migration/modules/profiling.md`).

## Provenance

- Source: `Assets/Scripts/Framework/ProfilingV2.Backends.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The single `.cs` file lands with
  the documented D-015 namespace strip (`HereticalSolutions.Profiling.V2.Backends.Unity` →
  `HereticalSolutions.Profiling.Backends.Unity`; one line, recorded with per-file hashes in
  `migration.json`). The imported `.meta` retains its pinned Unity-generated GUID
  (byte-identical). Authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across
  the product.
- The source folder carries no asmdef; the CoreCLR runtime asmdef is authored fresh per the
  D-095 convention (declare-what-you-use: only the contracts DLL; `UnityEngine` comes from
  the editor).
- Sibling adapters stay out: `ProfilingV2.Unity` waits for the Tracy backend
  (`docs/migration/modules/profiling-tracy-backend-audit.md`) and
  `ProfilingV2.Unity.Visualization` waits for DearImGui.Unity + the Tracy backend +
  MemoryProfiling (`docs/migration/modules/profilingv2-unity-adapter-blockers.md`).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity).
Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. The source family has no EditMode tests for this backend (`ProfilingV2.Tests`
covers the core/aggregate paths only), so no tests are imported or authored; Unity-side
verification (compile, consumer install, runtime profiler-window exercise) is a pending
owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile —
they expose duplicate public types (none is authored in this phase).