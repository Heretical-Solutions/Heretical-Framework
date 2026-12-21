# Audio.ControlBoard.Unity.ImGui — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Dear ImGui debug renderer of the `Audio.ControlBoard.Unity` adapter into a
Git-installable UPM **source** package — the optional ImGui satellite of the audio
ControlBoard Unity family (owner decision 2026-12-19: split the debug renderer out of
the core adapter so the core stays ImGui-free; mirrors the landed `MSDF.Unity` vs
`MSDF.Unity.ImGui` split):

```text
modules/Audio.ControlBoard.Unity.ImGui/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.audio.controlboard.unity.imgui/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the ported renderer (pinned GUID)
            ├── ControlBoardDebugRenderer.cs
            └── Heretical.Audio.ControlBoard.Unity.ImGui.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic audio family is NOT vendored and NOT a NuGet-backed UPM dependency. The
consuming project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.ControlBoard.Interfaces` `0.1.0-alpha.1`
- `ImGui.NET` (via the `HereticalSolutions.DearImGui` closure the co-install adapter
  brings in)

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.audio.controlboard.unity.coreclr` (the core adapter;
`AudioBootstrap`, the board the renderer reads) and
`com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui adapter;
`IImGuiWindowDrawable`/`EImGuiRenderMode`, the render hosts) — because the asmdef
references both assemblies. The asmdef `precompiledReferences` (bare `.dll` names)
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Audio.ControlBoard.Unity/ControlBoardDebugRenderer.cs`
  at pin `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The single `.cs` file
  lands **byte-identical** (its namespace `HereticalSolutions.Audio.Unity` carries no
  generation token; `AudioBootstrap` resolves cross-assembly through the co-install core
  adapter's assembly reference), and its `.cs.meta` retains the pinned Unity-generated
  GUID byte-identically. Authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product. See
  `docs/migration/modules/audio-controlboard-unity-imgui.md`.
- The source `Audio.ControlBoard.Unity.asmdef` is excluded (its references name the
  source project's assemblies, including the legacy `Core` umbrella which is dropped;
  the CoreCLR asmdef is authored fresh). Its GUID is never reused — the same exclusion
  the core adapter module records.
- The remaining thirteen `Audio.ControlBoard.Unity` files land in the core adapter
  `modules/Audio.ControlBoard.Unity/` (this satellite's sibling, installed together).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), an external compile-level check, and the Option-C
bridge consistency with the landed adapters. Unity-side verification (compile, a runtime
ImGui host smoke test, consumer install) is a pending owner action. Do not install a
legacy Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate
public types (none is authored in this phase).