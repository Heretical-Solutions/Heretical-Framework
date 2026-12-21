# Audio.ControlBoard.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `Audio.ControlBoard.Unity` audio ControlBoard adapter into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Audio.ControlBoard.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.audio.controlboard.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        ├── Runtime/               # asmdef + the ported core sources (pinned GUIDs)
        │   ├── AudioBootstrap.cs, AudioClipConverter.cs, Vector3Extensions.cs
        │   ├── Assets/            # the four ScriptableObject assets (pinned folder GUID)
        │   └── Components/        # the two MonoBehaviours (pinned folder GUID)
        ├── Editor.meta            # pinned folder GUID retained
        └── Editor/                # asmdef + the four editor windows (pinned GUIDs)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload. The Dear ImGui debug renderer is **not** here: it lands as the optional
satellite `modules/Audio.ControlBoard.Unity.ImGui/`
(`com.hereticalsolutions.audio.controlboard.unity.imgui`) per owner decision 2026-12-19,
keeping this core adapter ImGui-free (the landed `MSDF.Unity` vs `MSDF.Unity.ImGui`
split pattern).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic audio family is NOT vendored and NOT a NuGet-backed UPM dependency. The
consuming project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.ControlBoard.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.ControlBoard` `0.1.0-alpha.1`
- the seven `HereticalSolutions.Audio.Drivers.*` `0.1.0-alpha.1` packages
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (carried by the Audio.Core
  closure; the source asmdef declared it)

This package declares **no** UPM dependencies. The asmdef `precompiledReferences` (bare
`.dll` names) resolve against the project-provided DLLs via the generated ReferencePath
bridge (`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Audio.ControlBoard.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Thirteen of the fourteen
  pinned `.cs` files land here; nine are byte-identical, and the four editor windows
  carry the D-015/D-049 menu-path strip (all recorded in `migration.json`). The
  `.cs.meta` files and the three folder sidecars (`Assets.meta`, `Components.meta`,
  `Editor.meta`) retain their pinned Unity-generated GUIDs byte-identically. Authored
  files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
  See `docs/migration/modules/audio-controlboard-unity.md`.
- The source `Audio.ControlBoard.Unity.asmdef` and
  `Editor/Audio.ControlBoard.Unity.Editor.asmdef` are excluded (their references name the
  source project's assemblies, including the legacy `Core` umbrella which is dropped —
  no landed body resolves to it; the CoreCLR asmdefs are authored fresh). The excluded
  asmdefs' GUIDs are never reused.
- `ControlBoardDebugRenderer.cs` (+ `.meta`) is excluded from this package and lands in
  `modules/Audio.ControlBoard.Unity.ImGui/` (its pinned GUID is retained there).
- The engine-free Audio family (`Audio.Abstractions`, `Audio.Core`,
  `Audio.ControlBoard.Abstractions`, `Audio.ControlBoard`, the seven `Audio.Drivers.*`
  folders at the pin) landed as the `modules/Audio.*` NuGet modules and is consumed here
  as project-level NuGet packages; `Audio.ControlBoard.Tests/`, `Audio.Tests/`, and
  `Audio.NuGetSetup/` are separate candidates.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), an external compile-level check, and the Option-C
bridge consistency with the landed adapters. Unity-side verification (compile, the four
editor windows' smoke tests, consumer install) is a pending owner action. Do not install
a legacy Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate
public types (none is authored in this phase).