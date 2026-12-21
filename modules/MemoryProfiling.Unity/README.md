# MemoryProfiling.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Dear ImGui memory-profiling UI (`MemoryProfiling`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/MemoryProfiling.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.memoryprofiling.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + 2 ported sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

**Prerequisite:** this module lands on top of the `DearImGui.Unity` UPM adapter
(`com.hereticalsolutions.dearimgui.unity.coreclr`, landed 2026-12-18 batch 10 UPM campaign),
which provides `IImGuiDrawable` and the `AImGuiScreenspaceOverlayGPURenderer` base class both
ported sources consume. The batch-10 audit (same date, earlier) had STOPPED this family on that
unlanded prerequisite; the owner's 2026-12-18 re-run directive ("MemoryProfiling - do it")
authorized landing once DearImGui.Unity landed, overriding the D-007 Hold/supersession tension
with `ProfilingV2.Memory` (which remains a separate future candidate).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The Dear ImGui core and the third-party closure are NOT vendored and NOT NuGet dependencies of
this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then the UPM adapters, then this adapter:

- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the engine-independent Dear ImGui core;
  brings the exact-pinned `ImGui.NET` `1.91.6.1` (native `cimgui`)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`

and the UPM adapters

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — `IImGuiDrawable`,
  `AImGuiScreenspaceOverlayGPURenderer`, `ImGuiCustomController`
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the `LoggerFactoryUnity`
  debug logger factory the base class builds its logger with

Both UPM adapters are declared in this package's `dependencies` per the landed DearImGui.Unity /
Physics.Jolt.Unity co-install pattern; the consumer supplies them by Git URL or embed (UPM
resolves version dependencies only from a registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names: `HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `ImGuiNET.dll`) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No NuGetForUnity
TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

**ClrMD is optional and NOT required by this landing:** the ported sources compile clean without
`Microsoft.Diagnostics.Runtime` (`#if CLRMD_ENABLED` fallback paths). The ClrMD version election
(`3.1.512801` source-declared vs `4.0.726401` ledger-observed) and license/target-support
verification are a documented optional follow-up (`docs/migration/third-party-ledger.md`).

## Provenance

- Source: `Assets/Scripts/Framework/MemoryProfiling/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Both ported `.cs` files land
  **byte-identical** — no namespace strip (the family carries no generation suffixes), no doc
  rewrites (the `///` docs are consumer-facing), no behavior changes. The imported `.cs.meta`
  sidecars keep their pinned Unity-generated GUIDs
  (`af046e5b06a093f0ea2e9b3d6ec9d765`, `347eb11da0d96b610a7a00a0a209020b`); authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source folder carried no asmdef (its code compiled into the parent
  `Assets/Scripts/Framework/Framework.asmdef` umbrella); the runtime CoreCLR asmdef
  `Heretical.MemoryProfiling.Unity.ImGui.asmdef` is authored fresh per the D-095 convention.
  Recorded in `migration.json`.
- Excluded: `Examples/MemoryProfilingExample.cs` (+ sidecar) — the owner standing rule (2026-12-18)
  places Samples in a SEPARATE Samples module; recorded as a deferred Samples candidate (its
  dependency closure is fully landed). Also excluded: the Framework-level folder sidecar, the
  `Examples.meta` sidecar, the two internal source `.md` docs (the `IMPLEMENTATION_SUMMARY.md` is
  stale — wrong base class, wrong default key), and the `module.dependencies.json` NuGetForUnity
  manifest (ClrMD provenance recorded in the dossier). See
  `docs/migration/modules/memoryprofiling-imgui.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity/DearImGui.Unity). Its local validation is packaging structure, GUID
uniqueness, provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge
consistency with the landed adapters. Unity-side verification (compile, overlay smoke run,
consumer install, native `cimgui` resolution, the optional ClrMD path) is a pending owner
action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
would expose duplicate public types (none is authored in this phase).