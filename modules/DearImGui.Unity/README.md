# DearImGui.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Dear ImGui integration (`DearImGui.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/DearImGui.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.dearimgui.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + 26 ported sources + 2 shaders (retained GUIDs)
        ├── Editor/                # editor asmdef + 8 editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

**Prerequisite:** this adapter is the Dear ImGui foundation for six later ImGui-dependent UPM
candidates (Asset pipelineV2.Unity, DIV2.Unity, MSDFV2.Unity.ImGui,
ProfilingV2.Unity.Visualization, VideoPlayerV2.Unity.ImGui, VideoPlayerV2.Unity.ImGui.Editor);
it lands first in the batch-10 UPM campaign (owner assignment 2026-12-18).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent Dear ImGui + SDL2 core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the `ImGuiCustomController` /
  `ImGuiSDLRenderer` / `ImGuiSDLRenderingContext` core; brings the pinned third-party closure:
  `ImGui.NET` `1.91.6.1` (native `cimgui`), `Silk.NET.SDL` `2.23.0` (transitively
  `Silk.NET.Core`/`Silk.NET.Maths` and `Ultz.Native.SDL` `2.32.10` native SDL2 binaries)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`

The one UPM-to-UPM dependency — `com.hereticalsolutions.logging.unity.coreclr`
`0.1.0-alpha.1`, for the `LoggerFactoryUnity` debug logger the hosts build — is declared
in `package.json` per the landed Physics.Jolt.Unity co-install pattern; the consumer
supplies it by Git URL or embed (UPM resolves version dependencies only from a registry or an
embedded package).

The asmdef `precompiledReferences` (bare `.dll` names: `HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `ImGuiNET.dll`, `Silk.NET.SDL.dll`) resolve against
the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No NuGetForUnity
TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/DearImGui.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 33 of the 34 `.cs` files land
  **byte-identical** — no namespace strip (no generation suffixes in the family), no doc
  rewrites (the `///` docs are consumer-facing), no behavior changes. The one transform: the
  `#region Documentation` menu items of `ImGuiRuntimeMenuItems.cs` are removed (they open
  source-monolith internal docs at `Assets/...` paths that cannot exist in a UPM package).
  Imported `.cs.meta` files, the two shader + sidecars, and the 16 retained folder sidecars
  keep their pinned Unity-generated GUIDs; authored files use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product.
- The source `DearImGUI.Unity.Editor.asmdef` is excluded and the Runtime/Editor CoreCLR asmdefs
  are authored fresh (the source folder had no Runtime asmdef — its runtime code compiled into
  `Assembly-CSharp`; the source Editor asmdef's references name a source-project assembly GUID
  and a source-project assembly name). Recorded in `migration.json`.
- Excluded: 13 internal `.md` dev docs (+ sidecars), the orphaned `Editor/Examples.meta` and
  `Runtime/Examples/FullscreenDemo.meta` sidecars (no matching folders at the pin), the
  Framework-level `DearImGui.Unity.meta`, and the flattened root `Utilities.meta`. See
  `docs/migration/modules/dearimgui-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, host smoke runs, editor windows/menu, consumer
install, native `cimgui`/SDL2 resolution) is a pending owner action. Do not install a legacy
Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none
is authored in this phase).