# Profiling.Unity.Visualization — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Dear ImGui profiling visualization
(`ProfilingV2.Unity.Visualization`) into a Git-installable UPM **source** package, in the
standard module layout:

```text
modules/Profiling.Unity.Visualization/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.profiling.unity.visualization/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + 3 ported sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

**Prerequisites:** this module lands on top of the landed `DearImGui.Unity` UPM adapter
(`com.hereticalsolutions.dearimgui.unity.coreclr` — `IImGuiDrawable`,
`AImGuiScreenspaceOverlayGPURenderer`, `ImGuiCustomController` over the NuGet
`HereticalSolutions.DearImGui` + exact-pinned `ImGui.NET` `1.91.6.1` closure), the landed
`Logging.Unity` adapter (`LoggerFactoryUnity`), and the landed Profiling stack
(`HereticalSolutions.Profiling.Interfaces` contracts incl. the `HereticalSolutions.Profiling.Memory`
memory surface; the `HereticalSolutions.Profiling` core is the session-creating runtime
companion). The source family consumes **no Tracy types** — the Tracy backend is not a
dependency of this package despite the source project's profiling ecosystem around it
(verified at the pin: zero Tracy references in the three runtime bodies).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The Dear ImGui core and the third-party closure are NOT vendored and NOT NuGet dependencies of
this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then the UPM adapters, then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1` — `IProfilerSession`,
  `IMemoryProfiler`, snapshot/statistics DTOs
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the engine-independent Dear ImGui core;
  brings the exact-pinned `ImGui.NET` `1.91.6.1` (native `cimgui`)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`

and the UPM adapters

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — declared co-install
  dependency (the overlay host derives from the landed base renderer)
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — declared co-install
  dependency (the overlay host builds its debug logger with `LoggerFactoryUnity`)

Both UPM adapters are declared in this package's `dependencies` per the landed DearImGui.Unity /
MemoryProfiling.Unity co-install pattern; the consumer supplies them by Git URL or embed (UPM
resolves version dependencies only from a registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names: `HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `HereticalSolutions.Profiling.Interfaces.dll`,
`ImGuiNET.dll`) resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No NuGetForUnity
TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Scope: runtime overlay landed, editor window blocked

The family's three runtime sources (`DearImGui/`) land as the package `Runtime/`. The family's
editor source (`Editor/ProfilingWindow.cs`, the `Tools/Heretical Solutions/V2/Profiling` window)
is **blocked and excluded** — it consumes two types that are not part of the product:

1. `ProfilingBootstrap` (`HereticalSolutions.Profiling.V2.Unity`) — gated in the landed
   `Profiling.Unity` module on the unlanded `ProfilingV2.DeepProfiling` family plus the factory
   composition rewire (`docs/migration/modules/profilingv2-unity.md`; the window references
   `ProfilingBootstrap.PlayerLoop` and `ProfilingBootstrap.Session`).
2. The concrete `MemoryProfiler` (`HereticalSolutions.Profiling.V2.Memory`, source family
   `ProfilingV2.Memory/`) — not landed; it remains a separate future candidate per the
   `docs/migration/modules/memoryprofiling-imgui.md` record. The window's `new MemoryProfiler()`
   cannot compile against the landed `IMemoryProfiler` contract alone.

Everything else the window consumes (TracyNative/TracyCapabilities, the DotnetCounters/DotnetTrace
launchers, `IMemoryProfiler.CompareSnapshots`/`MemorySnapshotDiff`, `MarkerSnapshot.LastFrame*`)
is landed; the block is exactly those two references. Per the worker rules the window was
recorded, not fabricated or stubbed. The editor asmdef is excluded with it.

## Provenance

- Source: `Assets/Scripts/Framework/ProfilingV2.Unity.Visualization/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The three ported `.cs` files carry the
  D-015 namespace strip (`HereticalSolutions.Profiling.V2.Unity.Visualization` ->
  `HereticalSolutions.Profiling.Unity.Visualization`; the `HereticalSolutions.Profiling.V2.Memory`
  using in `MemoryProfilingContent.cs` -> `HereticalSolutions.Profiling.Memory`); every other
  byte is identical (diff-verified per file). The imported `.cs.meta` sidecars keep their pinned
  Unity-generated GUIDs (`556e0df35ee9c9a009507a43fa438fac`, `be182a27ce2572c9db946a09a4a40fb9`,
  `60d2b3dff70bd2b5681f469fa765fd0e`) byte-identically; authored files use deterministic
  path-based GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all
  GUIDs were verified unique across the product.
- The source family carried no runtime asmdef (the `DearImGui/` scripts compiled into the parent
  `Assets/Scripts/Framework/Framework.asmdef` umbrella named `Core`); the runtime CoreCLR asmdef
  `Heretical.Profiling.Unity.Visualization.asmdef` is authored fresh per the D-095 convention,
  declare-what-you-use: UPM references `Heretical.DearImGui.Unity.CoreCLR` +
  `Heretical.Logging.Unity.CoreCLR`, project-provided `HereticalSolutions.DearImGui.dll`,
  `HereticalSolutions.Logging.Interfaces.dll`, `HereticalSolutions.Profiling.Interfaces.dll`,
  `ImGuiNET.dll`. No test asmdef: the source family has no tests at the pin. Recorded in
  `migration.json`.
- Excluded: the Framework-level folder sidecar, the `DearImGui.meta`/`Editor.meta` folder
  sidecars, and the blocked `Editor/ProfilingWindow.cs` (+ `.meta`) and
  `Editor/ProfilingV2.Unity.Editor.asmdef` (+ `.meta`). See
  `docs/migration/modules/profilingv2-unity-visualization.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like MemoryProfiling.Unity/DearImGui.Unity/Profiling.Unity). Its
local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed adapters.
Unity-side verification (compile in a Unity 7000.0 CoreCLR project with the project-level
packages + ReferencePath bridge, consumer install, overlay smoke run with a live session and a
memory profiler) is a pending owner action — no Unity verification is claimed here.
Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they would expose
duplicate public types (none is authored in this phase).