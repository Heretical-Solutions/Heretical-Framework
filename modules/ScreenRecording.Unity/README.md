# ScreenRecording.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `ScreenRecordingV2.Unity` screen-recording composition-root adapter
into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/ScreenRecording.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.screenrecording.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the 3 ported adapter sources (retained GUIDs)
            └── Heretical.ScreenRecording.Unity.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic screen-recording core and the FFmpeg encoder backend are NOT vendored and NOT
UPM dependencies. The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter and its sibling sub-adapters:

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.ScreenRecording` `0.1.0-alpha.1`
- `HereticalSolutions.ScreenRecording.Encoder.FFmpeg` `0.1.0-alpha.1`

UPM co-install at the consumer level (not declared as UPM dependencies):

- `com.hereticalsolutions.screenrecording.capture.unity.coreclr` (video capture)
- `com.hereticalsolutions.screenrecording.audio.unity.coreclr` (audio capture)

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). The asmdef references the two sibling sub-adapter
assemblies by their assembly names (they keep their source-generation assembly names
`Heretical.ScreenRecordingV2.Capture.Unity.CoreCLR` / `Heretical.ScreenRecordingV2.Audio.Unity.CoreCLR`).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/ScreenRecordingV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The three `.cs` files land with the
  D-015 generation strip (namespace `HereticalSolutions.ScreenRecording.V2` →
  `HereticalSolutions.ScreenRecording`; usings retargeted to the landed sibling namespaces;
  marker file/class renamed `ScreenRecordingV2UnityMarker` → `ScreenRecordingUnityMarker`)
  and the D-049 consumer-facing doc cleanup (the marker's campaign-stage constant is
  dropped); the composer/behaviour bodies are otherwise byte-faithful (the composer
  hard-codes `FFmpegVideoEncoder` exactly as the source composition does — no seam
  indirection was invented). The three `.cs.meta` files retain their pinned Unity-generated
  GUIDs byte-identically. Authored metas use the deterministic path-based GUID scheme
  (`sha256("HereticalSolutions.UPM:<upm-name>:<package-relative-path>")[:32]`,
  `eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
  See `docs/migration/modules/screenrecording-unity.md`.
- The source `ScreenRecordingV2.Unity.asmdef` is excluded (its references name the source
  project's assemblies and the stale `Core` umbrella; the CoreCLR asmdef is authored fresh
  against the landed assembly names).
- This adapter unblocks the previously parked main recorder adapter: the FFmpeg encoder
  election landed 2026-12-20 (owner decision "migrate the V2 FFmpeg encoder + do the
  election now"; see `modules/ScreenRecording.Encoder.FFmpeg` and ledger row
  "FFmpeg native libraries").

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the sibling ScreenRecording.Capture.Unity /
ScreenRecording.Audio.Unity). Its local validation is packaging structure, GUID uniqueness,
provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency
with the landed adapters. Unity-side verification (compile, EditMode run, consumer install)
is a pending owner action. Do not install a legacy Mono `.unity` profile alongside this
CoreCLR profile.
