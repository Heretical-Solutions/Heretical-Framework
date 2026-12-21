# ScreenRecording.UI — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Dear ImGui recording overlay of the ScreenRecording Unity family into a
Git-installable UPM **source** package — the optional ImGui UI satellite over the landed
`modules/ScreenRecording` stack (canonical family name `ScreenRecording.UI` per
`docs/migration/family-inventory.md` §B.4; source folder `ScreenRecordingV2.UI` at
source pin `e095e8099479b0028f83e968934f43380af4cd0d`):

```text
modules/ScreenRecording.UI/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.screenrecording.ui.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the ported overlay + worldspace renderer
            ├── ScreenRecorderContent.cs
            ├── ScreenRecorderWorldspaceRenderer.cs
            └── Heretical.ScreenRecording.UI.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic ScreenRecording contracts are NOT vendored and NOT a NuGet-backed UPM
dependency. The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (genuinely consumed — the
  overlay's optional `ILogger`)
- `ImGui.NET` (via the `HereticalSolutions.DearImGui` closure the co-install adapter
  brings in)

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.screenrecording.unity.coreclr` (the composition-root behaviour
assembly the overlay drives) and `com.hereticalsolutions.dearimgui.unity.coreclr` (the
Dear ImGui drawable / worldspace-renderer hosts) — because the asmdef references both
assemblies. The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

The concrete core `HereticalSolutions.ScreenRecording.dll` is deliberately NOT
referenced by this satellite: a body-level census proves the UI news no concrete core
type (it consumes the behaviour + the Interfaces contracts only — D-005 minimal closure,
mirroring the Particles.UI satellite). The core remains a project-level requirement of
the behaviour adapter, which this satellite references.

Recording itself is the co-install `screenrecording.unity.coreclr` composition root's
concern: its capture/audio sub-adapters and an encoder backend (FFmpeg or Raw) are
consumer-level co-installs documented in that package's README, not declared UPM
dependencies of this module.

## Provenance

- Source: `Assets/Scripts/Framework/ScreenRecordingV2.UI/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Both `.cs` files carry the
  D-015 namespace strip (`HereticalSolutions.ScreenRecording.V2.UI` →
  `HereticalSolutions.ScreenRecording.UI`) and one D-049 doc-line rewrite; everything
  else is byte-identical to the pin, and their `.cs.meta` files retain the pinned
  Unity-generated GUIDs byte-identically. Authored files use deterministic path-based
  GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs
  were verified unique across the product. See
  `docs/migration/modules/screenrecording-ui.md`.
- The source `ScreenRecordingV2.UI.asmdef` is excluded (its references name the source
  project's assemblies and the legacy `Core` umbrella, and it omits any DearImGui
  assembly although the bodies consume it — the source project compiled the DearImGui
  runtime without a runtime asmdef at the pin). The CoreCLR asmdef is authored fresh.
  Its GUID is never reused — the same exclusion the sibling adapters record.
- The `Assets/Scripts/Framework/ScreenRecordingV2.UI.meta` family-root folder sidecar is
  excluded (the module folder carries its own identity).
- The remaining ScreenRecording source families land elsewhere: `ScreenRecording/` +
  `ScreenRecording.Interfaces/` are the merged engine-free NuGet modules;
  `ScreenRecording.Capture.Unity/` + `ScreenRecording.Audio.Unity/` are the merged
  capture/audio sub-adapters; `ScreenRecording.Encoder.FFmpeg/` +
  `ScreenRecording.Encoder.Raw/` are the merged encoder backends;
  `ScreenRecording.Unity/` is the merged composition-root behaviour adapter
  (`ScreenRecorderBehaviour`, this satellite's co-install sibling); `ScreenRecording.Editor/`
  is the merged editor module.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, a runtime ImGui host smoke test of the
overlay, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types
(none is authored in this phase).