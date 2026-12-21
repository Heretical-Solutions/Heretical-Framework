# com.hereticalsolutions.memoryprofiling.unity.imgui

Unity 7 CoreCLR Dear ImGui memory-profiling UI for the Heretical Framework.

- Ported from `Assets/Scripts/Framework/MemoryProfiling/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (both `.cs` files land **byte-identical** — no
  namespace strip, the family carries no generation suffixes, no doc rewrites, no behavior
  changes).
- Runtime assembly: `Heretical.MemoryProfiling.Unity.ImGui`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/MemoryProfiling.Unity/src/com.hereticalsolutions.memoryprofiling.unity.imgui`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the engine-independent Dear ImGui core
  (`ImGuiCustomController` and friends); it brings the exact-pinned third-party closure
  `ImGui.NET` `1.91.6.1` (native `cimgui` built from Dear ImGui 1.91.6).
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`.

and installs the UPM runtime adapters, which this package declares in its `dependencies`
(UPM resolves version dependencies only from a UPM registry or an embedded package, so the
consumer supplies them by Git URL or embeds them alongside this package):

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — provides `IImGuiDrawable`
  (implemented by `MemoryProfilingContent`) and `AImGuiScreenspaceOverlayGPURenderer` (the base
  class of `MemoryProfilingRenderer`), plus the `ImGuiCustomController` host the base class
  builds.
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — provides `LoggerFactoryUnity`,
  which the base class uses to build its debug logger at runtime (transitive via
  DearImGui.Unity; declared directly here so the co-install is explicit, per the owner's
  batch-10 re-run directive and the DearImGui.Unity / Physics.Jolt.Unity co-install precedent).

The asmdef references the framework/third-party DLLs by bare name through
`precompiledReferences` (`HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `ImGuiNET.dll`); they resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference — `UnityEngine.Profiling.Profiler`
(the Content's stats source) is an engine API.

## Optional: ClrMD heap inspection (`CLRMD_ENABLED`)

This package lands **without requiring Microsoft.Diagnostics.Runtime (ClrMD)**: the source
compiles clean without it — the `#if CLRMD_ENABLED` snapshot/type-statistics paths degrade to
compiling fallback UI and warning-log branches. To enable heap inspection, the consuming project
installs the ClrMD NuGet package at the project level, defines `CLRMD_ENABLED`, and resolves the
bare `Microsoft.Diagnostics.Runtime.dll` precompiled reference through the bridge. The version
election (the source's own `module.dependencies.json` declares `3.1.512801`; the third-party
ledger observed `4.0.726401`) and the license/target-support verification are pending owner
decisions (`docs/migration/third-party-ledger.md`).

## Contents

- `Runtime/MemoryProfilingContent.cs` — the `IImGuiDrawable` implementation: the Overview tab
  (live `UnityEngine.Profiling.Profiler` total-allocated / total-reserved / Mono-used polling,
  GC generation counters, and the 2-second allocated/reserved/mono-used graphs), the Types tab
  (the sortable CLRMD type breakdown when enabled, a fallback message otherwise), and the
  Snapshots tab (capture and manage CLRMD heap snapshots when enabled, a fallback message
  otherwise).
- `Runtime/MemoryProfilingRenderer.cs` — the `AImGuiScreenspaceOverlayGPURenderer` host: the
  screenspace overlay window (right half of the screen), the configurable toggle key (default
  F2), the optional show-on-start, the `[RuntimeInitializeOnLoadMethod]` auto-spawn of the
  `[Memory Profiling Overlay]` GameObject (enabled by default — the source `#define`s
  `MEMORY_PROFILER_USE_DEAR_IMGUI_PROFILING_OVERLAY` at the top of the file, carried verbatim),
  and the startup warning when ClrMD is not compiled in.

## Tests

The source folder carries no tests; none are authored. Unity-side verification (compile, overlay
smoke run, consumer install, native `cimgui` resolution, the optional ClrMD path) is a pending
owner action. If Unity tests are added later, they compile only when the consuming project lists
the package under `"testables"` in `Packages/manifest.json`
(`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.