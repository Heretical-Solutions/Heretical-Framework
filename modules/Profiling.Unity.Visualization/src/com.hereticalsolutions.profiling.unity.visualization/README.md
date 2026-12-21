# com.hereticalsolutions.profiling.unity.visualization

Unity 7 CoreCLR Dear ImGui visualization for the Heretical Framework Profiling stack.

- Ported from `Assets/Scripts/Framework/ProfilingV2.Unity.Visualization/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. The three `.cs` files carry the D-015 namespace
  strip (`HereticalSolutions.Profiling.V2.Unity.Visualization` ->
  `HereticalSolutions.Profiling.Unity.Visualization`, and the `HereticalSolutions.Profiling.V2.Memory`
  using -> `HereticalSolutions.Profiling.Memory`); logic is byte-identical otherwise, with no
  behavior changes (recorded in the module `migration.json`).
- Runtime assembly: `Heretical.Profiling.Unity.Visualization`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Profiling.Unity.Visualization/src/com.hereticalsolutions.profiling.unity.visualization`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Contents

- `ProfilingOverlayRenderer` — the screenspace-overlay GPU host
  (`AImGuiScreenspaceOverlayGPURenderer` subclass): toggle key (serialized, default `F1`),
  show-on-start (default off), serialized window width and height ratio (the window is anchored
  at a fixed offset from the top-right corner; its position is not serialized), and an
  `Initialize` seam that takes the live `IProfilerSession` and the `IMemoryProfiler`. Both
  arguments are required — each content view's constructor throws `ArgumentNullException` on
  null. There is no Play-mode or session gating: the overlay is visible at start only when
  show-on-start is enabled, and otherwise appears when the toggle key is pressed.
- `ProfilingContent` — the CPU-marker ImGui drawable: registered-backend status row, a
  two-second frame-time graph, and a sortable marker table of current-frame columns (name,
  category, elapsed ms, calls, average ms, GC allocation) with an optional exact-match
  (case-insensitive) category filter, a configurable slow-marker time threshold (default 5 ms)
  that tints rows over it, GC allocation tinted whenever the current frame allocated any bytes
  (not a configurable threshold), and a session-reset action.
- `MemoryProfilingContent` — the memory ImGui drawable over the
  `HereticalSolutions.Profiling.Interfaces` memory surface: allocated/reserved/mono-heap stats
  and GC generation counters, two-second history graphs, a sortable per-type heap table
  (requires the CLRMD-enabled memory profiler for type statistics), and heap-snapshot capture
  with a list of the captured snapshots (no snapshot selection or diffing).

## Usage

Add `ProfilingOverlayRenderer` to a scene GameObject and call
`Initialize(session, memoryProfiler)` once the profiling session is ready. **Both arguments are
required (non-null):** `Initialize` constructs both content views, and each constructor throws
`ArgumentNullException` on a null argument — passing null for the memory profiler crashes at
`Initialize` rather than disabling the Memory tab. The renderer creates its own ImGui content;
consumers do not build the drawables by hand.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1` — `IProfilerSession`,
  `IMemoryProfiler`, and the snapshot/statistics DTOs this package draws.
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — `ImGuiCustomController` and friends; it
  brings the exact-pinned third-party closure `ImGui.NET` `1.91.6.1` (native `cimgui` built
  from Dear ImGui 1.91.6).
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`.

and installs the UPM runtime adapters, which this package declares in its `dependencies`
(UPM resolves version dependencies only from a UPM registry or an embedded package, so the
consumer supplies them by Git URL or embeds them alongside this package):

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — `IImGuiDrawable`,
  `AImGuiScreenspaceOverlayGPURenderer`, and the command-buffer renderer base the overlay host
  derives from.
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — `LoggerFactoryUnity`, which
  the overlay host builds its debug logger with.

The `HereticalSolutions.Profiling` core package is the **runtime companion** that creates the
session the overlay consumes (for example through `ProfilerSessionFactory`); it is not a compile
reference of this assembly, so it is not declared here.

The asmdef `precompiledReferences` (bare `.dll` names: `HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `HereticalSolutions.Profiling.Interfaces.dll`,
`ImGuiNET.dll`) resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No NuGetForUnity
TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Editor window

This package ships the runtime overlay only. The source family's editor profiler window
(`Editor/ProfilingWindow.cs`) is deferred: it consumes the session bootstrap
(`ProfilingBootstrap`, gated on the unlanded deep-profiling family) and the concrete
`MemoryProfiler` implementation (a separate unlanded family), neither of which is part of the
product yet. The exact constraint is recorded in the module README and
`docs/migration/modules/profilingv2-unity-visualization.md`.

## Provenance

- The three imported `.cs` files keep their pinned Unity-generated GUIDs
  (`556e0df35ee9c9a009507a43fa438fac`, `be182a27ce2572c9db946a09a4a40fb9`,
  `60d2b3dff70bd2b5681f469fa765fd0e`); the source `.cs.meta` sidecars are retained
  byte-identically. Authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs are unique across the product.
- The source family carried no runtime asmdef (the `DearImGui/` scripts compiled into the
  parent `Core` umbrella); the runtime CoreCLR asmdef `Heretical.Profiling.Unity.Visualization`
  is authored fresh per the D-095 convention.

## Build/test boundary

This is a UPM **source** package: no dotnet project, no NuGet package, and no CI verification
step ship with it. Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and Option-C bridge consistency with the landed
adapters. Unity-side verification (compile in a Unity 7000.0 CoreCLR project with the
project-level packages plus the ReferencePath bridge, consumer install, overlay smoke run) is
a pending owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR
profile — they would expose duplicate public types (none is authored in this phase).