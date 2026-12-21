# MusicPlayer.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `Music player.Unity` Winamp-style Dear ImGui music-player UI into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/MusicPlayer.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.musicplayer.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta           # pinned folder GUID retained
        ├── Runtime/               # authored asmdef + the ported runtime sources (pinned GUIDs)
        │   ├── Heretical.MusicPlayer.Unity.ImGui.CoreCLR.asmdef
        │   ├── WinampStyleMusicPlayerContent.cs
        │   ├── MusicPlayerOverlayRenderer.cs
        │   ├── MusicPlayerOverlayGPURenderer.cs
        │   ├── MusicPlayerWorldspaceRenderer.cs
        │   └── MusicPlayerWorldspaceGPURenderer.cs
        ├── Editor.meta            # pinned folder GUID retained
        └── Editor/                # authored asmdef + the ported editor sources (pinned GUIDs)
            ├── Heretical.MusicPlayer.Unity.ImGui.Editor.CoreCLR.asmdef
            ├── MusicPlayerEditorWindow.cs
            ├── MusicPlayerWindow.cs
            └── MusicPlayerMenuItems.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent music player is NOT vendored and NOT a NuGet-backed UPM
dependency. The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.MusicPlayer` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging` `0.1.0-alpha.1` (editor hosts)
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` (brings the `ImGui.NET` `1.91.6.1`
  closure through its dependency graph)

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui adapter; the
`AImGui*` renderer bases, `AImGuiSDLEditorWindow`, `IImGuiWindowDrawable`) and
`com.hereticalsolutions.logging.unity.coreclr` (the Logging Unity adapter;
`LoggerFactoryUnity`, the Unity debug-log sink) — because both asmdefs reference their
assemblies. The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

`AudioPlayerOpenALSoft` requires a host-provided OpenAL native (system OpenAL Soft or
equivalent); no native binary ships in this package or its closure.

## Provenance

- Source: `Assets/Scripts/Framework/Music player.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The five Runtime `.cs` files
  land byte-identical; the three Editor `.cs` files land transformed (menu-path strips —
  generation-suffix and abolished-`Core`-umbrella segments; a dead
  `RepositoryFactory` seam removal forced by the merged factory's `(ILoggerResolver)`
  constructor; one stale-doc menu-pointer repair); all ten retained `.meta` files
  (eight `.cs.meta` + the two folder sidecars) keep their pinned Unity-generated GUIDs
  byte-identically. Authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product. See
  `docs/migration/modules/musicplayer-unity-imgui.md`.
- The source folder carried **no Runtime asmdef** — its Runtime `.cs` compiled into the
  legacy `Framework.asmdef` (`Core`) monolith. The Runtime CoreCLR asmdef
  `Heretical.MusicPlayer.Unity.ImGui.CoreCLR` is authored fresh (D-095 convention); the
  source Editor asmdef `Musicplayer.Unity.Editor` is excluded (its GUID references name
  the Core umbrella — dropped, no Core-only type consumed — and the source DearImGui
  editor asmdef, resolved to `Heretical.DearImGui.Unity.Editor.CoreCLR`); the excluded
  asmdefs' GUIDs are never reused.
- `Music player` (the engine-independent core) landed as `modules/MusicPlayer` and is
  consumed here as a project-level NuGet package; the `DearImGui.Unity` and
  `Logging.Unity` adapters landed as `modules/DearImGui.Unity` / `modules/Logging.Unity`
  and are consumed as co-install UPM dependencies.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, Winamp UI smoke test, consumer install) is
a pending owner action. Do not install a legacy Mono `.unity` profile alongside this
CoreCLR profile — they expose duplicate public types (none is authored in this phase).