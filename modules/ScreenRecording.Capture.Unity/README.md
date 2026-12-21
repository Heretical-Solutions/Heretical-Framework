# ScreenRecordingV2.Capture.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `ScreenRecordingV2.Capture.Unity` screen-capture sub-adapter into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/ScreenRecordingV2.Capture.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.screenrecordingv2.capture.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the 2 ported adapter sources (retained GUIDs)
            └── Heretical.ScreenRecordingV2.Capture.Unity.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic screen-recording core is NOT vendored and NOT a UPM dependency. The consuming
project installs the framework NuGet packages at the project level first (native MSBuild
NuGet), then this adapter:

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.ScreenRecording` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). The asmdef additionally lists
`Unity.Collections.dll` (declare-what-you-use — the body uses `Unity.Collections.NativeArray`
for the `AsyncGPUReadback` interop; resolution is a pending Unity-side verification).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/ScreenRecordingV2.Capture.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Both `.cs` files land
  **byte-identical** to the pin (zero source transforms — the generation namespace
  `HereticalSolutions.ScreenRecording.V2.Capture` is preserved as authored); the 2 `.cs.meta`
  files retain their pinned Unity-generated GUIDs byte-identically. Authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
  See `docs/migration/modules/screenrecordingv2-capture-unity.md`.
- The source `ScreenRecordingV2.Capture.Unity.asmdef` is excluded (its references name the
  source project's `Heretical.ScreenRecordingV2.Interfaces`/`Heretical.ScreenRecordingV2`
  assemblies; the CoreCLR asmdef is authored fresh).
- The main `ScreenRecordingV2.Unity` adapter is **blocked** (its FFmpeg encoder dependency
  was dropped by the owner on 2026-12-18); this sub-adapter has no encoder dependency and
  lands independently.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity). Its local validation is packaging structure, GUID uniqueness,
provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency
with the landed adapters. Unity-side verification (compile, EditMode run, consumer
install, Unity.Collections resolution) is a pending owner action. Do not install a legacy
Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate public types
(none is authored in this phase).