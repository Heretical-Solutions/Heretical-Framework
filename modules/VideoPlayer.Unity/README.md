# VideoPlayerV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing VideoPlayer V2 integration (`VideoPlayerV2.Unity` — the
non-ImGui half; `VideoPlayerV2.Unity.ImGui` and `.ImGui.Editor` are separate candidates
blocked on DearImGui.Unity) into a Git-installable UPM **source** package, in the standard
module layout:

```text
modules/VideoPlayerV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.videoplayer.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 3 ported adapter sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent VideoPlayer core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.VideoPlayer` `0.1.0-alpha.1` (brings the transitive `LibVLCSharp`)
- `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The one UPM-to-UPM dependency — `com.hereticalsolutions.logging.unity.coreclr`
`0.1.0-alpha.1`, for the `LoggerFactoryUnity` debug logger the video player factory bridges
the core `VideoPlayerConfiguration.LogSink` to — is declared in `package.json` per the landed
batch-7 cross-UPM co-install pattern (Physics.Jolt.Unity); the consumer supplies it by Git URL
or embed (UPM resolves version dependencies only from a registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). LibVLC native binaries are not carried by
this package — the factory probes `Application.dataPath`/`streamingAssetsPath` plugin folders;
shipping libvlc natives is a separate backend decision.

## Provenance

- Source: `Assets/Scripts/Framework/VideoPlayerV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The three `.cs` files land with the
  D-015 namespace normalization `HereticalSolutions.VideoPlayer.V2.Unity` →
  `HereticalSolutions.VideoPlayer.Unity` (generation suffix stripped; the landed core is
  `HereticalSolutions.VideoPlayer`, no V2 name) plus the matching `using`/qualified-name
  retargets; bodies are otherwise logic-identical. The `.cs.meta` sidecars and the
  `Factories.meta` folder sidecar retain their pinned Unity-generated GUIDs; authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source `VideoPlayerV2.Unity.asmdef` is excluded and the CoreCLR asmdef is authored fresh
  (its references name the source-project assemblies `Heretical.VideoPlayerV2.Interfaces`,
  `Heretical.VideoPlayerV2`, the discarded `Core` umbrella, and `Heretical.Logging.Interfaces`).
  Recorded in `migration.json`.
- Excluded: the Framework-level `VideoPlayerV2.Unity.meta` sidecar (a UPM package root is not
  an Assets folder) and the sibling `VideoPlayerV2.Unity.ImGui` / `.ImGui.Editor` /
  `VideoPlayerV2.Editor` / `VideoPlayerV2.Tests` folders (separate candidates). See
  `docs/migration/modules/videoplayer-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, adapter pump smoke run, consumer install with the
NuGet packages + ReferencePath bridge resolve, Logging.Unity co-install, libvlc native
provisioning) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in this
phase).