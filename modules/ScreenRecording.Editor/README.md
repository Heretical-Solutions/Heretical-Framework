# ScreenRecording.Editor — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `ScreenRecordingV2.Editor` screen-recording editor tooling into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/ScreenRecording.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.screenrecording.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor.meta
        └── Editor/                # asmdef + the 3 ported editor sources (retained GUIDs)
            └── Heretical.ScreenRecording.Editor.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The editor bodies are engine-independent except for the Unity editor APIs they call; the
FFmpeg bootstrap/validation core is consumed as a project-level NuGet package:

- `HereticalSolutions.ScreenRecording.Encoder.FFmpeg` `0.1.0-alpha.1`
- `Newtonsoft.Json` `13.0.3` (the source menu's manifest deserializer; existing product pin,
  MIT — `licenses/Newtonsoft.Json-13.0.3-LICENSE.txt`)

UPM co-install at the consumer level: `com.hereticalsolutions.screenrecording.unity.coreclr`
(the inspector's `ScreenRecorderBehaviour` target lives there; referenced as an asmdef
reference, not declared as a UPM dependency).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). `HereticalSolutions.ScreenRecording.Interfaces`
and `HereticalSolutions.ScreenRecording` are **not** referenced (declare-what-you-use, D-005 —
zero body uses verified, unlike the source asmdef which listed them). No vendored DLLs
(owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/ScreenRecordingV2.Editor/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The three `.cs` files land with the
  D-015 generation strip (namespace `HereticalSolutions.ScreenRecording.V2.Editor` →
  `HereticalSolutions.ScreenRecording.Editor`; menu paths
  `Tools/Heretical Solutions/V2/Screen Recording/...` →
  `Tools/Heretical Solutions/Screen Recording/...`) and the D-049 doc/menu-path alignment
  (the bootstrapper menu's class doc and the environment failure message now name the real
  landed menu path). The manifest asset path moves from the source monolith's
  `Assets/Scripts/Framework/FFmpeg/ffmpeg-manifest.json` to the product-neutral
  `Assets/Plugins/FFmpeg/ffmpeg-manifest.json` (alongside the attachable binaries; the
  canonical copy lives in `modules/ScreenRecording.Encoder.FFmpeg/content/`). The three
  `.cs.meta` files retain their pinned Unity-generated GUIDs byte-identically. Authored metas
  use the deterministic path-based GUID scheme
  (`sha256("HereticalSolutions.UPM:<upm-name>:<package-relative-path>")[:32]`,
  `eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
  See `docs/migration/modules/screenrecording-editor.md`.
- The source `ScreenRecordingV2.Editor.asmdef` is excluded (its references name the source
  project's assemblies; the CoreCLR asmdef is authored fresh against the landed assembly
  names).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the sibling editor adapters). Its local validation
is packaging structure, GUID uniqueness, provenance hashes (`eng/import-module.py --verify`),
and the Option-C bridge consistency. Unity-side verification (compile, menu/install smoke,
PluginImporter behavior) is a pending owner action.
