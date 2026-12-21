# com.hereticalsolutions.audio.controlboard.unity.imgui

Unity 7 CoreCLR profile adapter for the Heretical Framework audio ControlBoard stack —
the optional Dear ImGui satellite of the audio ControlBoard Unity family (owner decision
2026-12-19: the debug renderer splits out of the core adapter so the core stays
ImGui-free; this mirrors the landed `MSDF.Unity` vs `MSDF.Unity.ImGui` split).

- Ported from `Assets/Scripts/Framework/Audio.ControlBoard.Unity/ControlBoardDebugRenderer.cs`
  at source pin `e095e8099479b0028f83e968934f43380af4cd0d`; the single source lands
  **byte-identical** (the source namespace `HereticalSolutions.Audio.Unity` carries no
  generation token), and its `.meta` retains the pinned Unity-generated GUID. See
  `docs/migration/modules/audio-controlboard-unity-imgui.md`.
- Runtime assembly: `Heretical.Audio.ControlBoard.Unity.ImGui.CoreCLR`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definition's `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `IAudioDriver`
  (driver stats via `board.Engine.ActiveDriver`).
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1` (`net10.0`) — `AudioEngine` (the
  engine the board exposes).
- `HereticalSolutions.Audio.ControlBoard.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  `IControlBoard`, `IBus` (the live bus tree, RTPCs, volumes the renderer draws).
- `ImGui.NET` — the Dear ImGui binding; arrives through the `HereticalSolutions.DearImGui`
  `0.1.0-alpha.1` dependency closure (exact pin `1.91.6.1`), which the co-install adapter
  below brings in.

Declared co-install UPM dependencies (the asmdef references their assemblies):

- `com.hereticalsolutions.audio.controlboard.unity.coreclr` `0.1.0-alpha.1` — the core
  adapter (`AudioBootstrap`, the board and driver state the renderer reads).
- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter (`IImGuiWindowDrawable`, `EImGuiRenderMode`, the render hosts).

Runtime `precompiledReferences`: `HereticalSolutions.Audio.Interfaces.dll`,
`HereticalSolutions.Audio.Core.dll`,
`HereticalSolutions.Audio.ControlBoard.Interfaces.dll`, `ImGuiNET.dll`,
`Silk.NET.SDL.dll`. The bare `ImGuiNET.dll` name follows the landed DearImGui sibling's
spelling (the ImGui.NET package file is `ImGui.NET.dll`; the ReferencePath bridge matches
case/punctuation-insensitively). `Silk.NET.SDL.dll` is declared per the assignment
alongside `ImGuiNET.dll` (the DearImGui sibling's project-provided pair); the renderer
body binds no SDL type directly. After the project-level restore, run the consuming
project's `eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries.

## Scope

The adapter ports the one `Audio.ControlBoard.Unity` ImGui file:

- `ControlBoardDebugRenderer` — engine-free Dear ImGui debug renderer (POCO over
  `IControlBoard`, hosted via any `IImGuiWindowDrawable` host): active-driver stats and
  voice count, frame rate, the live bus tree with volume sliders and mute/solo toggles,
  and live RTPC sliders writing back through the board. Reads
  `AudioBootstrap.Instance` (same namespace, cross-assembly through the co-install core
  adapter's assembly reference).

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests for this file.

## License

MIT. See `LICENSE.md`.