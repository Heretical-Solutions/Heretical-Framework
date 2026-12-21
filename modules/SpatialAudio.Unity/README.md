# SpatialAudio.Unity — UPM adapter module (Unity 7 CoreCLR profile)

A **fresh design** over the landed engine-independent `HereticalSolutions.SpatialAudio`
core, packaged as a Git-installable UPM **source** package in the standard module layout:

```text
modules/SpatialAudio.Unity/
├── migration.json                 # provenance: authored files, D-007 compliance record
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.spatialaudio.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the five authored sources
            ├── SpatialAudioUnityBootstrap.cs
            ├── SpatialAudioListenerUnity.cs
            ├── SpatialAudioSourceUnity.cs
            ├── SpatialAudioVector3Extensions.cs
            └── AudioClipPcmConverter.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload. The adapter is **ImGui-free**; a debug UI, if ever wanted, would land as a
later optional satellite (the `MSDF.Unity` / `MSDF.Unity.ImGui` and
`Audio.ControlBoard.Unity` / `.ImGui` split pattern).

This is **not a port** of the legacy `Spatial audio.Unity` source folder. That folder and
its `SpatialAudio.Primitives` / `SpatialAudio.Interfaces` satellites are unlanded and
excluded (D-007); the legacy `Plugins/soloud_x64.so` is a forbidden native and is excluded;
zero legacy bytes are imported. The excluded source folder was read read-only as an intent
reference (component shape, lifecycle verbs, serialized-field naming) only. See `migration.json`
and `docs/migration/modules/spatialaudio-unity-design.md`.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent spatial audio and audio stack is NOT vendored and NOT a NuGet-backed
UPM dependency. The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.SpatialAudio` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (carried by the closure above)
- the chosen driver package(s): `HereticalSolutions.Audio.Drivers.Null` / `.SoLoud` /
  `.OpenALSoft` / `.SDL2` / `.MiniAudio` / `.SteamAudio` `0.1.0-alpha.1`

This package declares **no** UPM dependencies. The asmdef `precompiledReferences` (bare
`.dll` names) resolve against the project-provided DLLs via the generated ReferencePath
bridge (`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs, no natives (owner
rule 2026-12-12, D-105).

## Driver injection

The adapter never constructs or owns drivers. `SpatialAudioEngine`'s only constructor takes
an existing `AudioEngine`; the bootstrap builds one from its serialized `AudioSettings`
fields (or accepts a preconstructed engine via the `Initialize(AudioEngine)` overload) and
injects it into the façade. The driver catalog ships empty by design (Lego layering), so
the consumer registers the desired driver type(s) from project code before bootstrap init
(e.g. a `[RuntimeInitializeOnLoadMethod]` calling the driver's `Register()`); the
bootstrap's auto-init guard warns when the catalog is empty. A Null-driver headless path
gives EditMode/CI smoke tests without any native.

## Native posture

The adapter ships **zero natives**. The legacy `Plugins/soloud_x64.so` is excluded (it is
byte-identical to the native already tracked under `lib/soloud/2020.02/` by the landed
`Audio.Drivers.SoLoud` module). Driver natives are governed by the landed driver modules
(SoLoud → tracked `lib/soloud`; OpenALSoft → host OpenAL; SDL2 → host SDL2; MiniAudio →
native MiniAudio; SteamAudio → Steam Audio runtime; Null → none). The package conveys no
`runtimes/`, no `.so`/`.dll` natives, no vendored binaries.

## Provenance

- All files are **authored fresh** against the landed `HereticalSolutions.SpatialAudio` /
  `Audio.Interfaces` / `Audio.Core` / `Logging.Interfaces` contracts; there are no imported
  source blobs (`migration.json` records `authoredAgainstContracts`, zero `files`, and the
  authored-file hashes). The design dossier
  (`docs/migration/modules/spatialaudio-unity-design.md`) is the spec.
- Authored files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`: `sha256('HereticalSolutions.UPM:<package>:<path>')[:32]`);
  all GUIDs were verified unique across the product.
- The legacy `Spatial audio.Unity` folder, its satellites, and its native are excluded
  (D-007); their source paths are provenance records only and are never resolved by the
  package.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, JSON validity, asmdef-reference mapping, a
token-level generation-suffix residue check, and an external compile-level check against
the Unity 7000.0.0a23 reference assemblies + the landed DLLs. Unity-side verification
(editor compile, Null-driver smoke test, real-device test, Git-URL consumer install) is a
pending owner action — see `migration.json` and the design dossier. Do not install a
legacy Mono `.unity` profile alongside this CoreCLR profile.