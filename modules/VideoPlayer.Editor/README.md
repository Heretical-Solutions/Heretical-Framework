# VideoPlayer.Editor — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `VideoPlayerV2.Editor` LibVLC editor tooling into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/VideoPlayer.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
├── content/
│   └── libvlc-manifest.json       # canonical manifest copy (consumers copy it into the project)
└── src/
    └── com.hereticalsolutions.videoplayer.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor.meta
        └── Editor/                # asmdef + the 4 ported editor sources (retained GUIDs)
            └── Heretical.VideoPlayer.Editor.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The editor bodies are engine-independent except for the Unity editor APIs they call. The only
third-party payload the assembly consumes is the source menu's manifest deserializer:

- `Newtonsoft.Json` `13.0.3` (existing product pin, MIT — `licenses/Newtonsoft.Json-13.0.3-LICENSE.txt`)

The engine-independent `HereticalSolutions.VideoPlayer` / `.VideoPlayer.Interfaces` NuGet
packages and the `com.hereticalsolutions.videoplayer.unity.coreclr` runtime UPM adapter are
**consumer-level co-installs, not compile-time dependencies of this editor assembly**: the four
ported bodies reference no first-party types (declare-what-you-use, D-005 — the source asmdef
listed the dropped `Core` umbrella and `Heretical.Logging.Interfaces`, but zero body uses were
verified). The runtime adapter's `UnityVideoPlayerFactory.UnityLibraryPaths` probes
`Assets/Plugins/libvlc/<rid>` — exactly where this tooling installs the native libvlc binaries.

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided DLL
via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No vendored DLLs, no natives carried (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/VideoPlayerV2.Editor/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The four `.cs` files land with the
  D-015 generation strip (namespace `HereticalSolutions.VideoPlayer.V2.Editor` →
  `HereticalSolutions.VideoPlayer.Editor`; menu path
  `Tools/Heretical Solutions/V2/Video Player/LibVLC/` →
  `Tools/Heretical Solutions/Video Player/LibVLC/`; the temp-cache token `vpv2_libvlc` →
  `videoplayer_libvlc`) and the D-049 doc/menu-path alignment (the bootstrapper menu's class
  doc now names the real landed menu root). The manifest asset path moves from the source
  monolith's `Assets/Scripts/Framework/VideoPlayerV2/libvlc-manifest.json` to the
  product-neutral `Assets/Plugins/libvlc/libvlc-manifest.json` (alongside the installed
  binaries; the canonical copy lives in `modules/VideoPlayer.Editor/content/`). The manifest's
  prose note drops the `VideoPlayerV2` token; every pinned datum (package ids, versions,
  ridPaths, expected files, destDir) is byte-faithful to the pin. The four `.cs.meta` files
  retain their pinned Unity-generated GUIDs byte-identically. Authored metas use the
  deterministic path-based GUID scheme
  (`sha256("HereticalSolutions.UPM:<upm-name>:<package-relative-path>")[:32]`,
  `eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
  See `docs/migration/modules/videoplayer-editor.md`.
- The source `VideoPlayerV2.Editor.asmdef` is excluded (its references name the source
  project's assemblies — the dropped `Core` umbrella and `Heretical.Logging.Interfaces`; the
  CoreCLR asmdef is authored fresh against the landed assembly names).

## Third-party natives (owner decision pending)

The bootstrapper **installs** native libvlc binaries into the consumer project at the user's
direction: `VideoLAN.LibVLC.Windows` 3.0.23.1 (win-x64) and `VideoLAN.LibVLC.Mac` 3.1.3.1
(osx-x64) from the official nuget.org flat container; Linux is verify-only (system VLC or a
manually placed bundle — no official VideoLAN Linux NuGet exists). These natives are
LGPL-2.1-or-later (`docs/migration/third-party-ledger.md`); this package conveys none of them
and adds no LibVLCSharp dependency (zero LibVLCSharp consumption verified by body census — the
tooling manipulates bootstrap/manifest/plugin-importer configuration only). The consumer
deploying the downloaded natives carries the LGPL obligations. The native-distribution posture
is a pending owner decision recorded in the dossier; nothing is assumed or shimmed here.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like the sibling editor adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes (`eng/import-module.py --verify`), and
the Option-C bridge consistency. Unity-side verification (compile, menu/install smoke,
PluginImporter behavior) is a pending owner action.